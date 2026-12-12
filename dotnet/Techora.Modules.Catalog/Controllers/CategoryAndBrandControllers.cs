using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Catalog.Dtos;
using Techora.Modules.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Modules.Catalog.Controllers;

[ApiController]
[Route("nextgen/api/v1/categories")]
[Route("api/v1/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ICategoryService _service;
    public CategoriesController(ICategoryService service) => _service = service;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<CategoryItemDto>>>> GetCategories(
        [FromQuery] bool includeHidden = false, CancellationToken ct = default) =>
        Ok(ApiResponse<List<CategoryItemDto>>.Ok(await _service.GetTreeAsync(includeHidden, ct)));

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<CategoryItemDto>>> GetById(long id, CancellationToken ct) =>
        Ok(ApiResponse<CategoryItemDto>.Ok(await _service.GetByIdAsync(id, ct)));

    [HttpGet("{id:long}/variant-schema")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<JsonElement?>>> GetVariantSchema(long id, CancellationToken ct) =>
        Ok(ApiResponse<JsonElement?>.Ok(await _service.GetVariantSchemaAsync(id, ct)));
}

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleAdmin},{SecurityConstants.RoleStaff}")]
[Route("nextgen/api/v1/admin/categories")]
[Route("api/v1/admin/categories")]
public sealed class AdminCategoriesController : ControllerBase
{
    private readonly ICategoryService _service;
    public AdminCategoriesController(ICategoryService service) => _service = service;

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CategoryItemDto>>> Create([FromBody] CategoryPayloadRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse<CategoryItemDto>.Created("Tạo danh mục thành công!", await _service.CreateAsync(request, ct)));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<CategoryItemDto>>> Update(long id, [FromBody] CategoryPayloadRequest request, CancellationToken ct) =>
        Ok(ApiResponse<CategoryItemDto>.Ok("Cập nhật danh mục thành công!", await _service.UpdateAsync(id, request, ct)));

    [HttpDelete("{id:long}")]
    [Authorize(Roles = SecurityConstants.RoleAdmin)]
    public async Task<ActionResult<ApiResponse<object>>> Delete(long id, CancellationToken ct)
    {
        await _service.DeleteAsync(id, ct);
        return Ok(ApiResponse<object>.Ok("Đã xóa danh mục thành công!", null));
    }
}

[ApiController]
[Route("nextgen/api/v1/brands")]
[Route("api/v1/brands")]
public sealed class BrandsController : ControllerBase
{
    private readonly IBrandService _service;
    public BrandsController(IBrandService service) => _service = service;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<BrandItemDto>>>> GetBrands(
        [FromQuery] bool includeHidden = false, [FromQuery] long? categoryId = null, CancellationToken ct = default) =>
        Ok(ApiResponse<List<BrandItemDto>>.Ok(await _service.GetBrandsAsync(includeHidden, categoryId, ct)));

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<BrandItemDto>>> GetById(long id, CancellationToken ct) =>
        Ok(ApiResponse<BrandItemDto>.Ok(await _service.GetByIdAsync(id, ct)));
}

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleAdmin},{SecurityConstants.RoleStaff}")]
[Route("nextgen/api/v1/admin/brands")]
[Route("api/v1/admin/brands")]
public sealed class AdminBrandsController : ControllerBase
{
    private readonly IBrandService _service;
    public AdminBrandsController(IBrandService service) => _service = service;

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BrandItemDto>>> Create([FromBody] BrandPayloadRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse<BrandItemDto>.Created("Tạo thương hiệu thành công!", await _service.CreateAsync(request, ct)));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<BrandItemDto>>> Update(long id, [FromBody] BrandPayloadRequest request, CancellationToken ct) =>
        Ok(ApiResponse<BrandItemDto>.Ok("Cập nhật thương hiệu thành công!", await _service.UpdateAsync(id, request, ct)));

    [HttpDelete("{id:long}")]
    [Authorize(Roles = SecurityConstants.RoleAdmin)]
    public async Task<ActionResult<ApiResponse<object>>> Delete(long id, CancellationToken ct)
    {
        await _service.DeleteAsync(id, ct);
        return Ok(ApiResponse<object>.Ok("Đã xóa thương hiệu thành công!", null));
    }

    [HttpDelete("{id:long}/logo")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteLogo(long id, CancellationToken ct)
    {
        await _service.DeleteLogoAsync(id, ct);
        return Ok(ApiResponse<object>.Ok("Đã xóa logo thương hiệu!", null));
    }
}
