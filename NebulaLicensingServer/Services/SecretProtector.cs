using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace NebulaLicensingServer.Services;

/// <summary>
/// Protects secrets at rest (RSA signing key, encrypted license keys).
///
/// On Windows the payload is sealed with DPAPI (LocalMachine scope) plus an
/// application entropy value, so a stolen database or copied key file is
/// useless on any other machine. On other platforms it falls back to AES-GCM
/// with a locally generated 256-bit key file created with restrictive
/// permissions.
///
/// Wire format: Base64( version[1] || ciphertext || tag/none ).
/// </summary>
public static class SecretProtector
{
    private const byte DpapiVersion = 0x01;
    private const byte AesGcmVersion = 0x02;
    private const byte AesGcmValueVersion = 0x03;

    // Application entropy: a DPAPI blob is only valid for this exact
    // application on this machine, not for any LocalMachine caller.
    private static readonly byte[] Entropy =
        "NebulaLicensingServer::secret-protection::v1"u8.ToArray();

    private static readonly object KeyFileLock = new();
    private static byte[]? _aesKeyCache;
    private static byte[]? _valueKeyCache;

    public static string Protect(string plaintext)
    {
        ArgumentException.ThrowIfNullOrEmpty(plaintext);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        return Convert.ToBase64String(Protect(plain));
    }

    public static string? Unprotect(string protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText))
            return null;

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(protectedText.Trim());
        }
        catch (FormatException)
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(Unprotect(blob));
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Returns true when the text looks like a protected blob.</summary>
    public static bool IsProtected(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;
        try
        {
            var blob = Convert.FromBase64String(text.Trim());
            return blob.Length > 1 && blob[0] is DpapiVersion or AesGcmVersion or AesGcmValueVersion;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// Compact protection for values stored in the database: AES-GCM with a
    /// random nonce, where the 256-bit value key itself is sealed with DPAPI
    /// (Windows) or held in a local key file. Keeps DB columns small while
    /// staying machine-bound.
    /// </summary>
    public static string ProtectValue(string plaintext)
    {
        ArgumentException.ThrowIfNullOrEmpty(plaintext);
        var key = GetValueKey();
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(AesGcmNonceByteCount);
        var cipher = new byte[plain.Length];
        var tag = new byte[AesGcmTagByteCount];
        using (var gcm = new AesGcm(key, AesGcmTagByteCount))
        {
            gcm.Encrypt(nonce, plain, cipher, tag);
        }

        var blob = new byte[1 + nonce.Length + cipher.Length + tag.Length];
        blob[0] = AesGcmValueVersion;
        nonce.CopyTo(blob, 1);
        cipher.CopyTo(blob, 1 + nonce.Length);
        tag.CopyTo(blob, 1 + nonce.Length + cipher.Length);
        return Convert.ToBase64String(blob);
    }

    public static string? UnprotectValue(string protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText))
            return null;

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(protectedText.Trim());
        }
        catch (FormatException)
        {
            return null;
        }

        if (blob.Length < 1 + AesGcmNonceByteCount + AesGcmTagByteCount || blob[0] != AesGcmValueVersion)
            return null;

        try
        {
            var key = GetValueKey();
            var nonce = blob[1..(1 + AesGcmNonceByteCount)];
            var cipher = blob[(1 + AesGcmNonceByteCount)..^AesGcmTagByteCount];
            var tag = blob[^AesGcmTagByteCount..];
            var plain = new byte[cipher.Length];
            using var gcm = new AesGcm(key, AesGcmTagByteCount);
            gcm.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is CryptographicException or AuthenticationTagMismatchException)
        {
            return null;
        }
    }

    private static byte[] GetValueKey()
    {
        if (_valueKeyCache is not null)
            return _valueKeyCache;

        lock (KeyFileLock)
        {
            if (_valueKeyCache is not null)
                return _valueKeyCache;

            var path = Path.Combine(AppContext.BaseDirectory, "Keys", "valuekey.vault");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            if (File.Exists(path))
            {
                var sealedKey = SecretProtector.Unprotect(File.ReadAllText(path))
                    ?? throw new CryptographicException(
                        $"The value-protection key '{path}' could not be opened on this machine; encrypted data cannot be recovered.");
                _valueKeyCache = Convert.FromBase64String(sealedKey);
                return _valueKeyCache;
            }

            var key = RandomNumberGenerator.GetBytes(32);
            File.WriteAllText(path, SecretProtector.Protect(Convert.ToBase64String(key)));
            _valueKeyCache = key;
            return key;
        }
    }

    private static byte[] Protect(byte[] plain)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var sealed_ = ProtectedData.Protect(plain, Entropy, DataProtectionScope.LocalMachine);
            var blob = new byte[sealed_.Length + 1];
            blob[0] = DpapiVersion;
            sealed_.CopyTo(blob, 1);
            return blob;
        }

        var key = GetAesKey();
        var nonce = RandomNumberGenerator.GetBytes(AesGcmNonceByteCount);
        var cipher = new byte[plain.Length];
        var tag = new byte[AesGcmTagByteCount];
        using (var gcm = new AesGcm(key, AesGcmTagByteCount))
        {
            gcm.Encrypt(nonce, plain, cipher, tag);
        }

        var result = new byte[1 + nonce.Length + cipher.Length + tag.Length];
        result[0] = AesGcmVersion;
        nonce.CopyTo(result, 1);
        cipher.CopyTo(result, 1 + nonce.Length);
        tag.CopyTo(result, 1 + nonce.Length + cipher.Length);
        return result;
    }

    private static byte[] Unprotect(byte[] blob)
    {
        if (blob.Length < 2)
            throw new CryptographicException("Protected blob is too short.");

        if (blob[0] == DpapiVersion)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                throw new CryptographicException("DPAPI-protected secret cannot be opened on this platform.");

            var sealed_ = blob[1..];
            return ProtectedData.Unprotect(sealed_, Entropy, DataProtectionScope.LocalMachine);
        }

        if (blob[0] != AesGcmVersion)
            throw new CryptographicException($"Unknown protection version {blob[0]}.");

        if (blob.Length < 1 + AesGcmNonceByteCount + AesGcmTagByteCount)
            throw new CryptographicException("Protected blob is too short.");

        var key = GetAesKey();
        var nonce = blob[1..(1 + AesGcmNonceByteCount)];
        var cipher = blob[(1 + AesGcmNonceByteCount)..^AesGcmTagByteCount];
        var tag = blob[^AesGcmTagByteCount..];
        var plain = new byte[cipher.Length];
        using var gcm = new AesGcm(key, AesGcmTagByteCount);
        gcm.Decrypt(nonce, cipher, tag, plain);
        return plain;
    }

    private const int AesGcmNonceByteCount = 12;
    private const int AesGcmTagByteCount = 16;

    private static byte[] GetAesKey()
    {
        if (_aesKeyCache is not null)
            return _aesKeyCache;

        lock (KeyFileLock)
        {
            if (_aesKeyCache is not null)
                return _aesKeyCache;

            var path = Path.Combine(AppContext.BaseDirectory, "Keys", "datakey.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            if (File.Exists(path))
            {
                _aesKeyCache = File.ReadAllBytes(path);
                if (_aesKeyCache.Length == 32)
                    return _aesKeyCache;
                // Wrong size means corruption or tampering; fail closed.
                throw new CryptographicException($"Key file '{path}' has an unexpected size.");
            }

            var key = RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(path, key);
            try
            {
                var permissions =
                    System.IO.UnixFileMode.UserRead | System.IO.UnixFileMode.UserWrite;
                File.SetUnixFileMode(path, permissions);
            }
            catch (PlatformNotSupportedException)
            {
                // Windows: permission model differs; DPAPI path is used there anyway.
            }

            _aesKeyCache = key;
            return key;
        }
    }
}
