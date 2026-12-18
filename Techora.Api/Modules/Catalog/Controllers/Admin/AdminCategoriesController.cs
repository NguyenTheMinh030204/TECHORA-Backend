using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Catalog.DTOs;
using Techora.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Catalog.Controllers.Admin;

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
