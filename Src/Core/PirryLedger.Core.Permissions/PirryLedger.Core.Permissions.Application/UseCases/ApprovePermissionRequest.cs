using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Persistence;
using System.Transactions;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Permissions.Application.Exceptions;
using PirryLedger.Core.Permissions.Application.Ports;
using PirryLedger.Core.Permissions.Domain.Entities;

namespace PirryLedger.Core.Permissions.Application.UseCases;

// Los permisos de anulacion aplican el cambio en la factura al aprobar.
// RF-GP-03 + RF-GP-05 + RF-GP-07: los demas permisos pasan por
// tres transiciones en una sola operacion (misma transaccion EF Core):
//
//   1. Pending -> Approved: graba aprobador e instante UTC.
//   2. Approved -> Applied: graba el instante de aplicacion.
//   3. INSERT en per_permission_grants: registra la concesion.
//
// La regla de RF-GP-07 (no resolver tu propia solicitud) se compara por
// identidad (Id del solicitante contra Id del resolutor), no por role, tal
// como exige current-iteration.md punto 2.
public sealed class ApprovePermissionRequest
{
    private readonly IAuditWriter? _audit;
    private readonly INotificationPublisher? _notifications;
    private readonly IApplicationTransaction? _transaction;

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
        IApprovedInvoiceCancellation? invoiceCancellation = null,
        INotificationPublisher? notifications = null, IApplicationTransaction? transaction = null, IAuditWriter? audit = null)
    {
        _requests = requests;
        _grants = grants;
        _authorization = authorization;
        _passwordResetIssuer = passwordResetIssuer;
        _clock = clock;
        _notifications = notifications;
        _transaction = transaction;
        _audit = audit;
        _invoiceCancellation = invoiceCancellation;
    }

    public async Task ExecuteAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        if (_transaction is null)
        {
            await ExecuteCoreAsync(requestId, cancellationToken);
            return;
        }
        var resolved = await _transaction.ExecuteAsync(async () =>
        {
            await ExecuteCoreAsync(requestId, cancellationToken);
            return await _requests.FindByIdAsync(requestId, cancellationToken);
        }, cancellationToken);
        // ADR 014: emisión de recuperación conserva su flujo posterior a aprobación.
        if (resolved?.RequestedPermission == PermissionNames.ResetPassword)
            await _passwordResetIssuer.IssueAsync(resolved.RequesterId, cancellationToken);
    }

    private async Task ExecuteCoreAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.ApprovePermissionRequest, cancellationToken);

        using var transaction = _transaction is null ? new TransactionScope(TransactionScopeAsyncFlowOption.Enabled) : null;
        var request = await _requests.FindByIdAsync(requestId, cancellationToken);

        if (request is null)
        {
            throw new PermissionRequestRejectedException("La solicitud indicada no existe.");
        }

        // RF-GP-06: aprobar dos veces la misma solicitud falla por la maquina
        // de estados. La regla vive en PermissionRequest.Approve.
        if (request.State != Domain.Enums.PermissionRequestState.Pending)
        {
            throw new InvalidPermissionRequestTransitionApplicationException(
                "Solo se pueden aprobar solicitudes en estado Pendiente.");
        }

        // RF-GP-07: nadie resuelve su propia solicitud. Compara identidades,
        // no roles: si el caller tiene el rol Administrator (el filtro lo
        // confirma) pero su Id coincide con el del solicitante, se rechaza.
        if (request.RequesterId == caller.Id)
        {
            throw new SelfResolutionRejectedException();
        }

        var now = _clock.UtcNow;

        if (PermissionNames.IsCancelInvoice(request.RequestedPermission, out var invoiceId))
        {
            if (_invoiceCancellation is null
                || !await _invoiceCancellation.TryCancelAsync(invoiceId, cancellationToken))
            {
                throw new PermissionRequestRejectedException("La factura indicada no se puede anular.");
            }

            request.Approve(caller.Id, now);
            request.MarkApplied(now);
            await _requests.SaveAsync(request, cancellationToken);
            if (_audit is not null)
                await _audit.AppendAsync(AuditEvent.Create(caller.Id, AuditAction.PermissionApproved,
                    AuditEntity.PermissionRequest, request.Id, request.ApprovedAtUtc!.Value,
                    new { State = "Pending", request.RequesterId, request.RequestedPermission },
                    new { State = request.State.ToString(), request.RejectionReason }), cancellationToken);
            if (_notifications is not null)
                await _notifications.PublishAsync(new NotificationEvent(NotificationEventKind.PermissionApproved, request.Id,
                    $"Su solicitud de {request.RequestedPermission} fue aprobada.", request.RequesterId, request.BranchId), cancellationToken);
            transaction?.Complete();
            return;
        }

        transaction?.Dispose();

        // RF-GP-03: aprobar registra aprobador e instante UTC.
        request.Approve(caller.Id, now);

        // RF-GP-05: aplicar ocurre en la misma operacion. Si algo falla a
        // partir de aqui, la transicion EF Core hace rollback y la solicitud
        // sigue en Pending sin aprobador ni permiso concedido.
        request.MarkApplied(now);

        // RF-GP-05 + ADR 008: el INSERT de la concesion vive en la misma
        // transaccion. La pieza de Business que registre auditorias futuras
        // (semana 14) vera el par (granted_at_utc, granted_by_user_id) ya
        // rellenado.
        var grant = PermissionGrant.Create(
            request.RequesterId,
            request.RequestedPermission,
            now,
            caller.Id);

        await _grants.SaveAsync(grant, cancellationToken);
        await _requests.SaveAsync(request, cancellationToken);
        if (_audit is not null)
            await _audit.AppendAsync(AuditEvent.Create(caller.Id, AuditAction.PermissionApproved,
                AuditEntity.PermissionRequest, request.Id, request.ApprovedAtUtc!.Value,
                new { State = "Pending", request.RequesterId, request.RequestedPermission },
                new { State = request.State.ToString(), request.RejectionReason }), cancellationToken);
        if (_notifications is not null)
            await _notifications.PublishAsync(new NotificationEvent(NotificationEventKind.PermissionApproved, request.Id,
                $"Su solicitud de {request.RequestedPermission} fue aprobada.", request.RequesterId, request.BranchId), cancellationToken);

        // ADR 014: aprobar un ResetPassword es lo que dispara el codigo de
        // recuperacion. Hasta aqui no se emitio nada, asi que "codigo valido"
        // implica "aprobacion concedida" y RF-CA-11 se sigue cumpliendo.
        //
        // Va despues de guardar la concesion a proposito: si el envio falla, la
        // concesion ya existe y el Administrador puede reintentar con
        // force-reset (ADR 014, consecuencias).
        if (_transaction is null && request.RequestedPermission == PermissionNames.ResetPassword)
        {
            await _passwordResetIssuer.IssueAsync(request.RequesterId, cancellationToken);
        }
    }
}
