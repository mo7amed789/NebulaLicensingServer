using NebulaLicensingServer.Domain;
using NebulaLicensingServer.Domain.Enums;

namespace NebulaLicensingServer.Domain.Entities;

public sealed class License : BaseEntity
{
    /// <summary>
    /// Stored encrypted at rest (AES-GCM, key sealed with DPAPI). Lookups use
    /// <see cref="LicenseKeyHash"/>; never compare this column in SQL.
    /// </summary>
    public string LicenseKey { get; set; } = string.Empty;

    /// <summary>SHA-256 hex of the normalized key. The only column queried by key.</summary>
    public string? LicenseKeyHash { get; set; }

    /// <summary>First characters of the key (e.g. "NBL-ABCD-1234") for dashboard search and display.</summary>
    public string? LicenseKeyPrefix { get; set; }

    public string? MachineHash { get; set; }

    public string? DeviceName { get; set; }

    public LicenseStatus Status { get; set; }

    public DateTime? ActivatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? LastValidation { get; set; }

    public DateTime? LastSeen { get; set; }

    public string? Notes { get; set; }
}
