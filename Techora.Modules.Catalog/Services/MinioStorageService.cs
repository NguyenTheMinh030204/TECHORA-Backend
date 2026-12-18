using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Techora.Infrastructure.Caching;
using Techora.Modules.Catalog.Dtos;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;

namespace Techora.Modules.Catalog.Services;

public interface IStorageService
{
    Task<List<StoragePresignedUploadItemDto>> CreatePresignedUrlsAsync(CreatePresignedUrlsRequest request, CancellationToken ct = default);
    Task<StorageFileResponseDto> ConfirmUploadAsync(ConfirmUploadRequest request, CancellationToken ct = default);
    Task<StorageFileResponseDto> UploadDirectAsync(string storageType, IFormFile file, CancellationToken ct = default);
    Task DeleteObjectIfExistsAsync(string bucket, string objectKey, CancellationToken ct = default);
}

public sealed class MinioStorageService : IStorageService
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/gif", "image/svg+xml"
    };

    private readonly MinioOptions _options;
    private readonly ICacheStore _cache;
    private readonly ILogger<MinioStorageService> _logger;
    private readonly IMinioClient _minioClient;
    private readonly IMinioClient _presignClient;

    private sealed record UploadSessionRecord(
        string UploadId,
        string Bucket,
        string ObjectKey,
        string OriginalFileName,
        string ContentType,
        long FileSize);

    public MinioStorageService(IOptions<MinioOptions> options, ICacheStore cache, ILogger<MinioStorageService> logger)
    {
        _options = options.Value;
        _cache = cache;
        _logger = logger;

        var uri = new Uri(_options.Endpoint);
        _minioClient = new MinioClient()
            .WithEndpoint(uri.Host, uri.Port)
            .WithCredentials(_options.AccessKey, _options.SecretKey)
            .WithSSL(uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            .Build();

        // Sign presigned URLs against PublicEndpoint so the browser's Host header matches X-Amz-SignedHeaders=host.
        var publicRaw = string.IsNullOrWhiteSpace(_options.PublicEndpoint) ? _options.Endpoint : _options.PublicEndpoint;
        var publicUri = new Uri(publicRaw);
        _presignClient = new MinioClient()
            .WithEndpoint(publicUri.Host, publicUri.Port)
            .WithCredentials(_options.AccessKey, _options.SecretKey)
            .WithSSL(publicUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            .Build();
    }

    public async Task<List<StoragePresignedUploadItemDto>> CreatePresignedUrlsAsync(CreatePresignedUrlsRequest request, CancellationToken ct = default)
    {
        if (request.Files.Count == 0 || request.Files.Count > 10)
        {
            throw AppException.BadRequest("Số lượng tệp tải lên phải từ 1 đến 10.");
        }

        var bucket = ResolveBucket(request.StorageType);
        var expirySeconds = Math.Max(60, _options.PresignedUploadExpiryMinutes * 60);
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(expirySeconds);
        var results = new List<StoragePresignedUploadItemDto>(request.Files.Count);

        foreach (var file in request.Files)
        {
            var mime = NormalizeMimeType(file.ContentType);
            if (!AllowedMimeTypes.Contains(mime))
            {
                throw AppException.BadRequest($"Định dạng ảnh không được hỗ trợ: {file.ContentType}");
            }

            if (file.FileSize <= 0 || file.FileSize > _options.MaxFileSizeBytes)
            {
                throw AppException.BadRequest($"Dung lượng tệp {file.FileName} vượt quá giới hạn cho phép.");
            }

            var uploadId = Guid.NewGuid().ToString("N");
            var safeFileName = Path.GetFileName(file.FileName).Replace(' ', '-');
            var objectKey = $"{request.StorageType.ToLowerInvariant()}/{DateTime.UtcNow:yyyy/MM}/{uploadId}-{safeFileName}";

            string uploadUrl;
            try
            {
                uploadUrl = await _presignClient.PresignedPutObjectAsync(new PresignedPutObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(objectKey)
                    .WithExpiry(expirySeconds));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "MinIO presigned URL generation fallback triggered.");
                uploadUrl = $"{_options.PublicEndpoint.TrimEnd('/')}/{bucket}/{objectKey}";
            }

            var session = new UploadSessionRecord(uploadId, bucket, objectKey, file.FileName, mime, file.FileSize);
            await _cache.SetAsync(UploadSessionKey(uploadId), session, TimeSpan.FromMinutes(Math.Max(15, _options.PresignedUploadExpiryMinutes)), ct);

            results.Add(new StoragePresignedUploadItemDto(
                uploadId,
                uploadUrl,
                bucket,
                objectKey,
                file.FileName,
                mime,
                file.FileSize,
                expiresAt.ToString("O"),
                expiresAt.ToUnixTimeMilliseconds(),
                expirySeconds,
                new Dictionary<string, string> { ["Content-Type"] = mime }));
        }

        return results;
    }

    public async Task<StorageFileResponseDto> ConfirmUploadAsync(ConfirmUploadRequest request, CancellationToken ct = default)
    {
        var key = UploadSessionKey(request.UploadId);
        var session = await _cache.GetAsync<UploadSessionRecord>(key, ct)
            ?? throw AppException.BadRequest("Phiên tải ảnh không tồn tại hoặc đã hết hạn.");

        if (!string.Equals(session.ObjectKey, request.ObjectKey, StringComparison.Ordinal))
        {
            throw AppException.BadRequest("ObjectKey không khớp với phiên tải lên.");
        }

        var publicUrl = $"{_options.PublicEndpoint.TrimEnd('/')}/{session.Bucket}/{session.ObjectKey}";
        await _cache.RemoveAsync(key, ct);

        return new StorageFileResponseDto(
            session.UploadId,
            publicUrl,
            publicUrl,
            publicUrl,
            session.Bucket,
            session.ObjectKey,
            session.OriginalFileName,
            session.ContentType,
            session.FileSize,
            request.IsPrimary,
            request.SortOrder,
            "CONFIRMED");
    }

    public async Task<StorageFileResponseDto> UploadDirectAsync(string storageType, IFormFile file, CancellationToken ct = default)
    {
        if (file is null || file.Length <= 0)
        {
            throw AppException.BadRequest("Tệp hình ảnh không hợp lệ.");
        }
        if (file.Length > _options.MaxFileSizeBytes)
        {
            throw AppException.BadRequest($"Dung lượng tệp {file.FileName} vượt quá giới hạn cho phép.");
        }

        var mime = NormalizeMimeType(string.IsNullOrWhiteSpace(file.ContentType) ? "image/png" : file.ContentType);
        if (!AllowedMimeTypes.Contains(mime))
        {
            throw AppException.BadRequest($"Định dạng ảnh không được hỗ trợ: {file.ContentType}");
        }

        var bucket = ResolveBucket(string.IsNullOrWhiteSpace(storageType) ? "REVIEWS" : storageType);
        var uploadId = Guid.NewGuid().ToString("N");
        var safeFileName = Path.GetFileName(file.FileName).Replace(' ', '-');
        var prefix = string.IsNullOrWhiteSpace(storageType) ? "reviews" : storageType.Trim().ToLowerInvariant();
        var objectKey = $"{prefix}/{DateTime.UtcNow:yyyy/MM}/{uploadId}-{safeFileName}";

        await using var rawStream = file.OpenReadStream();
        await using var buffer = new MemoryStream();
        await rawStream.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        try
        {
            var exists = await _minioClient.BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket), ct);
            if (!exists)
            {
                await _minioClient.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), ct);
            }

            await _minioClient.PutObjectAsync(new PutObjectArgs()
                .WithBucket(bucket)
                .WithObject(objectKey)
                .WithStreamData(buffer)
                .WithObjectSize(buffer.Length)
                .WithContentType(mime), ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MinIO UploadDirect failed for bucket {Bucket}, object {ObjectKey}", bucket, objectKey);
            throw AppException.BadRequest($"Lỗi lưu trữ ảnh MinIO: {ex.Message}", "STORAGE_UPLOAD_FAILED");
        }

        var publicUrl = $"{_options.PublicEndpoint.TrimEnd('/')}/{bucket}/{objectKey}";
        return new StorageFileResponseDto(
            uploadId,
            publicUrl,
            publicUrl,
            publicUrl,
            bucket,
            objectKey,
            file.FileName,
            mime,
            file.Length,
            false,
            0,
            "CONFIRMED");
    }

    public async Task DeleteObjectIfExistsAsync(string bucket, string objectKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(objectKey)) return;
        try
        {
            await _minioClient.RemoveObjectAsync(new RemoveObjectArgs().WithBucket(bucket).WithObject(objectKey), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete object {ObjectKey} from bucket {Bucket}", objectKey, bucket);
        }
    }

    private string ResolveBucket(string storageType) => storageType.Trim().ToUpperInvariant() switch
    {
        "BRANDS" => _options.BrandsBucket,
        "REVIEWS" => _options.ReviewsBucket,
        "BANNERS" => _options.BannersBucket,
        "AVATARS" => _options.AvatarsBucket,
        _ => _options.ProductsBucket
    };

    private static string NormalizeMimeType(string mime)
    {
        var clean = mime.Trim().ToLowerInvariant().Split(';')[0].Trim();
        return clean == "image/jpg" ? "image/jpeg" : clean;
    }

    private static string UploadSessionKey(string uploadId) => $"techora:storage:upload:{uploadId}";
}
