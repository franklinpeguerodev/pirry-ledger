using PirryLedger.Business.Application.Exceptions;
using PirryLedger.Business.Application.Ports;
using PirryLedger.Business.Domain.Entities;
using PirryLedger.Core.Contracts.Files;

namespace PirryLedger.Business.Application.UseCases;

// La sincronizacion de las imagenes del catalogo (ADR 015).
//
// El cliente manda el cursor que el servidor le dio la ultima vez y el
// servidor responde con lo que cambio desde entonces: las altas (con su
// firma) y las bajas.
//
// El cliente no dice que imagenes tiene: dice "me diste hasta la revision N".
// El delta lo calcula el servidor con su propio historial, asi que el backend
// no depende de lo que el cliente afirme.
//
// El conjunto son las imagenes de los productos ACTIVOS. Desactivar un
// producto saca su foto del conjunto y reactivarlo la vuelve a meter.
public sealed class SyncProductImages
{
    private readonly IProductImageRepository _images;
    private readonly IPrivateImageFiles _store;

    public SyncProductImages(
        IProductImageRepository images,
        IPrivateImageFiles store)
    {
        _images = images;
        _store = store;
    }

    public async Task<ProductImageSyncResult> ExecuteAsync(
        long? since,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _images.ReadSyncAsync(since, cancellationToken);
        if (since > snapshot.Revision)
            throw new InvalidProductImageCursorException(since.Value, snapshot.Revision);

        var signed = Sign(snapshot.Upserts, cancellationToken);
        var addedKeys = signed.Select(image => image.ImageKey).ToHashSet();
        var removed = snapshot.Removed.Where(key => !addedKeys.Contains(key)).ToList();
        return new ProductImageSyncResult(since is null, snapshot.Revision, signed, removed);
    }

    // Solo se firman las imagenes que el cliente no tiene. Cada firma es un
    // calculo local: no hay llamada de red.
    private IReadOnlyList<ProductImageUpsert> Sign(
        IReadOnlyList<ProductImage> images,
        CancellationToken cancellationToken)
    {
        var firmadas = new List<ProductImageUpsert>(images.Count);

        foreach (var image in images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var link = _store.SignDownload(image.ImageKey, image.ContentType);

            firmadas.Add(new ProductImageUpsert(
                image.ProductId,
                image.ImageKey,
                image.Version,
                image.ContentType,
                image.SizeBytes,
                link.Url,
                link.ExpiresAtUtc));
        }

        return firmadas;
    }
}

// El resultado de la sincronizacion.
public sealed record ProductImageSyncResult(
    bool FullSync,
    long Revision,
    IReadOnlyList<ProductImageUpsert> Upserts,
    IReadOnlyList<string> Removed);

// Una imagen que el cliente tiene que descargar, con su firma.
public sealed record ProductImageUpsert(
    Guid ProductId,
    string ImageKey,
    string Version,
    string ContentType,
    int SizeBytes,
    string SignedUrl,
    DateTime ExpiresAtUtc);
