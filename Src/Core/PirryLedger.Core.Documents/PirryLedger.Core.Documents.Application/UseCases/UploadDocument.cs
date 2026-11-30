using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Documents.Application.Ports;
using PirryLedger.Core.Documents.Domain.Entities;
using PirryLedger.Core.Documents.Domain.Rules;

namespace PirryLedger.Core.Documents.Application.UseCases;

public sealed class UploadDocument
{
    private readonly IDocumentRepository _repository;
    private readonly IDocumentStore _store;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IClock _clock;
    private readonly DocumentUploadOptions _options;
    private readonly IAuditWriter _auditWriter;
    private readonly IApplicationTransaction _transaction;

    public UploadDocument(
        IDocumentRepository repository,
        IDocumentStore store,
        ICurrentOperationAuthorization authorization,
        IClock clock,
        DocumentUploadOptions options,
        IAuditWriter auditWriter,
        IApplicationTransaction transaction)
    {
        _repository = repository;
        _store = store;
        _authorization = authorization;
        _clock = clock;
        _options = options;
        _auditWriter = auditWriter;
        _transaction = transaction;
    }

    public async Task<DocumentView> ExecuteAsync(
        string fileName,
        string? contentType,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.UploadDocument, cancellationToken);
        var storageKey = $"documents/{Guid.NewGuid()}";
        var occurredAtUtc = _clock.UtcNow;
        var document = Document.Create(
            fileName,
            contentType,
            content.LongLength,
            caller.Id,
            caller.BranchId,
            storageKey,
            occurredAtUtc,
            _options.MaxBytes);

        await _store.PutAsync(storageKey, content, document.ContentType, cancellationToken);
        await _transaction.ExecuteAsync(async () =>
        {
            await _repository.AddAsync(document, cancellationToken);
            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "DocumentUploaded",
                "Document",
                document.Id,
                occurredAtUtc,
                JsonSerializer.SerializeToElement(new { exists = false }),
                JsonSerializer.SerializeToElement(new
                {
                    exists = true,
                    name = document.Name,
                    contentType = document.ContentType,
                    sizeBytes = document.SizeBytes,
                })), cancellationToken);
            return true;
        }, cancellationToken);

        return DocumentViewMapper.From(document);
    }
}
