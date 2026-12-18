namespace Techora.Shared.Security;

public static class SecurityConstants
{
    public const string RoleCustomer = "CUSTOMER";
    public const string RoleStaff = "STAFF";
    public const string RoleAdmin = "ADMIN";

    public const string ClaimUserId = "userId";
    public const string ClaimTokenVersion = "tokenVersion";
    public const string ClaimTokenType = "tokenType";

    public const string TokenTypeAccess = "ACCESS";
    public const string TokenTypeRefresh = "REFRESH";

    public const string RefreshCookieName = "nextgen_refresh_token";
    public const string RefreshCookiePath = "/";
}
