using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Core.AccessControl.Application;

public sealed class RecoveryRejectedException : Exception
{
    public RecoveryRejectedException() : base("El codigo de recuperacion no es valido.")
    {
    }
}

// RF-CA-09, RF-CA-10 y RF-CA-11, y docs/adr/014-password-change-permission.md.
//
// El flujo de recuperacion cambio en ADR 014 y el cambio importa:
//
//   Standard -> pedir la recuperacion NO genera codigo ni envia correo. Crea una
//               solicitud ResetPassword Pending. El codigo se emite cuando un
//               Administrator la aprueba (ApprovePermissionRequest llama a
//               IPasswordResetIssuer). Asi "codigo valido" implica "aprobacion
//               concedida" y RF-CA-11 se cumple tal como esta escrito.
//
//   Administrator -> excepcion 9: recupera su cuenta con solo su buzon, igual
//               que antes. Si exigiera aprobacion, con un solo Administrator
//               RF-GP-07 haria imposible aprobar su propia solicitud y el
//               sistema quedaria encerrado.
//
// La respuesta de RequestAsync es la misma exista o no el correo, y en los dos
// caminos: el endpoint siempre responde 202. Que el Standard no reciba nada
// todavia no se revela en la API; lo explica el README.
public sealed class PasswordRecovery
{
    private readonly IAuditWriter? _audit;
    private readonly IApplicationTransaction? _transaction;
    private readonly IUserRepository _users;
    private readonly IRecoveryCodeRepository _codes;
    private readonly IPasswordResetIssuer _issuer;
    private readonly IPermissionAuthority _permissions;
    private readonly IPermissionRequestGateway _requests;
    private readonly IClock _clock;
    private readonly IPasswordHasher _hasher;

    public PasswordRecovery(
        IUserRepository users,
        IRecoveryCodeRepository codes,
        IPasswordResetIssuer issuer,
        IPermissionAuthority permissions,
        IPermissionRequestGateway requests,
        IClock clock,
        IPasswordHasher hasher, IAuditWriter? audit = null, IApplicationTransaction? transaction = null)
    {
        _audit = audit;
        _transaction = transaction;
        _users = users;
        _codes = codes;
        _issuer = issuer;
        _permissions = permissions;
        _requests = requests;
        _clock = clock;
        _hasher = hasher;
    }

    public async Task RequestAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (!EmailValidator.Evaluate(email).IsValid)
        {
            return;
        }

        var user = await _users.FindByEmailAsync(email!.Trim(), cancellationToken);
        if (user is null)
        {
            return;
        }

        // ADR 014, decision 6: el Administrator esta exento. Su codigo se emite
        // y se envia ahora, como antes.
        if (user.Role == Role.Administrator)
        {
            await _issuer.IssueAsync(user.Id, cancellationToken);
            return;
        }

        // ADR 014, decision 2: el Standard no recibe codigo hasta que un
        // Administrator apruebe. Si ya hay una Pending, no se crea otra
        // (PermissionRequestGateway deduplica) y la respuesta no cambia.
        await _requests.RequestAsync(user.Id, PermissionNames.ResetPassword, cancellationToken);
    }

    public Task CompleteAsync(string? plainCode, string? newPassword, CancellationToken cancellationToken = default) =>
        _transaction.ExecuteMutationAsync(() => CompleteAsyncCore(plainCode, newPassword, cancellationToken), cancellationToken);

    private async Task CompleteAsyncCore(
        string? plainCode,
        string? newPassword,
        CancellationToken cancellationToken = default)
    {
        var policy = PasswordPolicy.Evaluate(newPassword);
        if (!policy.IsValid)
        {
            throw new RegistrationRejectedException(policy.Reason!);
        }

        if (string.IsNullOrWhiteSpace(plainCode))
            throw new RecoveryRejectedException();

        var hash = OneTimeCodeGenerator.CalculateHash(plainCode.Trim());
        var candidate = await _codes.ReadByHashAsync(hash, cancellationToken);
        var user = candidate is null ? null : await _users.FindForUpdateAsync(candidate.UserId, cancellationToken);
        var code = user is null ? null : await _codes.FindByHashAsync(hash, cancellationToken);
        if (code is null || user is null || code.IsUsed || code.HasExpired(_clock.UtcNow))
        {
            throw new RecoveryRejectedException();
        }

        // ADR 014: el Standard consume la concesion ResetPassword. Si no la
        // tiene, el codigo no sirve: el codigo solo se emitio porque un
        // Administrator aprobo, asi que no tener la concesion significa que se
        // uso ya o que algo no cuadra. El Administrator esta exento.
        //
        // La concesión, el código usado, la contraseña y la auditoría
        // se confirman juntos en la transacción de la operación.
        if (user.Role == Role.Standard
            && !await _permissions.ConsumeAsync(user.Id, PermissionNames.ResetPassword, cancellationToken))
        {
            throw new RecoveryRejectedException();
        }

        var previousChange = user.PasswordChangedAtUtc;
        var now = _clock.UtcNow;
        user.ChangePassword(_hasher.Hash(newPassword!), now);
        code.MarkUsed(now);
        await _users.SaveAsync(user, cancellationToken);
        await _codes.SaveAsync(code, cancellationToken);
        if (_audit is not null)
            await _audit.AppendAsync(AuditEvent.Create(user.Id, AuditAction.PasswordResetCompleted, AuditEntity.User,
                user.Id, now, new { PasswordChangedAtUtc = previousChange, State = "ResetPending" },
                new
                {
                    user.PasswordChangedAtUtc, State = "Completed",
                    InitiatedBy = !code.OriginRecorded ? "Unknown" :
                        code.InitiatedByAdministratorId.HasValue ? "Administrator" : "Self",
                    InitiatorId = code.OriginRecorded ? code.InitiatedByAdministratorId ?? user.Id : (Guid?)null
                }), cancellationToken);
    }
}
