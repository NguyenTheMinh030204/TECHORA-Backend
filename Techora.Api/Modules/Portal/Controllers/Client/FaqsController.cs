using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Techora.Portal.DTOs;
using Techora.Portal.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Portal.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/faqs")]
[Route("api/v1/faqs")]
public sealed class FaqsController : ControllerBase
{
    private readonly IFaqService _service;

    public FaqsController(IFaqService service) => _service = service;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<FaqGroupResponseDto>>>> GetFaqs(
        [FromQuery] string? category = null, CancellationToken ct = default) =>
        Ok(ApiResponse<List<FaqGroupResponseDto>>.Ok(await _service.GetPublicFaqGroupsAsync(category, ct)));
}
