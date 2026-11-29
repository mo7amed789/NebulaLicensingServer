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

    /// <summary>
    /// Reads Keys/private.pem, creating it on first use so a fresh installation
    /// can issue licences without a manual key-generation step. The file is only
    /// ever created when LicenseSigning:PrivateKeyPem is not configured, and an
    /// existing key is never replaced (that would invalidate issued licences).
    /// </summary>
    private static string ReadOrCreateKeyFile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Keys", "private.pem");
        if (File.Exists(path))
        {
            return File.ReadAllText(path);
        }

        lock (KeyFileLock)
        {
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var rsa = RSA.Create(3072);   // the service validates >= 3072 bits
            var pem = rsa.ExportRSAPrivateKeyPem();
            File.WriteAllText(path, pem, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return pem;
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