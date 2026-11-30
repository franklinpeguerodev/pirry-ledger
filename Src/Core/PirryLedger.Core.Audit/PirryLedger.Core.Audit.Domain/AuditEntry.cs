using System.Text.Json;

namespace PirryLedger.Core.Audit.Domain;

public sealed record AuditEntry(
    Guid Id, Guid ActorId, string Action, string Entity, Guid EntityId,
    DateTime OccurredAtUtc, JsonElement Before, JsonElement After);
