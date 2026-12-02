using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Permissions.Application.Exceptions;
using PirryLedger.Core.Permissions.Application.Ports;
using PirryLedger.Core.Permissions.Domain;
using PirryLedger.Core.Permissions.Domain.Entities;

namespace PirryLedger.Core.Permissions.Application.UseCases;

public sealed class ApprovePermissionRequest
{
    private readonly INotificationPublisher? _notifications;
    private readonly IApplicationTransaction _transaction;
    private readonly IAuditWriter _auditWriter;
    private readonly IPermissionRequestRepository _requests;
    private readonly IPermissionGrantRepository _grants;
    private readonly ICurrentOperationAuthorization _authorization;
    private readonly IPasswordResetIssuer _passwordResetIssuer;
    private readonly IClock _clock;
    private readonly IApprovedInvoiceCancellation? _invoiceCancellation;

    public ApprovePermissionRequest(
        IPermissionRequestRepository requests,
        IPermissionGrantRepository grants,
        ICurrentOperationAuthorization authorization,
        IPasswordResetIssuer passwordResetIssuer,
        IClock clock,
        IAuditWriter auditWriter,
        IApplicationTransaction transaction,
        IApprovedInvoiceCancellation? invoiceCancellation = null,
        INotificationPublisher? notifications = null)
    {
        _requests = requests;
        _grants = grants;
        _authorization = authorization;
        _passwordResetIssuer = passwordResetIssuer;
        _clock = clock;
        _auditWriter = auditWriter;
        _transaction = transaction;
        _invoiceCancellation = invoiceCancellation;
        _notifications = notifications;
    }

    public async Task ExecuteAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.ApprovePermissionRequest, cancellationToken);
        var resolved = await _transaction.ExecuteAsync(async () =>
        {
            var request = await _requests.FindByIdForUpdateAsync(requestId, cancellationToken)
                ?? throw new PermissionRequestRejectedException("La solicitud indicada no existe.");

            if (request.State != Domain.Enums.PermissionRequestState.Pending)
                throw new InvalidPermissionRequestTransitionApplicationException(
                    "Solo se pueden aprobar solicitudes en estado Pendiente.");
            if (request.RequesterId == caller.Id)
                throw new SelfResolutionRejectedException();
            if (!PermissionCatalog.IsKnown(request.RequestedPermission))
                throw new PermissionRequestRejectedException("El permiso solicitado ya no está disponible.");

            var before = JsonSerializer.SerializeToElement(new
            {
                state = request.State.ToString(),
                permission = request.RequestedPermission,
            });
            var now = _clock.UtcNow;

            if (PermissionNames.IsCancelInvoice(request.RequestedPermission, out var invoiceId))
            {
                if (_invoiceCancellation is null
                    || !await _invoiceCancellation.TryCancelAsync(invoiceId, cancellationToken))
                    throw new PermissionRequestRejectedException("La factura indicada no se puede anular.");

                request.Approve(caller.Id, now);
                request.MarkApplied(now);
                await _requests.SaveAsync(request, cancellationToken);
                if (_notifications is not null)
                    await _notifications.PublishAsync(new NotificationEvent(
                        NotificationEventKind.PermissionApproved,
                        request.Id,
                        $"Su solicitud de {request.RequestedPermission} fue aprobada.",
                        request.RequesterId,
                        request.BranchId), cancellationToken);
            }
            else
            {
                request.Approve(caller.Id, now);
                request.MarkApplied(now);

                var grant = PermissionGrant.Create(
                    request.RequesterId,
                    request.RequestedPermission,
                    now,
                    caller.Id);
                await _grants.SaveAsync(grant, cancellationToken);
                await _requests.SaveAsync(request, cancellationToken);
                if (_notifications is not null)
                    await _notifications.PublishAsync(new NotificationEvent(
                        NotificationEventKind.PermissionApproved,
                        request.Id,
                        $"Su solicitud de {request.RequestedPermission} fue aprobada.",
                        request.RequesterId,
                        request.BranchId), cancellationToken);
            }

            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "PermissionApproved",
                "PermissionRequest",
                request.Id,
                now,
                before,
                JsonSerializer.SerializeToElement(new
                {
                    state = request.State.ToString(),
                    permission = request.RequestedPermission,
                })), cancellationToken);

            return request;
        }, cancellationToken);

        if (resolved.RequestedPermission == PermissionNames.ResetPassword)
            await _passwordResetIssuer.IssueSelfAsync(resolved.RequesterId, cancellationToken);
    }
}
