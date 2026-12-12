using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Portal.Dtos;
using Techora.Modules.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Modules.Portal.Controllers;

[ApiController]
[Authorize(Roles = SecurityConstants.RoleAdmin)]
[Route("nextgen/api/v1/admin/reports")]
[Route("api/v1/admin/reports")]
public sealed class AdminReportsController : ControllerBase
{
    private readonly IAdminReportsService _service;

    public AdminReportsController(IAdminReportsService service) => _service = service;

    [HttpGet("top-selling")]
    public async Task<ActionResult<ApiResponse<List<TopSellingItemResponseDto>>>> GetTopSelling(
        [FromQuery] string metric = "REVENUE",
        [FromQuery] string scope = "VARIANT",
        [FromQuery] int limit = 10,
        [FromQuery] string timeRange = "ALL",
        [FromQuery] long? categoryId = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<List<TopSellingItemResponseDto>>.Ok(
            "Lấy báo cáo Top sản phẩm bán chạy thành công",
            await _service.GetTopSellingAsync(metric, scope, limit, timeRange, categoryId, ct)));

    [HttpGet("slow-moving")]
    public async Task<ActionResult<ApiResponse<SlowMovingReportResponseDto>>> GetSlowMoving(
        [FromQuery] int minDays = 30,
        [FromQuery] int maxUnitsSold = 2,
        [FromQuery] string? keyword = null,
        [FromQuery] string severity = "ALL",
        [FromQuery] string sortBy = "CAPITAL",
        [FromQuery] long? categoryId = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<SlowMovingReportResponseDto>.Ok(
            "Lấy danh sách sản phẩm bán chậm và đề xuất chính sách xả kho thành công",
            await _service.GetSlowMovingAsync(minDays, maxUnitsSold, keyword, severity, sortBy, categoryId, ct)));

    [HttpGet("revenue-analytics")]
    public async Task<ActionResult<ApiResponse<RevenueAnalyticsResponseDto>>> GetRevenueAnalytics(
        [FromQuery] string period = "DAY", CancellationToken ct = default) =>
        Ok(ApiResponse<RevenueAnalyticsResponseDto>.Ok(
            "Lấy phân tích biểu đồ doanh thu thành công",
            await _service.GetRevenueAnalyticsAsync(period, ct)));
}
