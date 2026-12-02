using PirryLedger.Core.Contracts.Files;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Files.Application.Images;

namespace PirryLedger.Core.Files.Infrastructure.Storage;

internal sealed class PrivateImageFiles(R2ImageStore store, R2StorageConfiguration options, IClock clock)
    : IPrivateImageFiles
{
    public long MaxUploadBytes => options.MaxBytes;

    public PreparedImage Prepare(byte[] content) => ImagePreparation.Prepare(content, MaxUploadBytes);

    public string CreateKey(Guid groupId, Guid imageId, string extension) =>
        $"products/{groupId:D}/{imageId:D}.{extension}";

    public Task PutAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken) =>
        store.PutAsync(key, content, contentType, cancellationToken);

    public Task<bool> DeleteAsync(string key, CancellationToken cancellationToken) =>
        store.DeleteAsync(key, cancellationToken);

    public SignedImageDownload SignDownload(string key, string contentType)
    {
        var expiresAtUtc = clock.UtcNow.AddMinutes(options.SignatureMinutes);
        return new SignedImageDownload(store.CreateDownloadUrl(key, contentType, expiresAtUtc), expiresAtUtc);
    }
}
