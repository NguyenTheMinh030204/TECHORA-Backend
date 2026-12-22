using System.Diagnostics;
using System.Text.Json;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Api.Middlewares;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, ex.Message, ex.ErrorCode, ex.Reason);
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            _logger.LogError(ex, "Unhandled exception on {Method} {Path} (TraceId: {TraceId})", context.Request.Method, context.Request.Path, traceId);
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError, "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.", "INTERNAL_SERVER_ERROR", null);
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string message, string? errorCode, string? reason)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";

        var payload = ApiResponse<object>.Fail(statusCode, message, errorCode, reason);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOpts));
    }
}
