using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Portal.Services;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Portal.Controllers.Admin;

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/events")]
[Route("api/v1/admin/events")]
[Route("admin/events")]
public sealed class AdminRealtimeController : ControllerBase
{
    private readonly IPortalSseBroadcaster _broadcaster;

    public AdminRealtimeController(IPortalSseBroadcaster broadcaster) => _broadcaster = broadcaster;

    [HttpGet("stream")]
    public async Task StreamPortalEvents(CancellationToken ct)
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        if (!long.TryParse(raw, out var userId))
        {
            throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
        }

        Response.StatusCode = StatusCodes.Status200OK;
        Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        using var subscription = _broadcaster.Subscribe(userId);
        using var heartbeatTimer = new PeriodicTimer(TimeSpan.FromSeconds(25));

        var readTask = subscription.Reader.WaitToReadAsync(ct).AsTask();
        var heartbeatTask = heartbeatTimer.WaitForNextTickAsync(ct).AsTask();

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var completed = await Task.WhenAny(readTask, heartbeatTask);
                if (completed == readTask)
                {
                    if (!await readTask) break;

                    while (subscription.Reader.TryRead(out var frame))
                    {
                        await Response.Body.WriteAsync(Encoding.UTF8.GetBytes(frame), ct);
                    }
                    await Response.Body.FlushAsync(ct);

                    readTask = subscription.Reader.WaitToReadAsync(ct).AsTask();
                }
                else
                {
                    if (!await heartbeatTask) break;
                    await Response.Body.WriteAsync(Encoding.UTF8.GetBytes(": heartbeat\n\n"), ct);
                    await Response.Body.FlushAsync(ct);
                    heartbeatTask = heartbeatTimer.WaitForNextTickAsync(ct).AsTask();
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Client chủ động ngắt kết nối SSE.
        }
    }
}
