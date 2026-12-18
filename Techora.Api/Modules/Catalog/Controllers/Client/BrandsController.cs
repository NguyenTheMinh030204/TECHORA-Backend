using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Catalog.DTOs;
using Techora.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Catalog.Controllers.Client;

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
