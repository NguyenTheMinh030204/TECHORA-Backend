namespace Techora.Shared.Contracts;

public interface IMediaUrlResolver
{
    /// <summary>Xác thực UploadId đã confirm thuộc đúng storageType và trả về URL công khai.</summary>
    Task<string> ResolveConfirmedUploadUrlAsync(string uploadId, string expectedStorageType, CancellationToken ct = default);
}
