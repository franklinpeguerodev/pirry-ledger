using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Permissions.Application.Exceptions;
using PirryLedger.Core.Permissions.Application.Ports;

namespace PirryLedger.Core.Permissions.Application.UseCases;

public sealed class RejectPermissionRequest
{
    private readonly INotificationPublisher? _notifications;
    private readonly IApplicationTransaction _transaction;
    private readonly IAuditWriter _auditWriter;
    private readonly IPermissionRequestRepository _requests;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IClock _clock;

    public RejectPermissionRequest(
        IPermissionRequestRepository requests,
        ICurrentOperationAuthorization authorization,
        IClock clock,
        IAuditWriter auditWriter,
        IApplicationTransaction transaction,
        INotificationPublisher? notifications = null)
    {
        _requests = requests;
        _authorization = authorization;
        _clock = clock;
        _auditWriter = auditWriter;
        _transaction = transaction;
        _notifications = notifications;
    }

    public async Task ExecuteAsync(
        Guid requestId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new PermissionRequestRejectedException("El motivo del rechazo es obligatorio.");

        var caller = await _authorization.RevalidateAsync(Operation.RejectPermissionRequest, cancellationToken);
        await _transaction.ExecuteAsync(async () =>
        {
            var request = await _requests.FindByIdForUpdateAsync(requestId, cancellationToken)
                ?? throw new PermissionRequestRejectedException("La solicitud indicada no existe.");
            if (request.State != Domain.Enums.PermissionRequestState.Pending)
                throw new InvalidPermissionRequestTransitionApplicationException(
                    "Solo se pueden rechazar solicitudes en estado Pendiente.");
            if (request.RequesterId == caller.Id)
                throw new SelfResolutionRejectedException();

            var before = JsonSerializer.SerializeToElement(new
            {
                state = request.State.ToString(),
                permission = request.RequestedPermission,
            });
            var now = _clock.UtcNow;
            request.Reject(caller.Id, now, reason);
            await _requests.SaveAsync(request, cancellationToken);
            if (_notifications is not null)
                await _notifications.PublishAsync(new NotificationEvent(
                    NotificationEventKind.PermissionRejected,
                    request.Id,
                    $"Su solicitud de {request.RequestedPermission} fue rechazada. Motivo: {request.RejectionReason}.",
                    request.RequesterId,
                    request.BranchId), cancellationToken);

            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "PermissionRejected",
                "PermissionRequest",
                request.Id,
                now,
                before,
                JsonSerializer.SerializeToElement(new
                {
                    state = request.State.ToString(),
                    permission = request.RequestedPermission,
                })), cancellationToken);

            return true;
        }, cancellationToken);
    }
}
