using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Catalog.Dtos;
using Techora.Modules.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Modules.Catalog.Controllers;

[ApiController]
[Route("nextgen/api/v1/reviews")]
[Route("api/v1/reviews")]
public sealed class ReviewsController : ControllerBase
{
    private readonly IReviewService _service;
    public ReviewsController(IReviewService service) => _service = service;

    [HttpGet("product/{prodId:long}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ProductReviewsResponseDto>>> GetProductReviews(
        long prodId, [FromQuery] int page = 1, [FromQuery] int size = 10, CancellationToken ct = default) =>
        Ok(ApiResponse<ProductReviewsResponseDto>.Ok(await _service.GetProductReviewsAsync(prodId, page, size, ct)));

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<ApiResponse<ReviewItemDto>>> CreateReview(
        [FromBody] CreateReviewRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var result = await _service.CreateReviewAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ReviewItemDto>.Created("Gửi đánh giá sản phẩm thành công!", result));
    }

    [HttpGet("my-reviewed-items")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<List<long>>>> GetMyReviewedItems(CancellationToken ct) =>
        Ok(ApiResponse<List<long>>.Ok(await _service.GetMyReviewedItemIdsAsync(GetUserId(), ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleAdmin},{SecurityConstants.RoleStaff}")]
[Route("nextgen/api/v1/admin/reviews")]
[Route("api/v1/admin/reviews")]
public sealed class AdminReviewsController : ControllerBase
{
    private readonly IReviewService _service;
    public AdminReviewsController(IReviewService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminReviewsResponseDto>>> GetAdminReviews(
        [FromQuery] int page = 1,
        [FromQuery] int size = 15,
        [FromQuery] string? status = null,
        [FromQuery] int? rating = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminReviewsResponseDto>.Ok(await _service.GetAdminReviewsAsync(page, size, status, rating, search, ct)));

    [HttpPut("{id:long}/reply")]
    public async Task<ActionResult<ApiResponse<ReviewItemDto>>> Reply(long id, [FromBody] ReplyReviewRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ReviewItemDto>.Ok("Đã đăng phản hồi chính thức từ TECHORA thành công!", await _service.ReplyReviewAsync(id, request.Reply, ct)));

    [HttpPatch("{id:long}/visibility")]
    [HttpPut("{id:long}/visibility")]
    public async Task<ActionResult<ApiResponse<ReviewItemDto>>> UpdateVisibility(long id, [FromBody] UpdateReviewVisibilityRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ReviewItemDto>.Ok("Cập nhật trạng thái hiển thị đánh giá thành công!", await _service.UpdateVisibilityAsync(id, request.Status, ct)));
}
