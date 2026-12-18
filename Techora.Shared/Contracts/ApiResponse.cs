using System.Text.Json.Serialization;

namespace Techora.Shared.Contracts;

public sealed class ApiResponse<T>
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Error { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public T? Data { get; init; }

    public string Timestamp { get; init; } = DateTimeOffset.UtcNow.ToString("O");

    public static ApiResponse<T> Ok(T? data) => new()
    {
        Success = true,
        StatusCode = 200,
        Data = data
    };

    public static ApiResponse<T> Ok(string message, T? data) => new()
    {
        Success = true,
        StatusCode = 200,
        Message = message,
        Data = data
    };

    public static ApiResponse<T> Created(string message, T? data) => new()
    {
        Success = true,
        StatusCode = 201,
        Message = message,
        Data = data
    };

    public static ApiResponse<T> Fail(int statusCode, string message, string? error = null, string? reason = null) => new()
    {
        Success = false,
        StatusCode = statusCode,
        Message = message,
        Error = error,
        Reason = reason
    };
}
