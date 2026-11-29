using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NebulaLicensingServer.Domain.Entities;
using NebulaLicensingServer.Services;

namespace NebulaLicensingServer.Persistence.Configurations;

public sealed class LicenseConfiguration : IEntityTypeConfiguration<License>
{
    // AES-GCM (nonce 12 + tag 16) over a 19-char key, Base64: well under 256.
    private const int LicenseKeyEncryptedMaxLength = 256;
    private const int LicenseKeyHashMaxLength = 64;
    private const int LicenseKeyPrefixMaxLength = 32;
    private const int MachineHashMaxLength = 100;
    private const int DeviceNameMaxLength = 200;
    private const int NotesMaxLength = 1000;

    public void Configure(EntityTypeBuilder<License> builder)
    {
        builder.ToTable("Licenses");

        builder.HasKey(license => license.Id);

        // The key is encrypted before it reaches the database and decrypted on
        // materialization. A value that is not a protection blob (legacy
        // plaintext written before this change) is returned as-is and is
        // re-encrypted the next time the row is saved.
        builder.Property(license => license.LicenseKey)
            .IsRequired()
            .HasMaxLength(LicenseKeyEncryptedMaxLength)
            .HasConversion(
                value => SecretProtector.ProtectValue(value),
                value => value == null ? string.Empty : (SecretProtector.UnprotectValue(value) ?? value));

        builder.Property(license => license.LicenseKeyHash)
            .HasMaxLength(LicenseKeyHashMaxLength);

        builder.Property(license => license.LicenseKeyPrefix)
            .HasMaxLength(LicenseKeyPrefixMaxLength);

        builder.Property(license => license.MachineHash)
            .HasMaxLength(MachineHashMaxLength);

        builder.Property(license => license.DeviceName)
            .HasMaxLength(DeviceNameMaxLength);

        builder.Property(license => license.Status)
            .IsRequired();

        builder.Property(license => license.CreatedAt)
            .IsRequired();

        builder.Property(license => license.ExpiresAt)
            .IsRequired();

        builder.Property(license => license.Notes)
            .HasMaxLength(NotesMaxLength);

        // The encrypted column is not queryable; all key lookups go through
        // the hash. Unique while hash is non-null (SQL Server treats NULLs as
        // distinct, so rows awaiting backfill coexist).
        builder.HasIndex(license => license.LicenseKeyHash)
            .IsUnique()
            .HasFilter($"[{nameof(License.LicenseKeyHash)}] IS NOT NULL");

        builder.HasIndex(license => license.Status);
    }
}

/// <summary>Key hashing/masking helpers shared by services and seeding.</summary>
public static class LicenseKeyCrypto
{
    public static string Hash(string licenseKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(licenseKey.Trim().ToUpperInvariant())));

    /// <summary>Display/search prefix: "NBL-XXXX-1234" (never the full key).</summary>
    public static string Prefix(string licenseKey)
    {
        var trimmed = licenseKey.Trim();
        var segments = trimmed.Split('-', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 3
            ? $"{segments[0]}-{segments[1]}-{segments[2]}"
            : trimmed.Length <= 12 ? trimmed : trimmed[..12];
    }

    /// <summary>Safe value for audit logs: prefix + ellipsis, never the full key.</summary>
    public static string Mask(string licenseKey) => $"{Prefix(licenseKey)}-***";
}
