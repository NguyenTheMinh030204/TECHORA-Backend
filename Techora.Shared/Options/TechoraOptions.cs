namespace Techora.Shared.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "techora-api";
    public string Audience { get; set; } = "techora-client";
    public long AccessExpirationSeconds { get; set; } = 1800;
    public long RefreshExpirationSeconds { get; set; } = 604800;
}

public sealed class AuthOptions
{
    public const string SectionName = "Auth";
    public bool LoginOtpRequired { get; set; } = false;
    public bool CookieSecure { get; set; } = false;
    public int OtpTtlSeconds { get; set; } = 120;
    public int OtpCooldownSeconds { get; set; } = 60;
    public int OtpMaxAttempts { get; set; } = 5;
    public string GoogleClientId { get; set; } = string.Empty;
}

public sealed class MailOptions
{
    public const string SectionName = "Mail";
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromName { get; set; } = "TECHORA";
}

public sealed class SmsOptions
{
    public const string SectionName = "Sms";
    public string ApiUrl { get; set; } = "https://rest.esms.vn/MainService.svc/json/SendMultipleMessage_V4_post_json/";
    public string ApiKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string Brandname { get; set; } = "TECHORA";
    public int SmsType { get; set; } = 2;
    public bool Sandbox { get; set; } = true;
    public string OtpTemplate { get; set; } = "Ma xac nhan TECHORA cua ban la {0}";
}

public sealed class MinioOptions
{
    public const string SectionName = "Minio";
    public string Endpoint { get; set; } = "http://127.0.0.1:9010";
    public string PublicEndpoint { get; set; } = "http://localhost:9010";
    public string AccessKey { get; set; } = "techoraadmin";
    public string SecretKey { get; set; } = "techoraadmin123";
    public string ProductsBucket { get; set; } = "products";
    public string BrandsBucket { get; set; } = "brands";
    public string ReviewsBucket { get; set; } = "reviews";
    public string BannersBucket { get; set; } = "banner";
    public string AvatarsBucket { get; set; } = "avatars";
    public bool PublicRead { get; set; } = true;
    public int PresignedUploadExpiryMinutes { get; set; } = 15;
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
}

public sealed class InventoryResilienceOptions
{
    public const string SectionName = "InventoryResilience";
    public bool Enabled { get; set; } = true;
    public int FailureThreshold { get; set; } = 5;
    public int OpenDurationMs { get; set; } = 15000;
    public int MaxConcurrent { get; set; } = 100;
    public int AcquireTimeoutMs { get; set; } = 2000;
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";
    public bool Enabled { get; set; } = true;
    public int AuthPermitLimit { get; set; } = 10;
    public int AuthWindowSeconds { get; set; } = 60;
    public int CheckoutPermitLimit { get; set; } = 15;
    public int CheckoutWindowSeconds { get; set; } = 60;
    public int PublicPermitLimit { get; set; } = 180;
    public int PublicWindowSeconds { get; set; } = 60;
}
