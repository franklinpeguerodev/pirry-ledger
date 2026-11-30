using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Audit.Domain;
using PirryLedger.Core.Contracts.Audit;

namespace PirryLedger.Core.Audit.Infrastructure;

internal sealed class AuditRepository : IAuditWriter, IAuditQueryRepository
{
    private readonly AuditDbContext _context;

    public AuditRepository(AuditDbContext context) => _context = context;

    public async Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        _context.Entries.Add(AuditEntry.Create(
            auditEvent.ActorId,
            auditEvent.Action,
            auditEvent.Entity,
            auditEvent.EntityId,
            auditEvent.OccurredAtUtc,
            auditEvent.BeforeValue,
            auditEvent.AfterValue));
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditRecord>> QueryAsync(
        AuditQueryCriteria criteria,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<AuditEntry> query = _context.Entries.AsNoTracking();
        if (criteria.ActorId is not null)
            query = query.Where(entry => entry.ActorId == criteria.ActorId);
        if (criteria.Entity is not null)
            query = query.Where(entry => entry.Entity == criteria.Entity);
        if (criteria.FromUtc is not null)
            query = query.Where(entry => entry.OccurredAtUtc >= criteria.FromUtc);
        if (criteria.UntilUtc is not null)
            query = query.Where(entry => entry.OccurredAtUtc < criteria.UntilUtc);

        var entries = await query
            .OrderBy(entry => entry.OccurredAtUtc)
            .ThenBy(entry => entry.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return entries.Select(entry => new AuditRecord(
            entry.Id,
            entry.ActorId,
            entry.Action,
            entry.Entity,
            entry.EntityId,
            entry.OccurredAtUtc,
            JsonDocument.Parse(entry.BeforeValueJson).RootElement.Clone(),
            JsonDocument.Parse(entry.AfterValueJson).RootElement.Clone())).ToArray();
    }
}
