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
        await context.Database.MigrateAsync();

```
    if (await context.Admins.AnyAsync())
    {
        return;
    }

    var password = configuration["Admin:InitialPassword"];
    if (string.IsNullOrWhiteSpace(password) || password.Length < 16 || Encoding.UTF8.GetByteCount(password) > 72)
    {
        throw new InvalidOperationException("First startup requires an explicitly configured Admin:InitialPassword of at least 16 characters and at most 72 UTF-8 bytes.");
    }

    context.Admins.Add(new Admin
    {
        Username = "admin",
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        Role = "Administrator",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    });
    await context.SaveChangesAsync();
}
```

}