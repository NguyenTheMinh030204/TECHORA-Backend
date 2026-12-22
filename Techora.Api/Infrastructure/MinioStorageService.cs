using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Techora.Shared.Caching;
using Techora.Catalog.DTOs;
using Techora.Catalog.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;

namespace Techora.Api.Infrastructure;

public sealed class MinioStorageService : IStorageService, IMediaUrlResolver
{
    // Không cho phép image/svg+xml để tránh Stored XSS khi phục vụ trực tiếp từ MinIO.
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/gif"
    };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };

    private static readonly HashSet<string> AllowedStorageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PRODUCTS", "BRANDS", "REVIEWS", "BANNERS", "AVATARS"
    };

    private readonly MinioOptions _options;
    private readonly ICacheStore _cache;
    private readonly IHostEnvironment _environment;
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

    private sealed record ConfirmedUploadRecord(
        string UploadId,
        string Bucket,
        string PublicUrl);

    public MinioStorageService(
        IOptions<MinioOptions> options,
        ICacheStore cache,
        IHostEnvironment environment,
        ILogger<MinioStorageService> logger)
    {
        _options = options.Value;
        _cache = cache;
        _environment = environment;
        _logger = logger;

        var uri = new Uri(_options.Endpoint);
        _minioClient = new MinioClient()
            .WithEndpoint(uri.Host, uri.Port)
            .WithCredentials(_options.AccessKey, _options.SecretKey)
            .WithSSL(uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            .Build();

        // Ký presigned URL theo PublicEndpoint để Host header từ trình duyệt khớp chữ ký.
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

        var normalizedType = NormalizeStorageType(request.StorageType);
        var bucket = ResolveBucket(normalizedType);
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

            var safeFileName = SanitizeImageFileName(file.FileName);
            if (file.FileSize <= 0 || file.FileSize > _options.MaxFileSizeBytes)
            {
                throw AppException.BadRequest($"Dung lượng tệp {file.FileName} vượt quá giới hạn cho phép.");
            }

            var uploadId = Guid.NewGuid().ToString("N");
            var objectKey = $"{normalizedType.ToLowerInvariant()}/{DateTime.UtcNow:yyyy/MM}/{uploadId}-{safeFileName}";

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

        // Môi trường Testing chạy InMemory không có MinIO server thật nên bỏ qua kiểm tra object vật lý.
        if (!_environment.IsEnvironment("Testing"))
        {
            try
            {
                var stat = await _minioClient.StatObjectAsync(new StatObjectArgs()
                    .WithBucket(session.Bucket)
                    .WithObject(session.ObjectKey), ct);

                if (stat.Size <= 0 || stat.Size > _options.MaxFileSizeBytes)
                {
                    throw AppException.BadRequest("Dung lượng tệp đã tải lên không hợp lệ.");
                }
            }
            catch (AppException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ConfirmUpload failed to verify object {ObjectKey} in bucket {Bucket}", session.ObjectKey, session.Bucket);
                throw AppException.BadRequest("Tệp ảnh chưa được tải lên MinIO hoặc không hợp lệ.");
            }
        }

        var publicUrl = $"{_options.PublicEndpoint.TrimEnd('/')}/{session.Bucket}/{session.ObjectKey}";
        await _cache.RemoveAsync(key, ct);
        await _cache.SetAsync(
            ConfirmedUploadKey(session.UploadId),
            new ConfirmedUploadRecord(session.UploadId, session.Bucket, publicUrl),
            TimeSpan.FromMinutes(30),
            ct);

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

        var safeFileName = SanitizeImageFileName(file.FileName);
        var normalizedType = NormalizeStorageType(string.IsNullOrWhiteSpace(storageType) ? "REVIEWS" : storageType);
        var bucket = ResolveBucket(normalizedType);
        var uploadId = Guid.NewGuid().ToString("N");
        var objectKey = $"{normalizedType.ToLowerInvariant()}/{DateTime.UtcNow:yyyy/MM}/{uploadId}-{safeFileName}";

        await using var rawStream = file.OpenReadStream();
        await using var buffer = new MemoryStream();
        await rawStream.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        if (!HasValidImageSignature(buffer, mime))
        {
            throw AppException.BadRequest("Nội dung tệp không khớp với định dạng ảnh hợp lệ.");
        }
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
            throw AppException.BadRequest("Không thể lưu trữ tệp ảnh lên hệ thống lưu trữ. Vui lòng thử lại sau.", "STORAGE_UPLOAD_FAILED");
        }

        var publicUrl = $"{_options.PublicEndpoint.TrimEnd('/')}/{bucket}/{objectKey}";
        await _cache.SetAsync(
            ConfirmedUploadKey(uploadId),
            new ConfirmedUploadRecord(uploadId, bucket, publicUrl),
            TimeSpan.FromMinutes(30),
            ct);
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

    public async Task<string> ResolveConfirmedUploadUrlAsync(string uploadId, string expectedStorageType, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(uploadId))
        {
            throw AppException.BadRequest("Thiếu mã UploadId của ảnh đã tải lên.");
        }

        var normalizedType = NormalizeStorageType(expectedStorageType);
        var expectedBucket = ResolveBucket(normalizedType);
        var key = ConfirmedUploadKey(uploadId.Trim());
        var confirmed = await _cache.GetAsync<ConfirmedUploadRecord>(key, ct)
            ?? throw AppException.BadRequest("Ảnh tải lên không tồn tại, chưa được xác nhận hoặc đã hết hạn.");

        if (!string.Equals(confirmed.Bucket, expectedBucket, StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.BadRequest("Ảnh tải lên không thuộc đúng phân loại lưu trữ cho phép.");
        }

        await _cache.RemoveAsync(key, ct);
        return confirmed.PublicUrl;
    }

    private static string ConfirmedUploadKey(string uploadId) => $"storage:confirmed:{uploadId}";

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

    private static string NormalizeStorageType(string storageType)
    {
        var normalized = storageType.Trim().ToUpperInvariant();
        if (!AllowedStorageTypes.Contains(normalized))
        {
            throw AppException.BadRequest($"Loại lưu trữ không hợp lệ: {storageType}");
        }
        return normalized;
    }

    private static string SanitizeImageFileName(string fileName)
    {
        var baseName = Path.GetFileName(fileName ?? string.Empty).Replace(' ', '-');
        var ext = Path.GetExtension(baseName);
        if (string.IsNullOrWhiteSpace(baseName) || !AllowedExtensions.Contains(ext))
        {
            throw AppException.BadRequest("Phần mở rộng tệp ảnh không được hỗ trợ (chỉ nhận jpg, png, webp, gif).");
        }
        return baseName;
    }

    private static bool HasValidImageSignature(Stream stream, string mime)
    {
        Span<byte> header = stackalloc byte[12];
        var read = stream.Read(header);
        if (read < 4) return false;

        return mime switch
        {
            "image/jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            "image/png" => read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            "image/gif" => read >= 6 && header[0] == (byte)'G' && header[1] == (byte)'I' && header[2] == (byte)'F'
                && header[3] == (byte)'8' && (header[4] == (byte)'7' || header[4] == (byte)'9') && header[5] == (byte)'a',
            "image/webp" => read >= 12 && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
                && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P',
            _ => false
        };
    }

    private static string UploadSessionKey(string uploadId) => $"techora:storage:upload:{uploadId}";
}
