using PirryLedger.Business.Domain.Entities;

namespace PirryLedger.Business.Application.Ports;

public sealed record ImageSetChange(long Revision, ProductImage? RetiredImage, ProductImage? CurrentImage = null)
{
    public string? RetiredImageKey => RetiredImage?.ImageKey;
}

public sealed record ImageSyncSnapshot(long Revision, IReadOnlyList<ProductImage> Upserts, IReadOnlyList<string> Removed);
