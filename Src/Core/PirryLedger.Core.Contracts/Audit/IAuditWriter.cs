using System.Text.Json;

namespace PirryLedger.Core.Contracts.Audit;

public enum AuditEntity { PermissionRequest, Document, User }

public enum AuditAction
{
    PermissionApproved, PermissionRejected, DocumentUploaded, DocumentDeleted,
    UserRoleChanged, UserDeactivated, UserReactivated, PasswordResetForced, PasswordResetCompleted
}

public sealed record AuditEvent(
    Guid ActorId, AuditAction Action, AuditEntity Entity, Guid EntityId,
    DateTime OccurredAtUtc, JsonElement Before, JsonElement After)
{
    public static AuditEvent Create(
        Guid actorId, AuditAction action, AuditEntity entity, Guid entityId,
        DateTime occurredAtUtc, object before, object after) =>
        new(actorId, action, entity, entityId, occurredAtUtc,
            JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
}

public interface IAuditWriter
{
    Task AppendAsync(AuditEvent entry, CancellationToken cancellationToken);
}
