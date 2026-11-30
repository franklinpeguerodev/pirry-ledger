using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Notifications;
using PirryLedger.Core.Contracts.Time;
using PirryLedger.Core.Contracts.Persistence;

namespace PirryLedger.Core.AccessControl.Application;

// ADR 014: emision del codigo de recuperacion. Es la implementacion del
// contrato IPasswordResetIssuer que usa la pieza de Permissions al aprobar una
// solicitud ResetPassword.
//
// Solo usa puertos (IUserRepository, IRecoveryCodeRepository, IEmailQueue) y el
// reloj: no conoce HTTP ni la pieza de Permissions. Eso es lo que permite que
// Permissions dependa del contrato y no de esta clase (RD-03).
//
// Invalida los codigos pendientes antes de emitir el nuevo: dos codigos validos a
// la vez serian dos formas de restablecer la misma cuenta.
public sealed class PasswordResetIssuer : IPasswordResetIssuer
{
    private readonly IUserRepository _users;
    private readonly IRecoveryCodeRepository _codes;
    private readonly IEmailQueue _emailQueue;
    private readonly IClock _clock;
    private readonly TimeSpan _validity;
    private readonly IApplicationTransaction _transaction;

    public PasswordResetIssuer(
        IUserRepository users,
        IRecoveryCodeRepository codes,
        IEmailQueue emailQueue,
        IClock clock,
        TimeSpan validity,
        IApplicationTransaction transaction)
    {
        _users = users;
        _codes = codes;
        _emailQueue = emailQueue;
        _clock = clock;
        _validity = validity;
        _transaction = transaction;
    }

    public Task IssueSelfAsync(Guid userId, CancellationToken cancellationToken = default) =>
        IssueAsync(userId, PasswordResetOrigin.Self, userId, cancellationToken);

    public Task IssueForcedAsync(Guid userId, Guid administratorId, CancellationToken cancellationToken = default) =>
        IssueAsync(userId, PasswordResetOrigin.Administrator, administratorId, cancellationToken);

    private Task IssueAsync(
        Guid userId,
        PasswordResetOrigin origin,
        Guid initiatedByUserId,
        CancellationToken cancellationToken) =>
        _transaction.ExecuteAsync(async () =>
        {
            await IssueCoreAsync(userId, origin, initiatedByUserId, cancellationToken);
            return true;
        }, cancellationToken);

    private async Task IssueCoreAsync(
        Guid userId,
        PasswordResetOrigin origin,
        Guid initiatedByUserId,
        CancellationToken cancellationToken)
    {
        // Un usuario que no existe es un error de programacion del llamante: la
        // solicitud aprobada apunta a un User real. Se responde con un rechazo
        // controlado y sin datos (RD-08), no con una traza.
        var user = await _users.FindByIdForUpdateAsync(userId, cancellationToken)
            ?? throw new AdministrationOperationRejectedException("No existe ese usuario.");

        await _codes.InvalidatePendingAsync(user.Id, cancellationToken);

        var plainCode = OneTimeCodeGenerator.Generate();

        await _codes.SaveAsync(
            RecoveryCode.Create(
                user.Id,
                OneTimeCodeGenerator.CalculateHash(plainCode),
                _clock.UtcNow,
                _validity,
                origin,
                initiatedByUserId),
            cancellationToken);

        // RF-NOT-08: se encola y la operation termina. El codigo en claro solo
        // existe dentro del cuerpo del correo.
        await _emailQueue.EnqueueAsync(
            new QueuedEmail(
                user.Email,
                RecoveryEmail.Subject,
                RecoveryEmail.BuildBody(plainCode, _validity)),
            cancellationToken);
    }
}
