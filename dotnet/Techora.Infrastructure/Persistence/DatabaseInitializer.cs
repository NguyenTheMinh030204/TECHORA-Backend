using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Techora.Infrastructure.Persistence.Entities;

namespace Techora.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IHostEnvironment environment,
        CancellationToken ct = default)
    {
        if (environment.IsEnvironment("Testing"))
        {
            return;
        }

        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        var db = scope.ServiceProvider.GetService<TechoraDbContext>();
        if (db is null)
        {
            return;
        }

        // Thử kết nối lại vài lần lúc khởi động phòng trường hợp container MySQL chưa lên kịp.
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                await db.Database.EnsureCreatedAsync(ct);
                break;
            }
            catch (Exception ex) when (attempt < 5)
            {
                logger.LogWarning(ex, "Database not ready yet (attempt {Attempt}/5). Retrying in 2s...", attempt);
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }

        if (!await db.Users.AnyAsync(ct))
        {
            var now = DateTime.UtcNow;
            var hash = BCrypt.Net.BCrypt.HashPassword("Techora@123");
            db.Users.AddRange(
                new UserEntity
                {
                    Role = UserRole.ADMIN,
                    FullName = "TECHORA Admin",
                    Email = "admin@techora.vn",
                    Phone = "0900000001",
                    PasswordHash = hash,
                    Status = UserStatus.ACTIVE,
                    CreatedAt = now,
                    UpdatedAt = now
                },
                new UserEntity
                {
                    Role = UserRole.STAFF,
                    FullName = "TECHORA Staff",
                    Email = "staff@techora.vn",
                    Phone = "0900000002",
                    PasswordHash = hash,
                    Status = UserStatus.ACTIVE,
                    CreatedAt = now,
                    UpdatedAt = now
                },
                new UserEntity
                {
                    Role = UserRole.CUSTOMER,
                    FullName = "Khách hàng TECHORA",
                    Email = "customer@techora.vn",
                    Phone = "0900000003",
                    PasswordHash = hash,
                    Status = UserStatus.ACTIVE,
                    CreatedAt = now,
                    UpdatedAt = now
                });

            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded initial TECHORA bootstrap accounts (admin/staff/customer @techora.vn).");
        }
    }
}
