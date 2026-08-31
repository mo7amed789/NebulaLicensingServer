namespace NebulaLicensingServer.Settings;

public sealed class LicenseSigningOptions
{
    public const string SectionName = "LicenseSigning";

    public string PrivateKeyPem { get; set; } = string.Empty;

    public int OfflineGraceDays { get; set; } = 7;
}