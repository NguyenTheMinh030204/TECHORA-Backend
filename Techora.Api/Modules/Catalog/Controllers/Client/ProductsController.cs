using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Catalog.DTOs;
using Techora.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Catalog.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/products")]
[Route("api/v1/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductService _service;
    public ProductsController(IProductService service) => _service = service;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ProductListResponseDto>>> GetProducts(
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        [FromQuery] string? search = null,
        [FromQuery] long? brandId = null,
        [FromQuery] long? categoryId = null,
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] int? ram = null,
        [FromQuery] int? rom = null,
        [FromQuery] string? sortBy = "newest",
        CancellationToken ct = default) =>
        Ok(ApiResponse<ProductListResponseDto>.Ok(
            await _service.GetProductsAsync(page, limit, search, brandId, categoryId, minPrice, maxPrice, ram, rom, sortBy, null, includeInactive: false, ct)));

    [HttpGet("featured")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ProductDto>>>> GetFeatured(
        [FromQuery] string type = "NEWEST", [FromQuery] int limit = 12, CancellationToken ct = default) =>
        Ok(ApiResponse<List<ProductDto>>.Ok(await _service.GetFeaturedAsync(type, limit, ct)));

    [HttpGet("compare")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ProductDto>>>> Compare(
        [FromQuery] string ids = "", CancellationToken ct = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => long.TryParse(s, out var v) ? v : 0L)
            .Where(v => v > 0);
        return Ok(ApiResponse<List<ProductDto>>.Ok(await _service.CompareAsync(parsed, ct)));
    }

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetById(long id, CancellationToken ct) =>
        Ok(ApiResponse<ProductDto>.Ok(await _service.GetByIdAsync(id, includeInactive: false, ct)));

    [HttpGet("{id:long}/related")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ProductDto>>>> GetRelated(
        long id, [FromQuery] int limit = 8, CancellationToken ct = default) =>
        Ok(ApiResponse<List<ProductDto>>.Ok(await _service.GetRelatedAsync(id, limit, ct)));
}
