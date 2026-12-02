using PirryLedger.Business.Application.Exceptions;
using PirryLedger.Business.Application.Ports;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Files;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Business.Application.UseCases;

public sealed class RemoveProductImage(
    IProductRepository products, IProductImageRepository images, IPrivateImageFiles files,
    IClock clock, ICurrentOperationAuthorization authorization, IAuditWriter audit,
    IApplicationTransaction transaction)
{
    public async Task ExecuteAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        _ = await products.GetByIdAsync(productId, cancellationToken)
            ?? throw new ProductNotFoundException();
        var caller = await authorization.RevalidateAsync(Operation.RemoveProductImage, cancellationToken);

        var retired = await transaction.ExecuteAsync(async () =>
        {
            var occurredAtUtc = clock.UtcNow;
            var change = await images.RetireLiveImageAsync(productId, occurredAtUtc, cancellationToken);
            var previous = change.RetiredImage ?? throw new ProductImageNotFoundException();
            await audit.WriteAsync(ProductImageAudit.Create(caller.Id, productId, previous, null,
                occurredAtUtc), cancellationToken);
            return previous;
        }, cancellationToken);

        using var retirement = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await files.DeleteAsync(retired.ImageKey, retirement.Token);
    }
}
