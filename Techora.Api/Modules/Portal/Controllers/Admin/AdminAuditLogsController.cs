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

namespace Techora.Api.Modules.Portal.Controllers.Admin;

[ApiController]
[Authorize(Roles = SecurityConstants.RoleAdmin)]
[Route("nextgen/api/v1/admin/audit-logs")]
[Route("api/v1/admin/audit-logs")]
public sealed class AdminAuditLogsController : ControllerBase
{
    private readonly IAdminAuditLogService _service;

    public AdminAuditLogsController(IAdminAuditLogService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AuditLogListResponseDto>>> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int size = 20,
        [FromQuery] long? userId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityName = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AuditLogListResponseDto>.Ok(
            await _service.GetLogsAsync(page, size, userId, action, entityName, fromDate, toDate, search, ct)));
}
