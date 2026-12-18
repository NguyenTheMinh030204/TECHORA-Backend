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
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/faqs")]
[Route("api/v1/admin/faqs")]
public sealed class AdminFaqsController : ControllerBase
{
    private readonly IFaqService _service;

    public AdminFaqsController(IFaqService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<FaqResponseDto>>>> GetAdminFaqs(CancellationToken ct) =>
        Ok(ApiResponse<List<FaqResponseDto>>.Ok("Lấy danh sách FAQ thành công", await _service.GetAdminFaqsAsync(ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<FaqResponseDto>>> CreateFaq(
        [FromBody] FaqRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<FaqResponseDto>.Created("Thêm FAQ thành công", await _service.CreateFaqAsync(request, ct)));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ApiResponse<FaqResponseDto>>> UpdateFaq(
        long id, [FromBody] FaqRequest request, CancellationToken ct) =>
        Ok(ApiResponse<FaqResponseDto>.Ok("Cập nhật FAQ thành công", await _service.UpdateFaqAsync(id, request, ct)));

    [HttpDelete("{id:long}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteFaq(long id, CancellationToken ct)
    {
        await _service.DeleteFaqAsync(id, ct);
        return Ok(ApiResponse<object>.Ok("Xóa FAQ thành công", null));
    }
}
