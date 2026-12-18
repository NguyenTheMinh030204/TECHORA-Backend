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
[Authorize]
[Route("nextgen/api/v1/cart")]
[Route("api/v1/cart")]
public sealed class CartController : ControllerBase
{
    private readonly ICartService _service;

    public CartController(ICartService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<CartResponseDto>>> GetCart(CancellationToken ct) =>
        Ok(ApiResponse<CartResponseDto>.Ok("Lấy thông tin giỏ hàng thành công", await _service.GetCartAsync(GetUserId(), ct)));

    [HttpPost("items")]
    public async Task<ActionResult<ApiResponse<CartItemAddResponseDto>>> AddItem(
        [FromBody] CartItemAddRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CartItemAddResponseDto>.Created(
                "Đã thêm sản phẩm vào giỏ hàng thành công!",
                await _service.AddItemAsync(GetUserId(), request, ct)));

    [HttpPut("items/{itemId:long}")]
    public async Task<ActionResult<ApiResponse<CartItemUpdateResponseDto>>> UpdateItemQuantity(
        long itemId, [FromBody] CartItemUpdateRequest request, CancellationToken ct) =>
        Ok(ApiResponse<CartItemUpdateResponseDto>.Ok(
            "Cập nhật số lượng thành công!",
            await _service.UpdateItemQuantityAsync(GetUserId(), itemId, request, ct)));

    [HttpDelete("items/{itemId:long}")]
    public async Task<ActionResult<ApiResponse<CartItemDeleteResponseDto>>> RemoveItem(
        long itemId, CancellationToken ct) =>
        Ok(ApiResponse<CartItemDeleteResponseDto>.Ok(
            "Đã xóa sản phẩm khỏi giỏ hàng!",
            await _service.RemoveItemAsync(GetUserId(), itemId, ct)));

    [HttpDelete("clear")]
    public async Task<ActionResult<ApiResponse<object>>> ClearCart(CancellationToken ct)
    {
        await _service.ClearCartAsync(GetUserId(), ct);
        return Ok(ApiResponse<object>.Ok("Đã làm trống giỏ hàng thành công!", null));
    }

    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<CartSyncResponseDto>>> SyncCart(
        [FromBody] CartSyncRequest request, CancellationToken ct) =>
        Ok(ApiResponse<CartSyncResponseDto>.Ok(
            "Đồng bộ giỏ hàng thành công!",
            await _service.SyncCartAsync(GetUserId(), request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}

[ApiController]
[Authorize]
[Route("nextgen/api/v1/wishlists")]
[Route("api/v1/wishlists")]
public sealed class WishlistsController : ControllerBase
{
    private readonly IWishlistService _service;

    public WishlistsController(IWishlistService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<WishlistListResponseDto>>> GetWishlist(
        [FromQuery] int page = 1, [FromQuery] int size = 10, CancellationToken ct = default) =>
        Ok(ApiResponse<WishlistListResponseDto>.Ok(await _service.GetMyWishlistAsync(GetUserId(), page, size, ct)));

    [HttpPost("toggle")]
    public async Task<ActionResult<ApiResponse<WishlistToggleResponseDto>>> Toggle(
        [FromBody] WishlistToggleRequest request, CancellationToken ct) =>
        Ok(ApiResponse<WishlistToggleResponseDto>.Ok(await _service.ToggleAsync(GetUserId(), request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
