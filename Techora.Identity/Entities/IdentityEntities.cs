namespace Techora.Identity.Entities;

public enum UserRole
{
    CUSTOMER,
    STAFF,
    ADMIN
}

public enum UserStatus
{
    ACTIVE,
    LOCKED
}

public sealed class UserEntity
{
    public long UserId { get; set; }
    public UserRole Role { get; set; } = UserRole.CUSTOMER;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? AvatarUrl { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public UserStatus Status { get; set; } = UserStatus.ACTIVE;
    public string? LockReason { get; set; }
    public long TokenVersion { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<UserAddressEntity> Addresses { get; set; } = new List<UserAddressEntity>();

    public long BumpTokenVersion()
    {
        TokenVersion += 1;
        return TokenVersion;
    }
}

public sealed class UserAddressEntity
{
    public long AddressId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;

    public string RecipientName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? ProvinceCode { get; set; }
    public string? ProvinceName { get; set; }
    public string? WardCode { get; set; }
    public string? WardName { get; set; }
    public string? StreetDetail { get; set; }
    public string AddressLine { get; set; } = string.Empty;
    public bool IsDefault { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class AuditLogEntity
{
    public long LogId { get; set; }
    public long? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class UserSearchHistoryEntity
{
    public long SearchHistoryId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public string Keyword { get; set; } = string.Empty;
    public string NormalizedKeyword { get; set; } = string.Empty;
    public DateTime SearchedAt { get; set; } = DateTime.UtcNow;
}
