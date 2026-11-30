using System.Globalization;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.Audit.Application;

public sealed class QueryAudit
{
    public const int DefaultPageSize = 50;
    public const int MaximumPageSize = 100;
    private static readonly HashSet<string> SupportedEntities = new(StringComparer.Ordinal)
    {
        "Document",
        "PermissionRequest",
        "User",
    };

    private readonly IAuditQueryRepository _repository;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly TimeZoneInfo _businessTimeZone;

    public QueryAudit(
        IAuditQueryRepository repository,
        ICurrentOperationAuthorization authorization,
        TimeZoneInfo businessTimeZone)
    {
        _repository = repository;
        _authorization = authorization;
        _businessTimeZone = businessTimeZone;
    }

    public async Task<AuditPage> ExecuteAsync(
        string? actorId,
        string? entity,
        string? from,
        string? to,
        string? offset,
        string? pageSize,
        CancellationToken cancellationToken = default)
    {
        await _authorization.RevalidateAsync(Operation.QueryAudit, cancellationToken);

        var parsedActorId = ParseActorId(actorId);
        var parsedEntity = ParseEntity(entity);
        var fromDate = ParseDate(from, "desde");
        var toDate = ParseDate(to, "hasta");
        if (fromDate is not null && toDate is not null && fromDate > toDate)
            throw new AuditQueryRejectedException("La fecha inicial no puede ser posterior a la fecha final.");
        if (toDate == DateOnly.MaxValue)
            throw new AuditQueryRejectedException("La fecha final está fuera del rango admitido.");

        var parsedOffset = ParseInteger(offset, 0, int.MaxValue - MaximumPageSize, "offset");
        var parsedPageSize = ParseInteger(pageSize, DefaultPageSize, MaximumPageSize, "pageSize");
        if (parsedPageSize == 0)
            throw new AuditQueryRejectedException("El tamaño de página debe ser mayor que cero.");

        var criteria = new AuditQueryCriteria(
            parsedActorId,
            parsedEntity,
            fromDate is null ? null : ToUtc(fromDate.Value),
            toDate is null ? null : ToUtc(toDate.Value.AddDays(1)));
        var fetched = await _repository.QueryAsync(
            criteria,
            parsedOffset,
            parsedPageSize + 1,
            cancellationToken);

        var hasMore = fetched.Count > parsedPageSize;
        var entries = hasMore ? fetched.Take(parsedPageSize).ToArray() : fetched;
        return new AuditPage(entries, hasMore ? parsedOffset + parsedPageSize : null);
    }

    private static Guid? ParseActorId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (!Guid.TryParse(value, out var actorId) || actorId == Guid.Empty)
            throw new AuditQueryRejectedException("El identificador del usuario no es válido.");
        return actorId;
    }

    private static string? ParseEntity(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (!SupportedEntities.Contains(value))
            throw new AuditQueryRejectedException("La entidad indicada no es válida.");
        return value;
    }

    private static DateOnly? ParseDate(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new AuditQueryRejectedException($"La fecha {name} debe usar el formato AAAA-MM-DD.");
        return date;
    }

    private static int ParseInteger(string? value, int defaultValue, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            return defaultValue;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed < 0
            || parsed > maximum)
            throw new AuditQueryRejectedException($"El parámetro {name} no es válido.");
        return parsed;
    }

    private DateTime ToUtc(DateOnly date)
    {
        try
        {
            var localMidnight = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
            return TimeZoneInfo.ConvertTimeToUtc(localMidnight, _businessTimeZone);
        }
        catch (ArgumentException)
        {
            throw new AuditQueryRejectedException("No se pudo interpretar el límite de fecha en la zona horaria del negocio.");
        }
    }
}
