using System.Text.Json;
using PirryLedger.Business.Domain.Entities;
using PirryLedger.Core.Contracts.Audit;

namespace PirryLedger.Business.Application.UseCases;

internal static class ProductImageAudit
{
    public static AuditEvent Create(Guid actorId, Guid productId, ProductImage? previous,
        ProductImage? current, DateTime occurredAtUtc) =>
        new(actorId,
            previous is null ? "ProductImageAdded" :
            current is null ? "ProductImageRemoved" : "ProductImageReplaced",
            "Product", productId, occurredAtUtc, Snapshot(previous), Snapshot(current));

    private static JsonElement Snapshot(ProductImage? image) =>
        JsonSerializer.SerializeToElement(image is null ? null : new
        {
            imageId = image.Id,
            version = image.Version,
        });
}
