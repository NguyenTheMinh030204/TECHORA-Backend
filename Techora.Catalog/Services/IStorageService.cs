using Microsoft.AspNetCore.Http;
using Techora.Catalog.DTOs;

namespace Techora.Catalog.Services;

public interface IStorageService
{
    Task<List<StoragePresignedUploadItemDto>> CreatePresignedUrlsAsync(CreatePresignedUrlsRequest request, CancellationToken ct = default);
    Task<StorageFileResponseDto> ConfirmUploadAsync(ConfirmUploadRequest request, CancellationToken ct = default);
    Task<StorageFileResponseDto> UploadDirectAsync(string storageType, IFormFile file, CancellationToken ct = default);
    Task DeleteObjectIfExistsAsync(string bucket, string objectKey, CancellationToken ct = default);
}
