using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using NebulaLicensingServer.Settings;

namespace NebulaLicensingServer.Services;

public sealed class LicenseSigningService
{
    private readonly LicenseSigningOptions _options;

    public LicenseSigningService(
        IOptions<LicenseSigningOptions> options)
    {
        _options = options.Value;
    }

    public LicenseSignature Sign(
        string licenseKey,
        string machineHash,
        string deviceName,
        string nebulaVersion,
        string serverId,
        DateTime expiresAt,
        bool activated)
    {
        var signedAt = DateTime.UtcNow;
        var graceUntil = signedAt.AddDays(_options.OfflineGraceDays);

        var payload = string.Join("|",
            licenseKey,
            machineHash,
            deviceName,
            nebulaVersion,
            serverId,
            FormatUtc(expiresAt),
            FormatUtc(signedAt),
            FormatUtc(graceUntil),
            activated.ToString());

        using var rsa = LoadPrivateKey();
        var signature = rsa.SignData(
            Encoding.UTF8.GetBytes(payload),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        return new LicenseSignature
        {
            Signature = Convert.ToBase64String(signature),
            SignatureAlgorithm = "RSA-SHA256",
            SignedAtUtc = signedAt,
            OfflineGraceUntilUtc = graceUntil
        };
    }

    public string? GetPublicKeyPem()
    {
        using var rsa = LoadPrivateKey();
        return rsa.ExportRSAPublicKeyPem().Trim();
    }

    public void ValidateConfiguredKey()
    {
        using var rsa = LoadPrivateKey();
        if (rsa.KeySize < 3072)
            throw new InvalidOperationException("Configure an RSA license signing key of at least 3072 bits.");

        // ImportFromPem also accepts public-only PEMs. Verify that we can sign.
        _ = rsa.SignData(Array.Empty<byte>(), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    private static readonly object KeyFileLock = new();

    /// <summary>Encrypted-at-rest key store next to the binary.</summary>
    private static string VaultPath => Path.Combine(AppContext.BaseDirectory, "Keys", "private.pem.vault");

    /// <summary>Legacy plaintext location, read only to migrate away from.</summary>
    private static string PlaintextPath => Path.Combine(AppContext.BaseDirectory, "Keys", "private.pem");

    /// <summary>
    /// Loads the RSA private key from the encrypted vault, creating it on first
    /// use so a fresh installation can issue licences without a manual
    /// key-generation step. The key is never written to disk in plaintext: the
    /// vault seals it with DPAPI (LocalMachine scope) on Windows or AES-GCM
    /// with a locally held key file elsewhere. A legacy plaintext private.pem
    /// is migrated into the vault and then overwritten/deleted. An existing
    /// key is never replaced (that would invalidate issued licences).
    /// </summary>
    private static string ReadOrCreateKeyFile()
    {
        if (File.Exists(VaultPath))
        {
            var stored = SecretProtector.Unprotect(File.ReadAllText(VaultPath));
            if (!string.IsNullOrWhiteSpace(stored))
                return stored;

            throw new InvalidOperationException(
                $"The signing key vault '{VaultPath}' could not be opened on this machine. " +
                "It was sealed for a different machine or was corrupted; restore it from backup.");
        }

        lock (KeyFileLock)
        {
            if (File.Exists(VaultPath))
            {
                var stored = SecretProtector.Unprotect(File.ReadAllText(VaultPath));
                if (!string.IsNullOrWhiteSpace(stored))
                    return stored;

                throw new InvalidOperationException(
                    $"The signing key vault '{VaultPath}' could not be opened on this machine. " +
                    "It was sealed for a different machine or was corrupted; restore it from backup.");
            }

            string pem;
            if (File.Exists(PlaintextPath))
            {
                // Migrate a legacy plaintext key into the vault, then destroy it.
                pem = File.ReadAllText(PlaintextPath);
                WriteVault(pem);
                SecureDelete(PlaintextPath);
                return pem;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(VaultPath)!);
            using (var rsa = RSA.Create(3072))   // the service validates >= 3072 bits
            {
                pem = rsa.ExportRSAPrivateKeyPem();
            }

            WriteVault(pem);
            return pem;
        }
    }

    private static void WriteVault(string pem)
    {
        File.WriteAllText(VaultPath, SecretProtector.Protect(pem),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>Best-effort overwrite before delete so the plaintext key does not linger.
    ///  On SSDs this is not a guarantee — keep backups of the vault only.</summary>
    private static void SecureDelete(string path)
    {
        try
        {
            var length = Math.Min(new FileInfo(path).Length, 16 * 1024 * 1024);
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                var noise = new byte[4096];
                long written = 0;
                while (written < length)
                {
                    RandomNumberGenerator.Fill(noise);
                    var chunk = (int)Math.Min(noise.Length, length - written);
                    stream.Write(noise, 0, chunk);
                    written += chunk;
                }
                stream.Flush();
            }
            File.Delete(path);
        }
        catch (IOException)
        {
            // Fall back to a plain delete rather than keeping the plaintext file.
            try { File.Delete(path); } catch { /* best effort */ }
        }
    }

    private RSA LoadPrivateKey()
    {
        var pem = !string.IsNullOrWhiteSpace(_options.PrivateKeyPem)
            ? _options.PrivateKeyPem
            : ReadOrCreateKeyFile();

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
            return rsa;
        }
        catch
        {
            rsa.Dispose();
            throw;
        }
    }

    private static string FormatUtc(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return utc.ToString("O", CultureInfo.InvariantCulture);
    }
}

public sealed class LicenseSignature
{
    public string Signature { get; init; } = string.Empty;

    public string SignatureAlgorithm { get; init; } = "RSA-SHA256";

    public DateTime SignedAtUtc { get; init; }

    public DateTime OfflineGraceUntilUtc { get; init; }
}