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
                uploadUrl = await _minioClient.PresignedPutObjectAsync(new PresignedPutObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(objectKey)
                    .WithExpiry(expirySeconds));

                // Đổi endpoint nội bộ sang public endpoint để trình duyệt truy cập được ảnh
                if (!string.IsNullOrWhiteSpace(_options.PublicEndpoint) &&
                    !_options.Endpoint.Equals(_options.PublicEndpoint, StringComparison.OrdinalIgnoreCase))
                {
                    uploadUrl = uploadUrl.Replace(_options.Endpoint.TrimEnd('/'), _options.PublicEndpoint.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
                }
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
