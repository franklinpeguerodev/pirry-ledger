using PirryLedger.Core.Audit.Domain;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.Audit.Application;

public sealed record AuditFilter(Guid? ActorId, string? Entity, DateTime? FromUtc, DateTime? UntilUtc);
public sealed record AuditPage(IReadOnlyList<AuditEntry> Entries, int? NextOffset);

public interface IAuditReader
{
    Task<AuditPage> ReadAsync(AuditFilter filter, int offset, CancellationToken cancellationToken);
}

public sealed class AuditFilterException : Exception
{
    public AuditFilterException() : base("Los filtros de auditoría no son válidos.") { }
}

public sealed class QueryAudit(
    ICurrentOperationAuthorization authorization, IAuditReader reader, TimeZoneInfo businessZone)
{
    public async Task<AuditPage> ExecuteAsync(
        Guid? actorId, string? entity, DateOnly? from, DateOnly? to, int offset, CancellationToken cancellationToken)
    {
        await authorization.RevalidateAsync(Operation.ViewAudit, cancellationToken);

        if (actorId == Guid.Empty || offset < 0 || offset > int.MaxValue - 100
            || from > to || from == DateOnly.MinValue || to == DateOnly.MinValue
            || from == DateOnly.MaxValue || to == DateOnly.MaxValue)
            throw new AuditFilterException();

        string? entityName = null;
        if (entity is not null)
        {
            entityName = Enum.GetNames<AuditEntity>()
                .FirstOrDefault(name => string.Equals(name, entity, StringComparison.OrdinalIgnoreCase))
                ?? throw new AuditFilterException();
        }

        DateTime? fromUtc = from is { } start ? StartUtc(start) : null;
        DateTime? untilUtc = to is { } end ? StartUtc(end.AddDays(1)) : null;
        return await reader.ReadAsync(new(actorId, entityName, fromUtc, untilUtc), offset, cancellationToken);
    }

    private DateTime StartUtc(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        while (businessZone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        if (businessZone.IsAmbiguousTime(local))
            return new DateTimeOffset(local, businessZone.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime;

        return TimeZoneInfo.ConvertTimeToUtc(local, businessZone);
    }
}
