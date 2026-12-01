using PirryLedger.Business.Application.Exceptions;
using PirryLedger.Business.Application.Ports;
using PirryLedger.Business.Domain.Entities;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Files;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Business.Application.UseCases;

public sealed class SetProductImage(
    IProductRepository products, IProductImageRepository images, IPrivateImageFiles files,
    IClock clock, ICurrentOperationAuthorization authorization, IAuditWriter audit,
    IApplicationTransaction transaction)
{
    public async Task<ProductImage> ExecuteAsync(
        Guid productId, byte[] content, CancellationToken cancellationToken = default)
    {
        await EnsureProductAcceptsImageAsync(productId, cancellationToken);
        var caller = await authorization.RevalidateAsync(Operation.SetProductImage, cancellationToken);

        var prepared = files.Prepare(content);
        var current = await images.FindLiveAsync(productId, cancellationToken);
        if (current?.Version == prepared.Version)
            return current;

        var id = Guid.NewGuid();
        var key = files.CreateKey(productId, id, prepared.Extension);
        var image = ProductImage.Create(productId, id, key, prepared.Version, prepared.ContentType,
            prepared.Content.Length, clock.UtcNow);
        await files.PutAsync(key, prepared.Content, prepared.ContentType, cancellationToken);

        ImageSetChange change;
        var wroteImage = false;
        try
        {
            change = await transaction.ExecuteAsync(async () =>
            {
                var occurredAtUtc = clock.UtcNow;
                var result = await images.SetLiveImageAsync(image, occurredAtUtc, cancellationToken);
                if (result.CurrentImage?.Id == image.Id)
                {
                    await audit.WriteAsync(ProductImageAudit.Create(caller.Id, productId,
                        result.RetiredImage, image, occurredAtUtc), cancellationToken);
                    wroteImage = true;
                }
                return result;
            }, cancellationToken);
        }
        catch
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            bool canDelete = !wroteImage;
            if (wroteImage)
            {
                try
                {
                    canDelete = !await images.ContainsKeyAsync(key, cleanup.Token);
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine(
                        $"No se pudo comprobar la referencia del objeto {key} tras el fallo de confirmacion ({error.GetType().Name}).");
                }
            }
            if (canDelete)
                await files.DeleteAsync(key, cleanup.Token);
            throw;
        }

        using var retirement = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        if (change.CurrentImage?.Id != image.Id)
        {
            await files.DeleteAsync(key, retirement.Token);
            return change.CurrentImage!;
        }
        if (change.RetiredImageKey is not null)
            await files.DeleteAsync(change.RetiredImageKey, retirement.Token);

        return image;
    }

    // Comprueba que el producto existe y que puede recibir una imagen.
    //
    // El endpoint la llama ANTES de leer el archivo: una subida a un producto
    // que no existe se rechaza sin leer el cuerpo entero, que puede pesar
    // cinco megas. ExecuteAsync vuelve a comprobarlo, porque el caso de uso no
    // confÃ­a en que el endpoint lo haya hecho.
    public async Task<Product> EnsureProductAcceptsImageAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await products.GetByIdAsync(productId, cancellationToken)
            ?? throw new ProductNotFoundException();

        if (!product.IsActive)
        {
            throw new ProductInactiveException();
        }

        return product;
    }
}
