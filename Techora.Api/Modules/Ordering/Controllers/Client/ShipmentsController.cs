using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Ordering.DTOs;
using Techora.Ordering.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Ordering.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/shipments")]
[Route("api/v1/shipments")]
public sealed class ShipmentsController : ControllerBase
{
    private readonly IShipmentService _service;

    public ShipmentsController(IShipmentService service) => _service = service;

    [HttpGet("track/{trackingCode}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ShipmentTrackResponseDto>>> Track(
        string trackingCode, [FromQuery] string? phone = null, CancellationToken ct = default) =>
        Ok(ApiResponse<ShipmentTrackResponseDto>.Ok(
            "Tra cứu thông tin vận đơn thành công",
            await _service.TrackShipmentAsync(trackingCode, phone, ct)));
}
