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
