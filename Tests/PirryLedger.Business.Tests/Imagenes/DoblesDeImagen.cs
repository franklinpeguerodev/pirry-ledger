using System.Security.Cryptography;
using PirryLedger.Business.Domain.Entities;
using PirryLedger.Business.Tests.Operaciones;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Files.Application.Images;

namespace PirryLedger.Business.Tests.Imagenes;

internal static class ImagenDePrueba
{
    public static ProductImage Crear(Guid productId, byte[] content, ImageFormat format, DateTime createdAtUtc)
    {
        var id = Guid.NewGuid();
        return ProductImage.Create(productId, id, $"products/{productId:D}/{id:D}.{ImageFormatDetector.ExtensionOf(format)}",
            Convert.ToHexStringLower(SHA256.HashData(content)), ImageFormatDetector.ContentTypeOf(format),
            content.Length, createdAtUtc);
    }
}

internal sealed class AutorizacionDeImagenDePrueba : ICurrentOperationAuthorization
{
    public OperationCaller Actor { get; } = new(Guid.NewGuid(), "Administrador", Guid.NewGuid(), true);

    public Task<OperationCaller> RevalidateAsync(Operation operation, CancellationToken cancellationToken = default) =>
        Task.FromResult(Actor);
}

internal sealed class AuditoriaDeImagenDePrueba : IAuditWriter
{
    public List<AuditEvent> Eventos { get; } = [];
    public bool Fallar { get; set; }

    public Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default)
    {
        if (Fallar)
            throw new InvalidOperationException("No se pudo registrar la auditoría.");
        Eventos.Add(auditEvent);
        return Task.CompletedTask;
    }
}

internal sealed class TransaccionDeImagenDePrueba(FakeProductImageRepository imagenes) : IApplicationTransaction
{
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        var revertir = imagenes.PrepararReversion();
        try { return await action(); }
        catch { revertir(); throw; }
    }
}
