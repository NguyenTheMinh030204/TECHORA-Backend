using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Techora.Portal.DTOs;
using Techora.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Portal.Controllers.Admin;

[ApiController]
[Authorize(Roles = SecurityConstants.RoleStaff)]
[Route("nextgen/api/v1/admin/chat")]
[Route("api/v1/admin/chat")]
public sealed class AdminChatController : ControllerBase
{
    private readonly IChatService _service;

    public AdminChatController(IChatService service) => _service = service;

    [HttpGet("conversations")]
    public async Task<ActionResult<ApiResponse<AdminChatConversationListResponseDto>>> GetConversations(
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int size = 30,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminChatConversationListResponseDto>.Ok(
            await _service.GetStaffConversationsAsync(status, search, page, size, ct)));

    [HttpGet("conversations/{id:long}/context")]
    public async Task<ActionResult<ApiResponse<ChatCustomerContextDto>>> GetCustomerContext(long id, CancellationToken ct) =>
        Ok(ApiResponse<ChatCustomerContextDto>.Ok(
            await _service.GetCustomerContextAsync(id, ct)));

    [HttpPost("conversations/{id:long}/claim")]
    public async Task<ActionResult<ApiResponse<ChatConversationDto>>> Claim(long id, CancellationToken ct) =>
        Ok(ApiResponse<ChatConversationDto>.Ok(
            "Đã tiếp nhận hỗ trợ khách hàng",
            await _service.ClaimConversationAsync(GetUserId(), id, ct)));

    [HttpPost("conversations/{id:long}/close")]
    public async Task<ActionResult<ApiResponse<ChatConversationDto>>> Close(long id, CancellationToken ct) =>
        Ok(ApiResponse<ChatConversationDto>.Ok(
            "Đã đóng phiên hỗ trợ",
            await _service.CloseConversationAsync(GetUserId(), id, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
