using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Documents.Application.Exceptions;
using PirryLedger.Core.Documents.Application.Ports;

namespace PirryLedger.Core.Documents.Application.UseCases;

// RF-DOC-04: eliminar un documento de forma logica. No se borra el registro ni
// el objeto: se marca la fecha y quien lo hizo, y deja de aparecer en el
// listado.
public sealed class DeleteDocument
{
    private readonly IAuditWriter? _audit;
    private readonly IApplicationTransaction? _transaction;
    private readonly IDocumentRepository _repository;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IClock _clock;

    public DeleteDocument(
        IDocumentRepository repository,
        ICurrentOperationAuthorization authorization,
        IClock clock, IAuditWriter? audit = null, IApplicationTransaction? transaction = null)
    {
        _audit = audit;
        _transaction = transaction;
        _repository = repository;
        _authorization = authorization;
        _clock = clock;
    }

    public Task ExecuteAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        _transaction.ExecuteMutationAsync(() => ExecuteAsyncCore(documentId, cancellationToken), cancellationToken);

    private async Task ExecuteAsyncCore(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.DeleteDocument, cancellationToken);

        var document = await _repository.FindForUpdateAsync(documentId, cancellationToken)
            ?? throw new DocumentNotFoundException();

        if (document.IsDeleted)
        {
            throw new DocumentNotFoundException();
        }

        DocumentOwnership.EnsureCanAccess(caller, document);

        var now = _clock.UtcNow;
        document.Delete(caller.Id, now);

        await _repository.UpdateAsync(document, cancellationToken);
        if (_audit is not null)
            await _audit.AppendAsync(AuditEvent.Create(caller.Id, AuditAction.DocumentDeleted, AuditEntity.Document,
                document.Id, now, new { Status = "Available" }, new { Status = "Deleted" }), cancellationToken);
    }
}
