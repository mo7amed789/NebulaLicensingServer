using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NebulaLicensingServer.Common;
using NebulaLicensingServer.Constants;
using NebulaLicensingServer.Interfaces;
using NebulaLicensingServer.Persistence;
using NebulaLicensingServer.Persistence.Repositories;
using NebulaLicensingServer.Services;
using NebulaLicensingServer.Settings;

namespace NebulaLicensingServer.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSecurityFoundation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            // SQL Server is the production provider. A SQLite connection string
            // ("Data Source=...") lets the server run on a workstation without
            // SQL Server or LocalDB installed.
            var connection = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
            if (connection.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            {
                options.UseSqlite(connection);
            }
            else
            {
                options.UseSqlServer(connection);
            }
        });

        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .Validate(settings =>
                !string.IsNullOrWhiteSpace(settings.Issuer) &&
                !string.IsNullOrWhiteSpace(settings.Audience) &&
                !string.IsNullOrWhiteSpace(settings.SecretKey) &&
                settings.AccessTokenExpirationMinutes > 0 &&
                settings.RefreshTokenExpirationDays > 0,
                "Jwt settings are invalid.");

        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ILicenseService, LicenseService>();
        services.AddScoped<IAdministratorService, AdministratorService>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IAuditLogQueryService, AuditLogService>();
        services.AddHttpContextAccessor();
        services.AddFluentValidationAutoValidation();
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(entry => entry.Value?.Errors.Count > 0)
                    .SelectMany(entry => entry.Value!.Errors.Select(error =>
                        string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? $"{entry.Key} is invalid."
                            : error.ErrorMessage))
                    .ToArray();

                var detail = errors.Length == 0
                    ? "Validation failed."
                    : string.Join(" ", errors);

                return new BadRequestObjectResult(
                    ApiResponse<object>.Fail(detail, ErrorCodes.ValidationFailed));
            };
        });

        return services;
    }

    public static IServiceCollection AddAuthenticationFoundation(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureJwtAuthentication(configuration);
        services.AddAuthorization();

        return services;
    }
}
