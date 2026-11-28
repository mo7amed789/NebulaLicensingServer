using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NebulaLicensingServer.Domain.Entities;
using NebulaLicensingServer.Persistence;

namespace NebulaLicensingServer.Services;

internal static class AdminSession
{
    internal const string StampClaim = "nebula_password_version";

    internal static string Stamp(Admin admin) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(admin.PasswordHash)));

    internal static async Task<bool> IsCurrentAsync(HttpContext context, ClaimsPrincipal? principal,
        string subjectClaim, bool requireDashboardAdministrator = false)
    {
        if (principal is null || !Guid.TryParse(principal.FindFirstValue(subjectClaim), out var id))
            return false;

        var db = context.RequestServices.GetRequiredService<ApplicationDbContext>();
        var admin = await db.Admins.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, context.RequestAborted);
        return admin is not null && !admin.IsDisabled
            && (!requireDashboardAdministrator || admin.Role == "Administrator")
            && string.Equals(principal.FindFirstValue(ClaimTypes.Name), admin.Username, StringComparison.Ordinal)
            && string.Equals(principal.FindFirstValue(ClaimTypes.Role), admin.Role, StringComparison.Ordinal)
            && string.Equals(principal.FindFirstValue(StampClaim), Stamp(admin), StringComparison.Ordinal);
    }
}
