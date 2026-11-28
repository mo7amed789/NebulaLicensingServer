using System.Security.Claims;  
using System.Text;  
using Microsoft.AspNetCore.Authentication.JwtBearer;  
using Microsoft.EntityFrameworkCore;  
using Microsoft.IdentityModel.Tokens;  
using NebulaLicensingServer.Constants;  
using NebulaLicensingServer.Persistence;  
using NebulaLicensingServer.Settings;

namespace NebulaLicensingServer.Extensions;

public static class AuthenticationExtensions  
{  
    public static IServiceCollection ConfigureJwtAuthentication(this IServiceCollection services, IConfiguration configuration)  
    {  
        var settings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()  
            ?? throw new InvalidOperationException("JWT settings are missing.");  
        var secret = settings.SecretKey;  
        Span<byte> decoded = stackalloc byte\[64\];  
        if (string.IsNullOrWhiteSpace(settings.Issuer) || string.IsNullOrWhiteSpace(settings.Audience)  
            || settings.AccessTokenExpirationMinutes is &lt; 1 or &gt; 15  
            || settings.RefreshTokenExpirationDays is &lt; 1 or &gt; 30  
            || string.IsNullOrWhiteSpace(secret)  
            || !Convert.TryFromBase64String(secret, decoded, out var length) || length != decoded.Length  
            || !string.Equals(secret, Convert.ToBase64String(decoded), StringComparison.Ordinal))  
        {  
            throw new InvalidOperationException("Configure JWT issuer, audience, token lifetimes, and a Base64-encoded 64-byte Jwt:SecretKey before startup.");  
        }  
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

```
    services.AddAuthentication().AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = settings.Issuer,
            ValidateAudience = true,
            ValidAudience = settings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                if (principal is null || !Guid.TryParse(principal.FindFirstValue(Claims.Subject), out var subject))
                {
                    context.Fail("Invalid administrator identity.");
                    return;
                }
                var db = context.HttpContext.RequestServices.GetRequiredService&lt;ApplicationDbContext&gt;();
                var admin = await db.Admins.AsNoTracking().SingleOrDefaultAsync(
                    a => a.Id == subject, context.HttpContext.RequestAborted);
                if (admin is null || admin.IsDisabled
                    || !string.Equals(principal.FindFirstValue(Claims.Name), admin.Username, StringComparison.Ordinal)
                    || !string.Equals(principal.FindFirstValue(Claims.Role), admin.Role, StringComparison.Ordinal))
                {
                    context.Fail("Administrator access is no longer valid.");
                }
            }
        };
    });
    return services;
}
```

}