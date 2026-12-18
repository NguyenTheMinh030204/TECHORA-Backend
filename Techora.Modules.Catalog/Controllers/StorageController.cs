using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Catalog.Dtos;
using Techora.Modules.Catalog.Services;
using Techora.Shared.Contracts;

namespace Techora.Modules.Catalog.Controllers;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/storage")]
[Route("api/v1/storage")]
public sealed class StorageController : ControllerBase
{
    private readonly IStorageService _storage;

    public StorageController(IStorageService storage) => _storage = storage;

    [HttpPost("presigned-urls")]
    public async Task<ActionResult<ApiResponse<List<StoragePresignedUploadItemDto>>>> CreatePresignedUrls(
        [FromBody] CreatePresignedUrlsRequest request, CancellationToken ct)
    {
        var result = await _storage.CreatePresignedUrlsAsync(request, ct);
        return Ok(ApiResponse<List<StoragePresignedUploadItemDto>>.Ok("Tạo liên kết tải ảnh thành công.", result));
    }

    [HttpPost("confirm")]
    public async Task<ActionResult<ApiResponse<StorageFileResponseDto>>> ConfirmUpload(
        [FromBody] ConfirmUploadRequest request, CancellationToken ct)
    {
        var result = await _storage.ConfirmUploadAsync(request, ct);
        return Ok(ApiResponse<StorageFileResponseDto>.Ok("Xác nhận tải ảnh thành công.", result));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<StorageFileResponseDto>>> UploadDirect(
        [FromForm] string storageType,
        IFormFile file,
        CancellationToken ct)
    {
        var result = await _storage.UploadDirectAsync(storageType, file, ct);
        return Ok(ApiResponse<StorageFileResponseDto>.Ok("Tải ảnh lên thành công.", result));
    }
}
