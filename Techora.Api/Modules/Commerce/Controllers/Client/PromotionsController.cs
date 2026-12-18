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
[Route("nextgen/api/v1/promotions")]
[Route("api/v1/promotions")]
public sealed class PromotionsController : ControllerBase
{
    private readonly IPromotionService _service;

    public PromotionsController(IPromotionService service) => _service = service;

    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ActivePromotionResponseDto>>>> GetActivePromotions(CancellationToken ct)
    {
        var data = await _service.GetActivePromotionsAsync(ct);
        var message = data.Count == 0
            ? "Hiện tại không có chiến dịch Flash Sale nào đang hoạt động"
            : "Lấy danh sách khuyến mãi đang diễn ra thành công";
        return Ok(ApiResponse<List<ActivePromotionResponseDto>>.Ok(message, data));
    }
}
