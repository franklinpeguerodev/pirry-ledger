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
    private readonly IDocumentRepository _repository;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IClock _clock;

    public DeleteDocument(
        IDocumentRepository repository,
        ICurrentOperationAuthorization authorization,
        IClock clock)
    {
        _repository = repository;
        _authorization = authorization;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.DeleteDocument, cancellationToken);

        var document = await _repository.FindAsync(documentId, cancellationToken)
            ?? throw new DocumentNotFoundException();

        if (document.IsDeleted)
        {
            throw new DocumentNotFoundException();
        }

        DocumentOwnership.EnsureCanAccess(caller, document);

        document.Delete(caller.Id, _clock.UtcNow);

        await _repository.UpdateAsync(document, cancellationToken);
    }
}
