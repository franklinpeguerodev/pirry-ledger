namespace PirryLedger.Core.Contracts.Files;

public interface IPrivateImageFiles
{
    long MaxUploadBytes { get; }
    PreparedImage Prepare(byte[] content);
    string CreateKey(Guid groupId, Guid imageId, string extension);
    Task PutAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default);
    SignedImageDownload SignDownload(string key, string contentType);
}

public sealed record PreparedImage(byte[] Content, string Extension, string ContentType, string Version);

public sealed record SignedImageDownload(string Url, DateTime ExpiresAtUtc);
