using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Audit.Application;
using PirryLedger.Core.Contracts.Audit;

namespace PirryLedger.Core.Audit.Infrastructure;

internal sealed class AuditRepository(AuditDbContext context) : IAuditWriter, IAuditReader
{
    public async Task AppendAsync(AuditEvent entry, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("La auditoría requiere una transacción activa.");

        context.Entries.Add(new(
            Guid.NewGuid(), entry.ActorId, entry.Action.ToString(), entry.Entity.ToString(),
            entry.EntityId, entry.OccurredAtUtc, entry.Before, entry.After));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuditPage> ReadAsync(AuditFilter filter, int offset, CancellationToken cancellationToken)
    {
        const int pageSize = 100;
        var query = context.Entries.AsNoTracking();
        if (filter.ActorId is { } actorId)
            query = query.Where(row => row.ActorId == actorId);
        if (filter.Entity is { } entity)
            query = query.Where(row => row.Entity == entity);
        if (filter.FromUtc is { } from)
            query = query.Where(row => row.OccurredAtUtc >= from);
        if (filter.UntilUtc is { } until)
            query = query.Where(row => row.OccurredAtUtc < until);

        var rows = await query.OrderByDescending(row => row.OccurredAtUtc).ThenByDescending(row => row.Id)
            .Skip(offset).Take(pageSize + 1).ToListAsync(cancellationToken);
        int? nextOffset = null;
        if (rows.Count > pageSize)
        {
            rows.RemoveAt(pageSize);
            nextOffset = offset + pageSize;
        }
        return new(rows, nextOffset);
    }
}
