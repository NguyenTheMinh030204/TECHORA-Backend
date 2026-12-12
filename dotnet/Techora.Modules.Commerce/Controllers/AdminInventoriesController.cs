using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Commerce.Dtos;
using Techora.Modules.Commerce.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Modules.Commerce.Controllers;

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/inventories")]
[Route("api/v1/admin/inventories")]
public sealed class AdminInventoriesController : ControllerBase
{
    private readonly IAdminInventoryService _service;

    public AdminInventoriesController(IAdminInventoryService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminInventoryListResponseDto>>> GetAdminInventories(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? keyword = null,
        [FromQuery] string? status = "ALL",
        [FromQuery] bool lowStockOnly = false,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminInventoryListResponseDto>.Ok(
            "Lấy danh sách tồn kho biến thể thành công",
            await _service.GetInventoriesAsync(page, size, keyword, status, lowStockOnly, ct)));

    [HttpPost("adjustments")]
    public async Task<ActionResult<ApiResponse<InventoryAdjustmentResponseDto>>> AdjustInventory(
        [FromBody] InventoryAdjustmentRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<InventoryAdjustmentResponseDto>.Created(
                "Lập phiếu kiểm kê MB05 và cân đối tồn kho thành công!",
                await _service.AdjustInventoryAsync(GetUserId(), request, ct)));

    [HttpGet("transactions")]
    public async Task<ActionResult<ApiResponse<PageResponse<InventoryTransactionItemResponseDto>>>> GetTransactions(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? formCode = null,
        [FromQuery] string? txnType = null,
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<PageResponse<InventoryTransactionItemResponseDto>>.Ok(
            "Truy vấn sổ cái biến động kho thành công",
            await _service.GetTransactionsAsync(page, size, formCode, txnType, startDate, endDate, ct)));

    [HttpGet("low-stock")]
    public async Task<ActionResult<ApiResponse<PageResponse<LowStockItemResponseDto>>>> GetLowStockAlerts(
        [FromQuery] int page = 1, [FromQuery] int size = 10, CancellationToken ct = default) =>
        Ok(ApiResponse<PageResponse<LowStockItemResponseDto>>.Ok(
            "Lấy danh sách cảnh báo tồn kho thấp thành công",
            await _service.GetLowStockAlertsAsync(page, size, ct)));

    [HttpGet("{varId:long}")]
    public async Task<ActionResult<ApiResponse<AdminInventoryDetailResponseDto>>> GetInventoryDetail(
        long varId, CancellationToken ct) =>
        Ok(ApiResponse<AdminInventoryDetailResponseDto>.Ok(
            "Lấy chi tiết tồn kho SKU thành công",
            await _service.GetInventoryDetailAsync(varId, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
