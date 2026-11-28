using System.Text;
using System.Security.Cryptography;
using NebulaLicensingServer.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using NebulaLicensingServer.Constants;
using NebulaLicensingServer.Settings;

namespace NebulaLicensingServer.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection ConfigureJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? throw new InvalidOperationException("JWT settings are missing.");
        var secret = settings.SecretKey;
        Span<byte> decoded = stackalloc byte[64];
        if (string.IsNullOrWhiteSpace(settings.Issuer) || string.IsNullOrWhiteSpace(settings.Audience)
            || settings.AccessTokenExpirationMinutes is < 1 or > 15
            || settings.RefreshTokenExpirationDays is < 1 or > 30
            || string.IsNullOrWhiteSpace(secret)
            || !Convert.TryFromBase64String(secret, decoded, out var length) || length != decoded.Length
            || !string.Equals(secret, Convert.ToBase64String(decoded), StringComparison.Ordinal)
            || Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret))) == "5DA0C18615B55949ADCECFBA7FBECBAD464D9B6925F14CA68C4BDFC1CEE454F9")
        {
            throw new InvalidOperationException("Set JWT issuer, audience, bounded lifetimes and a fresh Base64-encoded 64-byte Jwt:SecretKey before startup.");
        }
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

        services.AddAuthentication()
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        if (!await AdminSession.IsCurrentAsync(context.HttpContext, context.Principal, Claims.Subject))
                            context.Fail("Administrator access is no longer valid.");
                    }
                };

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
            });

        return services;
    }
}
