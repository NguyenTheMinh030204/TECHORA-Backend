using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Portal.Dtos;
using Techora.Modules.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Modules.Portal.Controllers;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/chat")]
[Route("api/v1/chat")]
public sealed class ChatController : ControllerBase
{
    private readonly IChatService _service;

    public ChatController(IChatService service) => _service = service;

    [HttpGet("my-conversation")]
    [Authorize(Roles = SecurityConstants.RoleCustomer)]
    public async Task<ActionResult<ApiResponse<ChatConversationDto>>> GetOrCreateMyConversation(CancellationToken ct) =>
        Ok(ApiResponse<ChatConversationDto>.Ok(
            await _service.GetOrCreateMyConversationAsync(GetUserId(), ct)));

    [HttpGet("conversations/{id:long}/messages")]
    public async Task<ActionResult<ApiResponse<ChatMessagesPageDto>>> GetMessages(
        long id,
        [FromQuery] long? beforeMessageId = null,
        [FromQuery] int limit = 50,
        CancellationToken ct = default) =>
        Ok(ApiResponse<ChatMessagesPageDto>.Ok(
            await _service.GetMessagesAsync(GetUserId(), GetUserRole(), id, beforeMessageId, limit, ct)));

    [HttpPost("conversations/{id:long}/messages")]
    public async Task<ActionResult<ApiResponse<ChatMessageDto>>> SendMessage(
        long id, [FromBody] ChatSendMessageRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ChatMessageDto>.Ok(
            "Gửi tin nhắn thành công",
            await _service.SendMessageAsync(GetUserId(), GetUserRole(), id, request, ct)));

    [HttpPost("conversations/{id:long}/read")]
    public async Task<ActionResult<ApiResponse<ChatConversationDto>>> MarkRead(long id, CancellationToken ct) =>
        Ok(ApiResponse<ChatConversationDto>.Ok(
            await _service.MarkAsReadAsync(GetUserId(), GetUserRole(), id, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }

    private string GetUserRole() =>
        User.FindFirst(ClaimTypes.Role)?.Value ?? SecurityConstants.RoleCustomer;
}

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
