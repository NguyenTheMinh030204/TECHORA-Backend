using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Catalog.Dtos;
using Techora.Modules.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Modules.Catalog.Controllers;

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

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleAdmin},{SecurityConstants.RoleStaff}")]
[Route("nextgen/api/v1/admin/products")]
[Route("api/v1/admin/products")]
public sealed class AdminProductsController : ControllerBase
{
    private readonly IProductService _service;
    public AdminProductsController(IProductService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ProductListResponseDto>>> GetAdminProducts(
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        [FromQuery] string? search = null,
        [FromQuery] long? brandId = null,
        [FromQuery] long? categoryId = null,
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] string? status = null,
        [FromQuery] string? sortBy = "newest",
        CancellationToken ct = default) =>
        Ok(ApiResponse<ProductListResponseDto>.Ok(
            await _service.GetProductsAsync(page, limit, search, brandId, categoryId, minPrice, maxPrice, null, null, sortBy, status, includeInactive: true, ct)));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetDetail(long id, CancellationToken ct) =>
        Ok(ApiResponse<ProductDto>.Ok(await _service.GetByIdAsync(id, includeInactive: true, ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Create([FromBody] CreateAdminProductRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse<ProductDto>.Created("Tạo sản phẩm thành công!", await _service.CreateAsync(request, ct)));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Update(long id, [FromBody] UpdateAdminProductRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ProductDto>.Ok("Cập nhật sản phẩm thành công!", await _service.UpdateAsync(id, request, ct)));

    [HttpPost("{id:long}/variants")]
    public async Task<ActionResult<ApiResponse<ProductVariantDto>>> AddVariant(long id, [FromBody] CreateProductVariantRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse<ProductVariantDto>.Created("Thêm biến thể thành công!", await _service.AddVariantAsync(id, request, ct)));

    [HttpPut("variants/{varId:long}")]
    public async Task<ActionResult<ApiResponse<ProductVariantDto>>> UpdateVariant(long varId, [FromBody] UpdateProductVariantRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ProductVariantDto>.Ok("Cập nhật biến thể thành công!", await _service.UpdateVariantAsync(varId, request, ct)));

    [HttpPatch("{id:long}/status")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> UpdateStatus(long id, [FromBody] UpdateProductStatusRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ProductDto>.Ok("Cập nhật trạng thái sản phẩm thành công!", await _service.UpdateStatusAsync(id, request.Status, ct)));

    [HttpDelete("{productId:long}/images/{imageId:long}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteImage(long productId, long imageId, CancellationToken ct)
    {
        await _service.DeleteImageAsync(productId, imageId, ct);
        return Ok(ApiResponse<object>.Ok("Đã xóa ảnh sản phẩm!", null));
    }
}
