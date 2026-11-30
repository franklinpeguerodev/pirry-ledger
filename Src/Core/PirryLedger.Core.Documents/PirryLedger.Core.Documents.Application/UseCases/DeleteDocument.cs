using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Documents.Application.Exceptions;
using PirryLedger.Core.Documents.Application.Ports;

namespace PirryLedger.Core.Documents.Application.UseCases;

public sealed class DeleteDocument
{
    private readonly IDocumentRepository _repository;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IClock _clock;
    private readonly IAuditWriter _auditWriter;
    private readonly IApplicationTransaction _transaction;

    public DeleteDocument(
        IDocumentRepository repository,
        ICurrentOperationAuthorization authorization,
        IClock clock,
        IAuditWriter auditWriter,
        IApplicationTransaction transaction)
    {
        _repository = repository;
        _authorization = authorization;
        _clock = clock;
        _auditWriter = auditWriter;
        _transaction = transaction;
    }

    public async Task ExecuteAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.DeleteDocument, cancellationToken);
        await _transaction.ExecuteAsync(async () =>
        {
            var document = await _repository.FindForUpdateAsync(documentId, cancellationToken)
                ?? throw new DocumentNotFoundException();
            if (document.IsDeleted)
                throw new DocumentNotFoundException();

            DocumentOwnership.EnsureCanAccess(caller, document);
            var occurredAtUtc = _clock.UtcNow;
            var before = JsonSerializer.SerializeToElement(new
            {
                exists = true,
                deleted = false,
            });
            document.Delete(caller.Id, occurredAtUtc);
            await _repository.UpdateAsync(document, cancellationToken);
            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "DocumentDeleted",
                "Document",
                document.Id,
                occurredAtUtc,
                before,
                JsonSerializer.SerializeToElement(new
                {
                    exists = true,
                    deleted = true,
                    deletedAtUtc = occurredAtUtc,
                })), cancellationToken);
            return true;
        }, cancellationToken);
    }
}
