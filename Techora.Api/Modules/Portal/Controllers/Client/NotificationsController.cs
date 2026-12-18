using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Techora.Portal.DTOs;
using Techora.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Portal.Controllers.Client;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/notifications")]
[Route("api/v1/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _service;

    public NotificationsController(INotificationService service) => _service = service;

    [HttpGet("unread-count")]
    public async Task<ActionResult<ApiResponse<long?>>> GetUnreadCount(CancellationToken ct) =>
        Ok(ApiResponse<long?>.Ok(await _service.GetUnreadCountAsync(GetUserId(), ct)));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<NotificationListResponseDto>>> GetNotifications(
        [FromQuery] int page = 1, [FromQuery] int size = 10, CancellationToken ct = default) =>
        Ok(ApiResponse<NotificationListResponseDto>.Ok(await _service.GetMyNotificationsAsync(GetUserId(), page, size, ct)));

    [HttpPatch("{id:long}/read")]
    public async Task<ActionResult<ApiResponse<NotificationReadResponseDto>>> MarkRead(long id, CancellationToken ct) =>
        Ok(ApiResponse<NotificationReadResponseDto>.Ok(
            "Đã đánh dấu thông báo là đã đọc", await _service.MarkReadAsync(GetUserId(), id, ct)));

    [HttpPatch("read-all")]
    public async Task<ActionResult<ApiResponse<NotificationReadResponseDto>>> MarkAllRead(CancellationToken ct) =>
        Ok(ApiResponse<NotificationReadResponseDto>.Ok(
            "Đã đánh dấu tất cả thông báo là đã đọc", await _service.MarkAllReadAsync(GetUserId(), ct)));

    [HttpDelete("{id:long}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(long id, CancellationToken ct)
    {
        await _service.DeleteAsync(GetUserId(), id, ct);
        return Ok(ApiResponse<object>.Ok("Xóa thông báo thành công", null));
    }

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
