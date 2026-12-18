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
