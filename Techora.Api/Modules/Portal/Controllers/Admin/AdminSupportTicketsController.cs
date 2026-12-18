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

namespace Techora.Api.Modules.Portal.Controllers.Admin;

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
