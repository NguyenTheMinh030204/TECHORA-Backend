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
