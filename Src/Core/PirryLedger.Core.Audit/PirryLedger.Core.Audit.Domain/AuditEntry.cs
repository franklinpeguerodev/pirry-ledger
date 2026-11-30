using System.Text.Json;

namespace PirryLedger.Core.Audit.Domain;

public sealed class AuditEntry
{
    private AuditEntry()
    {
    }

    private AuditEntry(
        Guid id,
        Guid actorId,
        string action,
        string entity,
        Guid entityId,
        DateTime occurredAtUtc,
        string beforeValueJson,
        string afterValueJson)
    {
        Id = id;
        ActorId = actorId;
        Action = action;
        Entity = entity;
        EntityId = entityId;
        OccurredAtUtc = occurredAtUtc;
        BeforeValueJson = beforeValueJson;
        AfterValueJson = afterValueJson;
    }

    public Guid Id { get; private set; }

    public Guid ActorId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string Entity { get; private set; } = string.Empty;

    public Guid EntityId { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    public string BeforeValueJson { get; private set; } = "{}";

    public string AfterValueJson { get; private set; } = "{}";

    public static AuditEntry Create(
        Guid actorId,
        string action,
        string entity,
        Guid entityId,
        DateTime occurredAtUtc,
        JsonElement beforeValue,
        JsonElement afterValue)
    {
        if (actorId == Guid.Empty || entityId == Guid.Empty)
            throw new ArgumentException("La auditoría requiere las identidades del actor y de la entidad.");
        if (string.IsNullOrWhiteSpace(action) || action.Length > 100)
            throw new ArgumentException("La acción de auditoría no es válida.", nameof(action));
        if (string.IsNullOrWhiteSpace(entity) || entity.Length > 100)
            throw new ArgumentException("La entidad de auditoría no es válida.", nameof(entity));
        if (occurredAtUtc == default || occurredAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("La fecha de auditoría debe ser UTC.", nameof(occurredAtUtc));
        if (beforeValue.ValueKind != JsonValueKind.Object || afterValue.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Los valores de auditoría deben ser objetos JSON.");

        return new AuditEntry(
            Guid.NewGuid(),
            actorId,
            action.Trim(),
            entity.Trim(),
            entityId,
            occurredAtUtc,
            beforeValue.GetRawText(),
            afterValue.GetRawText());
    }
}
