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
