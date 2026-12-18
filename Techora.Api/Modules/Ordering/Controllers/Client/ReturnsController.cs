using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Ordering.DTOs;
using Techora.Ordering.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Ordering.Controllers.Client;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/returns")]
[Route("api/v1/returns")]
public sealed class ReturnsController : ControllerBase
{
    private readonly IReturnService _service;

    public ReturnsController(IReturnService service) => _service = service;

    [HttpGet("my-returns")]
    public async Task<ActionResult<ApiResponse<List<AdminReturnItemResponseDto>>>> GetMyReturns(CancellationToken ct) =>
        Ok(ApiResponse<List<AdminReturnItemResponseDto>>.Ok(
            "Lấy danh sách yêu cầu đổi trả thành công!",
            await _service.GetMyReturnsAsync(GetUserId(), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CreateReturnResponseDto>>> CreateReturn(
        [FromBody] CreateReturnRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CreateReturnResponseDto>.Created(
                "Gửi yêu cầu đổi trả thành công! Nhân viên CSKH sẽ liên hệ hướng dẫn gửi hàng.",
                await _service.CreateReturnAsync(GetUserId(), request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
