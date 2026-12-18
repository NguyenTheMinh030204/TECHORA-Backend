using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Techora.Modules.Portal.Dtos;
using Techora.Modules.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Modules.Portal.Controllers;

[ApiController]
[Route("nextgen/api/v1/banners")]
[Route("api/v1/banners")]
public sealed class BannersController : ControllerBase
{
    private readonly MinioOptions _minio;

    public BannersController(IOptions<MinioOptions> minio) => _minio = minio.Value;

    [HttpGet]
    [AllowAnonymous]
    public ActionResult<ApiResponse<List<BannerItemDto>>> GetActiveBanners()
    {
        var baseUrl = (_minio.PublicEndpoint ?? _minio.Endpoint).TrimEnd('/');
        var bucket = _minio.BannersBucket;
        var banners = new List<BannerItemDto>
        {
            new(
                1,
                "GIỜ VÀNG FLASH SALE",
                "Săn deal cực hot – Đón công nghệ đỉnh cao",
                $"{baseUrl}/{bucket}/banner1.png",
                "/products?sale=true",
                "Săn Deal Flash Sale",
                "FLASH_SALE"),
            new(
                2,
                "LAPTOP & PC CAO CẤP",
                "Hiệu năng vượt trội • Kết nối tương lai",
                $"{baseUrl}/{bucket}/banner2.png",
                "/products?category=laptop",
                "Khám Phá Laptop & PC",
                "LAPTOP_PC")
        };

        return Ok(ApiResponse<List<BannerItemDto>>.Ok("Lấy danh sách banner thành công", banners));
    }
}

[ApiController]
[Route("nextgen/api/v1/faqs")]
[Route("api/v1/faqs")]
public sealed class FaqsController : ControllerBase
{
    private readonly IFaqService _service;

    public FaqsController(IFaqService service) => _service = service;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<FaqGroupResponseDto>>>> GetFaqs(
        [FromQuery] string? category = null, CancellationToken ct = default) =>
        Ok(ApiResponse<List<FaqGroupResponseDto>>.Ok(await _service.GetPublicFaqGroupsAsync(category, ct)));
}

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/faqs")]
[Route("api/v1/admin/faqs")]
public sealed class AdminFaqsController : ControllerBase
{
    private readonly IFaqService _service;

    public AdminFaqsController(IFaqService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<FaqResponseDto>>>> GetAdminFaqs(CancellationToken ct) =>
        Ok(ApiResponse<List<FaqResponseDto>>.Ok("Lấy danh sách FAQ thành công", await _service.GetAdminFaqsAsync(ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<FaqResponseDto>>> CreateFaq(
        [FromBody] FaqRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<FaqResponseDto>.Created("Thêm FAQ thành công", await _service.CreateFaqAsync(request, ct)));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<FaqResponseDto>>> UpdateFaq(
        long id, [FromBody] FaqRequest request, CancellationToken ct) =>
        Ok(ApiResponse<FaqResponseDto>.Ok("Cập nhật FAQ thành công", await _service.UpdateFaqAsync(id, request, ct)));

    [HttpDelete("{id:long}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteFaq(long id, CancellationToken ct)
    {
        await _service.DeleteFaqAsync(id, ct);
        return Ok(ApiResponse<object>.Ok("Xóa FAQ thành công", null));
    }
}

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

[ApiController]
[Authorize]
[Route("nextgen/api/v1/support-tickets")]
[Route("api/v1/support-tickets")]
public sealed class SupportTicketsController : ControllerBase
{
    private readonly ISupportTicketService _service;

    public SupportTicketsController(ISupportTicketService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<SupportTicketResponseDto>>>> GetMyTickets(CancellationToken ct) =>
        Ok(ApiResponse<List<SupportTicketResponseDto>>.Ok(
            "Lấy danh sách phiếu hỗ trợ thành công", await _service.GetMyTicketsAsync(GetUserId(), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<SupportTicketResponseDto>>> CreateTicket(
        [FromBody] SupportTicketCreateRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<SupportTicketResponseDto>.Created(
                "Gửi phiếu hỗ trợ thành công", await _service.CreateTicketAsync(GetUserId(), request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/support-tickets")]
[Route("api/v1/admin/support-tickets")]
public sealed class AdminSupportTicketsController : ControllerBase
{
    private readonly ISupportTicketService _service;

    public AdminSupportTicketsController(ISupportTicketService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminSupportTicketListResponseDto>>> GetAdminTickets(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? status = null,
        [FromQuery] string? priority = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminSupportTicketListResponseDto>.Ok(
            await _service.GetAdminTicketsAsync(page, size, status, priority, search, ct)));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<SupportTicketResponseDto>>> UpdateTicket(
        long id, [FromBody] SupportTicketResolveRequest request, CancellationToken ct) =>
        Ok(ApiResponse<SupportTicketResponseDto>.Ok(
            "Cập nhật phiếu hỗ trợ thành công", await _service.UpdateTicketAsync(GetUserId(), id, request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}

[ApiController]
[Authorize(Roles = SecurityConstants.RoleAdmin)]
[Route("nextgen/api/v1/admin/audit-logs")]
[Route("api/v1/admin/audit-logs")]
public sealed class AdminAuditLogsController : ControllerBase
{
    private readonly IAdminAuditLogService _service;

    public AdminAuditLogsController(IAdminAuditLogService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AuditLogListResponseDto>>> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int size = 20,
        [FromQuery] long? userId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityName = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AuditLogListResponseDto>.Ok(
            await _service.GetLogsAsync(page, size, userId, action, entityName, fromDate, toDate, search, ct)));
}
