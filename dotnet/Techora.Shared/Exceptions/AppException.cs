namespace Techora.Shared.Exceptions;

public sealed class AppException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public string? Reason { get; }

    public AppException(int statusCode, string errorCode, string message, string? reason = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Reason = reason;
    }

    public static AppException BadRequest(string message, string errorCode = "BAD_REQUEST") =>
        new(400, errorCode, message);

    public static AppException Unauthorized(string message, string errorCode = "UNAUTHENTICATED") =>
        new(401, errorCode, message);

    public static AppException Forbidden(string message, string errorCode = "FORBIDDEN", string? reason = null) =>
        new(403, errorCode, message, reason);

    public static AppException NotFound(string message, string errorCode = "NOT_FOUND") =>
        new(404, errorCode, message);

    public static AppException Conflict(string message, string errorCode = "CONFLICT") =>
        new(409, errorCode, message);

    public static AppException TooManyRequests(string message, string errorCode = "TOO_MANY_REQUESTS") =>
        new(429, errorCode, message);
}
