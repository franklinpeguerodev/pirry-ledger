using System.Security.Cryptography;
using PirryLedger.Core.Contracts.Files;

namespace PirryLedger.Core.Files.Application.Images;

public static class ImagePreparation
{
    public static PreparedImage Prepare(byte[] content, long maxBytes)
    {
        if (content.Length > maxBytes)
            throw new ImageTooLargeException(maxBytes);

        var format = ImageFormatDetector.Detect(content) ?? throw new InvalidImageContentException();
        var clean = ImageMetadataStripper.Strip(content, format);
        return new PreparedImage(
            clean,
            ImageFormatDetector.ExtensionOf(format),
            ImageFormatDetector.ContentTypeOf(format),
            Convert.ToHexStringLower(SHA256.HashData(clean)));
    }
}
