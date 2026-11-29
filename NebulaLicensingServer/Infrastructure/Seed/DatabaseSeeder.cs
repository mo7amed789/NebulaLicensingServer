using System.Text;
using Microsoft.EntityFrameworkCore;
using NebulaLicensingServer.Domain.Entities;
using NebulaLicensingServer.Persistence;

namespace NebulaLicensingServer.Infrastructure.Seed;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment)
    {
        using var scope = services.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Migrations are authored for SQL Server; a SQLite database is created
        // from the model directly.
        if (context.Database.IsSqlite())
        {
            await context.Database.EnsureCreatedAsync();
        }
        else
        {
            await context.Database.MigrateAsync();
        }

        if (!await context.Admins.AnyAsync())
        {
            var initialPassword = configuration["Admin:InitialPassword"];
            if (string.IsNullOrWhiteSpace(initialPassword) || initialPassword.Length < 16 || Encoding.UTF8.GetByteCount(initialPassword) > 72)
            {
                throw new InvalidOperationException("Set Admin:InitialPassword to at least 16 characters and at most 72 UTF-8 bytes for the first startup.");
            }

            context.Admins.Add(new Admin
            {
                Username = "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(initialPassword),
                Role = "Administrator",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            await context.SaveChangesAsync();
        }
    }
}
