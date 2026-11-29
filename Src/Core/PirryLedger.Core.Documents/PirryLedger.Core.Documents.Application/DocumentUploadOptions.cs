namespace PirryLedger.Core.Documents.Application;

public sealed record DocumentUploadOptions
{
    public DocumentUploadOptions(long maxBytes)
    {
        if (!IsSupportedSize(maxBytes))
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes), "El tamaño del documento está fuera del intervalo admitido.");
        }

        MaxBytes = maxBytes;
    }

    public long MaxBytes { get; }

    public static bool IsSupportedSize(long maxBytes) => maxBytes > 0 && maxBytes <= Array.MaxLength;
}
