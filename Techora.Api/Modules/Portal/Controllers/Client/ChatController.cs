using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Techora.Portal.DTOs;
using Techora.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Portal.Controllers.Client;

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
