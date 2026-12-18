using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Ordering.DTOs;
using Techora.Ordering.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Ordering.Controllers.Admin;

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/payments")]
[Route("api/v1/admin/payments")]
public sealed class AdminPaymentsController : ControllerBase
{
    private readonly IPaymentService _service;

    public AdminPaymentsController(IPaymentService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminPaymentListResponseDto>>> GetPayments(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? status = null,
        [FromQuery] string? method = null,
        [FromQuery] string? search = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminPaymentListResponseDto>.Ok(
            await _service.GetAdminPaymentsAsync(page, size, status, method, search, fromDate, toDate, ct)));

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<PaymentLedgerSummaryResponseDto>>> GetSummary(
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<PaymentLedgerSummaryResponseDto>.Ok(
            await _service.GetLedgerSummaryAsync(fromDate, toDate, ct)));
}
