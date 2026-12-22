using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;

namespace Techora.Api.Data;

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

        if (db.Database.IsRelational())
        {
            await EnsureUserAvatarColumnAsync(db, logger, ct);
            await EnsureImeiSchemaAsync(db, logger, ct);
            await EnsureLiveChatTablesAsync(db, ct);
            await EnsureUserSearchHistoryTableAsync(db, ct);
            await EnsureOrderIdempotencyIndexAsync(db, logger, ct);
        }

        // Chỉ seed tài khoản mẫu ở Development để tránh tạo sẵn mật khẩu mặc định trên Production.
        if (environment.IsDevelopment() && !await db.Users.AnyAsync(ct))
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

    private static async Task EnsureUserAvatarColumnAsync(TechoraDbContext db, ILogger logger, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE users ADD COLUMN avatar_url VARCHAR(1000) NULL AFTER phone;",
                ct);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Skipping ALTER TABLE users ADD COLUMN avatar_url (likely already exists).");
        }
    }

    private static async Task EnsureImeiSchemaAsync(TechoraDbContext db, ILogger logger, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE products ADD COLUMN track_imei TINYINT(1) NOT NULL DEFAULT 0 AFTER sold_count;",
                ct);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Skipping ALTER TABLE products ADD COLUMN track_imei (likely already exists).");
        }

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS product_imeis (
                imei_id BIGINT NOT NULL AUTO_INCREMENT,
                variant_id BIGINT NOT NULL,
                imei_code VARCHAR(64) NOT NULL,
                status VARCHAR(32) NOT NULL DEFAULT 'IN_STOCK',
                order_id BIGINT NULL,
                order_item_id BIGINT NULL,
                warranty_months INT NOT NULL DEFAULT 12,
                sold_at DATETIME(6) NULL,
                warranty_expires_at DATETIME(6) NULL,
                notes VARCHAR(500) NULL,
                created_at DATETIME(6) NOT NULL,
                updated_at DATETIME(6) NOT NULL,
                PRIMARY KEY (imei_id),
                UNIQUE KEY uk_product_imeis_code (imei_code),
                INDEX idx_product_imeis_variant_status (variant_id, status),
                INDEX idx_product_imeis_order (order_id)
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS imei_histories (
                history_id BIGINT NOT NULL AUTO_INCREMENT,
                imei_id BIGINT NOT NULL,
                action VARCHAR(40) NOT NULL,
                order_id BIGINT NULL,
                performed_by_user_id BIGINT NULL,
                note VARCHAR(500) NULL,
                created_at DATETIME(6) NOT NULL,
                PRIMARY KEY (history_id),
                INDEX idx_imei_histories_imei_created (imei_id, created_at)
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """, ct);
    }

    private static async Task EnsureLiveChatTablesAsync(TechoraDbContext db, CancellationToken ct)
    {
        // EnsureCreatedAsync does not add new tables to an already-populated MySQL schema.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS chat_conversations (
                conversation_id BIGINT NOT NULL AUTO_INCREMENT,
                customer_id BIGINT NOT NULL,
                assigned_staff_id BIGINT NULL,
                status VARCHAR(32) NOT NULL DEFAULT 'OPEN',
                last_message_preview VARCHAR(500) NULL,
                last_message_at DATETIME(6) NOT NULL,
                customer_unread_count INT NOT NULL DEFAULT 0,
                staff_unread_count INT NOT NULL DEFAULT 0,
                created_at DATETIME(6) NOT NULL,
                updated_at DATETIME(6) NOT NULL,
                PRIMARY KEY (conversation_id),
                INDEX idx_chat_conv_customer (customer_id),
                INDEX idx_chat_conv_status_last (status, last_message_at)
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS chat_messages (
                message_id BIGINT NOT NULL AUTO_INCREMENT,
                conversation_id BIGINT NOT NULL,
                sender_id BIGINT NULL,
                sender_role VARCHAR(32) NOT NULL,
                message_type VARCHAR(32) NOT NULL DEFAULT 'TEXT',
                content LONGTEXT NOT NULL,
                metadata_json LONGTEXT NULL,
                is_read TINYINT(1) NOT NULL DEFAULT 0,
                created_at DATETIME(6) NOT NULL,
                PRIMARY KEY (message_id),
                INDEX idx_chat_msg_conv_created (conversation_id, created_at)
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """, ct);
    }

    private static async Task EnsureUserSearchHistoryTableAsync(TechoraDbContext db, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS user_search_histories (
                search_history_id BIGINT NOT NULL AUTO_INCREMENT,
                user_id BIGINT NOT NULL,
                keyword VARCHAR(120) NOT NULL,
                normalized_keyword VARCHAR(120) NOT NULL,
                searched_at DATETIME(6) NOT NULL,
                PRIMARY KEY (search_history_id),
                UNIQUE KEY uk_user_search_history_kw (user_id, normalized_keyword),
                INDEX idx_user_search_history_recent (user_id, searched_at)
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """, ct);
    }

    private static async Task EnsureOrderIdempotencyIndexAsync(TechoraDbContext db, ILogger logger, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "CREATE UNIQUE INDEX uk_orders_user_idempotency ON orders (user_id, idempotency_key);",
                ct);
        }
        catch (Exception ex) when (ex.Message.Contains("Duplicate key name", StringComparison.OrdinalIgnoreCase))
        {
            // Index already exists on existing database.
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Skipped creating uk_orders_user_idempotency index.");
        }
    }
}
