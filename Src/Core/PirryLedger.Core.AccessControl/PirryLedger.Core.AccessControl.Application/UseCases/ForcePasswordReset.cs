using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Permissions;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Core.AccessControl.Application;

// RF-CA-09 y ADR 014, decision 4: el atajo del Administrator cuando el usuario
// olvido su contrasena.
//
// El Administrator que llama ES la aprobacion, asi que no pasa por una solicitud:
// invalida la contrasena anterior, concede ResetPassword con GrantAsync y emite
// el codigo. Ese codigo es lo unico que puede establecer la siguiente contrasena
// utilizable.
//
// GrantAsync hace upsert por (usuario, permiso), asi que repetir force-reset no
// acumula concesiones.
public sealed class ForcePasswordReset
{
    private readonly IAuditWriter? _audit;
    private readonly IApplicationTransaction? _transaction;
    private readonly IUserRepository _users;
    private readonly Authenticate _auth;
    private readonly IPermissionAuthority _permissions;
    private readonly IPasswordResetIssuer _issuer;
    private readonly IClock _clock;
    private readonly IPasswordHasher _hasher;

    public ForcePasswordReset(
        IUserRepository users,
        Authenticate auth,
        IPermissionAuthority permissions,
        IPasswordResetIssuer issuer,
        IClock clock,
        IPasswordHasher hasher, IAuditWriter? audit = null, IApplicationTransaction? transaction = null)
    {
        _audit = audit;
        _transaction = transaction;
        _users = users;
        _auth = auth;
        _permissions = permissions;
        _issuer = issuer;
        _clock = clock;
        _hasher = hasher;
    }

    public Task ExecuteAsync(string token, Guid userId, CancellationToken cancellationToken = default) =>
        _transaction.ExecuteMutationAsync(() => ExecuteAsyncCore(token, userId, cancellationToken), cancellationToken);

    private async Task ExecuteAsyncCore(string token, Guid userId, CancellationToken cancellationToken = default)
    {
        var caller = await _auth.ExecuteWithRoleAsync(
            token,
            RoleRequirements.RequiredRole(Operation.ForceReset),
            cancellationToken);

        var user = await _users.FindForUpdateAsync(userId, cancellationToken)
            ?? throw new AdministrationOperationRejectedException("No existe ese usuario.");

        // Se invalida la contrasena anterior de inmediato: el hash se reemplaza
        // por uno aleatorio que nadie conoce. Solo el codigo emitido abajo
        // permite establecer la siguiente contrasena utilizable.
        var previousChange = user.PasswordChangedAtUtc;
        var now = _clock.UtcNow;
        user.ChangePassword(_hasher.Hash(OneTimeCodeGenerator.Generate()), now);
        await _users.SaveAsync(user, cancellationToken);

        // La concesión se crea antes de emitir el código. La transacción
        // incluye el correo en cola y el registro de auditoría.
        await _permissions.GrantAsync(user.Id, PermissionNames.ResetPassword, caller.Id, cancellationToken);

        await _issuer.IssueForcedAsync(user.Id, caller.Id, cancellationToken);
        if (_audit is not null)
            await _audit.AppendAsync(AuditEvent.Create(caller.Id, AuditAction.PasswordResetForced, AuditEntity.User,
                user.Id, now, new { PasswordChangedAtUtc = previousChange },
                new { user.PasswordChangedAtUtc, State = "ResetRequired", InitiatedBy = "Administrator", InitiatorId = caller.Id }),
                cancellationToken);
    }
}
