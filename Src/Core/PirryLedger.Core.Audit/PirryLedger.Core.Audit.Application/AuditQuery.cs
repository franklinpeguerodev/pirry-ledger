using System.Text.Json;

namespace PirryLedger.Core.Audit.Application;

public sealed record AuditQueryCriteria(
    Guid? ActorId,
    string? Entity,
    DateTime? FromUtc,
    DateTime? UntilUtc);

public sealed record AuditRecord(
    Guid Id,
    Guid ActorId,
    string Action,
    string Entity,
    Guid EntityId,
    DateTime OccurredAtUtc,
    JsonElement BeforeValue,
    JsonElement AfterValue);

public sealed record AuditPage(IReadOnlyList<AuditRecord> Entries, int? NextOffset);

public interface IAuditQueryRepository
{
    Task<IReadOnlyList<AuditRecord>> QueryAsync(
        AuditQueryCriteria criteria,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);
}

public sealed class AuditQueryRejectedException(string message) : Exception(message);
