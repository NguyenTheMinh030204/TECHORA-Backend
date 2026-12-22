using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Catalog.DTOs;
using Techora.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Catalog.Controllers.Admin;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/storage")]
[Route("api/v1/storage")]
public sealed class StorageController : ControllerBase
{
    private static readonly HashSet<string> CustomerAllowedStorageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "REVIEWS", "AVATARS"
    };

    private readonly IStorageService _storage;

    public StorageController(IStorageService storage) => _storage = storage;

    [HttpPost("presigned-urls")]
    public async Task<ActionResult<ApiResponse<List<StoragePresignedUploadItemDto>>>> CreatePresignedUrls(
        [FromBody] CreatePresignedUrlsRequest request, CancellationToken ct)
    {
        EnsureBucketPermission(request.StorageType);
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
        EnsureBucketPermission(storageType);
        var result = await _storage.UploadDirectAsync(storageType, file, ct);
        return Ok(ApiResponse<StorageFileResponseDto>.Ok("Tải ảnh lên thành công.", result));
    }

    private void EnsureBucketPermission(string? storageType)
    {
        var normalized = string.IsNullOrWhiteSpace(storageType) ? "PRODUCTS" : storageType.Trim();
        var isStaffOrAdmin = User.IsInRole(SecurityConstants.RoleAdmin) || User.IsInRole(SecurityConstants.RoleStaff);
        if (!isStaffOrAdmin && !CustomerAllowedStorageTypes.Contains(normalized))
        {
            throw AppException.Forbidden("Bạn không có quyền tải tệp vào thư mục lưu trữ này.");
        }
    }
}
