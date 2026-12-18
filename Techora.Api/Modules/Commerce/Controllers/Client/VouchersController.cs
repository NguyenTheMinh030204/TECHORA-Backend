using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Commerce.DTOs;
using Techora.Commerce.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Commerce.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/vouchers")]
[Route("api/v1/vouchers")]
public sealed class VouchersController : ControllerBase
{
    private readonly IVoucherService _service;

    public VouchersController(IVoucherService service) => _service = service;

    [HttpGet("valid")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ValidVoucherResponseDto>>>> GetValidVouchers(
        [FromQuery] decimal? minOrderValue = null, CancellationToken ct = default) =>
        Ok(ApiResponse<List<ValidVoucherResponseDto>>.Ok(
            "Lấy danh sách mã giảm giá khả dụng thành công",
            await _service.GetValidVouchersAsync(minOrderValue, ct)));

    [HttpPost("apply")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<ApplyVoucherResponseDto>>> ApplyVoucher(
        [FromBody] ApplyVoucherRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ApplyVoucherResponseDto>.Ok(
            "Áp dụng mã giảm giá thành công!",
            await _service.ApplyVoucherAsync(request, ct)));
}
