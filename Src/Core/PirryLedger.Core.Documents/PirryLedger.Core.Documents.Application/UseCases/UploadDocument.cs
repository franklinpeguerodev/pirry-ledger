using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Documents.Application.Ports;
using PirryLedger.Core.Documents.Domain.Entities;
using PirryLedger.Core.Documents.Domain.Rules;

namespace PirryLedger.Core.Documents.Application.UseCases;

// RF-DOC-01: subir un documento. Registra nombre, tipo, tamano, fecha y quien
// lo subio, y guarda los bytes en el almacenamiento (ADR 017).
//
// El orden importa: las reglas del documento corren ANTES de tocar el
// almacenamiento, asi que un nombre invalido o un archivo vacio no llegan a la
// red; y el objeto se guarda ANTES de la fila, para que una fila vigente nunca
// apunte a un objeto que no existe.
public sealed class UploadDocument
{
    private readonly IAuditWriter? _audit;
    private readonly IApplicationTransaction? _transaction;
    private readonly IDocumentRepository _repository;
    private readonly IDocumentStore _store;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IClock _clock;
    private readonly DocumentUploadOptions _options;

    public UploadDocument(
        IDocumentRepository repository,
        IDocumentStore store,
        ICurrentOperationAuthorization authorization,
        IClock clock,
        DocumentUploadOptions options, IAuditWriter? audit = null, IApplicationTransaction? transaction = null)
    {
        _audit = audit;
        _transaction = transaction;
        _repository = repository;
        _store = store;
        _authorization = authorization;
        _clock = clock;
        _options = options;
    }

    public async Task<DocumentView> ExecuteAsync(
        string fileName,
        string? contentType,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.UploadDocument, cancellationToken);

        // La clave la genera el servidor: un Guid nuevo por subida. El nombre
        // del usuario nunca se usa como clave (ADR 017, decision 4).
        var storageKey = $"documents/{Guid.NewGuid()}";

        var document = Document.Create(
            fileName,
            contentType,
            content.LongLength,
            caller.Id,
            // La sucursal sale de la sesion, nunca del cuerpo de la peticion.
            caller.BranchId,
            storageKey,
            _clock.UtcNow,
            _options.MaxBytes);

        await _store.PutAsync(storageKey, content, document.ContentType, cancellationToken);
        await _transaction.ExecuteMutationAsync(async () =>
        {
            await _repository.AddAsync(document, cancellationToken);
            if (_audit is not null)
                await _audit.AppendAsync(AuditEvent.Create(caller.Id, AuditAction.DocumentUploaded, AuditEntity.Document,
                    document.Id, document.UploadedAtUtc, new { Status = "Absent" },
                    new { Status = "Available", document.Name, document.ContentType }), cancellationToken);
        }, cancellationToken);

        return DocumentViewMapper.From(document);
    }
}
