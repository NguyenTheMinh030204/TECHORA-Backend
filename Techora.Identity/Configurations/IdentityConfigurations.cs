using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Techora.Identity.Entities;

namespace Techora.Identity.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> e)
    {
        e.ToTable("users");
        e.HasKey(x => x.UserId);
        e.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedOnAdd();
        e.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(32).IsRequired();
        e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(150).IsRequired();
        e.Property(x => x.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
        e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30);
        e.Property(x => x.AvatarUrl).HasColumnName("avatar_url").HasMaxLength(1000);
        e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
        e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        e.Property(x => x.LockReason).HasColumnName("lock_reason").HasMaxLength(500);
        e.Property(x => x.TokenVersion).HasColumnName("token_version").HasDefaultValue(0L);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        e.HasIndex(x => x.Email).IsUnique().HasDatabaseName("uk_users_email");
        e.HasIndex(x => x.Phone).IsUnique().HasDatabaseName("uk_users_phone");
    }
}

public sealed class UserAddressConfiguration : IEntityTypeConfiguration<UserAddressEntity>
{
    public void Configure(EntityTypeBuilder<UserAddressEntity> e)
    {
        e.ToTable("user_addresses");
        e.HasKey(x => x.AddressId);
        e.Property(x => x.AddressId).HasColumnName("address_id").ValueGeneratedOnAdd();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(150).IsRequired();
        e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30).IsRequired();
        e.Property(x => x.ProvinceCode).HasColumnName("province_code").HasMaxLength(32);
        e.Property(x => x.ProvinceName).HasColumnName("province_name").HasMaxLength(120);
        e.Property(x => x.WardCode).HasColumnName("ward_code").HasMaxLength(32);
        e.Property(x => x.WardName).HasColumnName("ward_name").HasMaxLength(120);
        e.Property(x => x.StreetDetail).HasColumnName("street_detail").HasMaxLength(255);
        e.Property(x => x.AddressLine).HasColumnName("address_line").HasMaxLength(500).IsRequired();
        e.Property(x => x.IsDefault).HasColumnName("is_default").HasDefaultValue(false);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        e.HasOne(x => x.User)
            .WithMany(u => u.Addresses)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLogEntity>
{
    public void Configure(EntityTypeBuilder<AuditLogEntity> e)
    {
        e.ToTable("audit_logs");
        e.HasKey(x => x.LogId);
        e.Property(x => x.LogId).HasColumnName("log_id").ValueGeneratedOnAdd();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.Action).HasColumnName("action").HasMaxLength(100).IsRequired();
        e.Property(x => x.EntityName).HasColumnName("entity_name").HasMaxLength(100).IsRequired();
        e.Property(x => x.EntityId).HasColumnName("entity_id").HasMaxLength(100);
        e.Property(x => x.OldValue).HasColumnName("old_value");
        e.Property(x => x.NewValue).HasColumnName("new_value");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.HasIndex(x => new { x.EntityName, x.EntityId, x.CreatedAt }).HasDatabaseName("idx_audit_logs_entity_created");
    }
}

public sealed class UserSearchHistoryConfiguration : IEntityTypeConfiguration<UserSearchHistoryEntity>
{
    public void Configure(EntityTypeBuilder<UserSearchHistoryEntity> e)
    {
        e.ToTable("user_search_histories");
        e.HasKey(x => x.SearchHistoryId);
        e.Property(x => x.SearchHistoryId).HasColumnName("search_history_id").ValueGeneratedOnAdd();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.Keyword).HasColumnName("keyword").HasMaxLength(120).IsRequired();
        e.Property(x => x.NormalizedKeyword).HasColumnName("normalized_keyword").HasMaxLength(120).IsRequired();
        e.Property(x => x.SearchedAt).HasColumnName("searched_at");
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => new { x.UserId, x.NormalizedKeyword }).IsUnique().HasDatabaseName("uk_user_search_history_kw");
        e.HasIndex(x => new { x.UserId, x.SearchedAt }).HasDatabaseName("idx_user_search_history_recent");
    }
}
