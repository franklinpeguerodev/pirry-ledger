using System.Text.Json;

namespace PirryLedger.Core.Contracts.Audit;

public sealed record AuditEvent(
    Guid ActorId,
    string Action,
    string Entity,
    Guid EntityId,
    DateTime OccurredAtUtc,
    JsonElement BeforeValue,
    JsonElement AfterValue);
