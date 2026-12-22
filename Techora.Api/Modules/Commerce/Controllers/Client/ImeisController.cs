using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Techora.Commerce.DTOs;
using Techora.Commerce.Services;
using Techora.Shared.Contracts;

namespace Techora.Api.Modules.Commerce.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/imeis")]
[Route("api/v1/imeis")]
public sealed class ImeisController : ControllerBase
{
    private readonly IImeiService _service;

    public ImeisController(IImeiService service) => _service = service;

    [HttpGet("warranty/{imeiCode}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PublicWarrantyLookupDto>>> LookupWarranty(
        string imeiCode, CancellationToken ct) =>
        Ok(ApiResponse<PublicWarrantyLookupDto>.Ok(
            "Tra cứu thông tin bảo hành thành công!",
            await _service.LookupWarrantyAsync(imeiCode, ct)));
}
