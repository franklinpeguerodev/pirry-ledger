using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Persistence;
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
    private readonly IUserRepository _users;
    private readonly IRecoveryCodeRepository _codes;
    private readonly Authenticate _auth;
    private readonly IPermissionAuthority _permissions;
    private readonly IPasswordResetIssuer _issuer;
    private readonly IClock _clock;
    private readonly IPasswordHasher _hasher;
    private readonly IAuditWriter _auditWriter;
    private readonly IApplicationTransaction _transaction;

    public ForcePasswordReset(
        IUserRepository users,
        IRecoveryCodeRepository codes,
        Authenticate auth,
        IPermissionAuthority permissions,
        IPasswordResetIssuer issuer,
        IClock clock,
        IPasswordHasher hasher,
        IAuditWriter auditWriter,
        IApplicationTransaction transaction)
    {
        _users = users;
        _codes = codes;
        _auth = auth;
        _permissions = permissions;
        _issuer = issuer;
        _clock = clock;
        _hasher = hasher;
        _auditWriter = auditWriter;
        _transaction = transaction;
    }

    public async Task ExecuteAsync(string token, Guid userId, CancellationToken cancellationToken = default)
    {
        var caller = await _auth.ExecuteWithRoleAsync(
            token,
            RoleRequirements.RequiredRole(Operation.ForceReset),
            cancellationToken);

        await _transaction.ExecuteAsync(async () =>
        {
            var user = await _users.FindByIdForUpdateAsync(userId, cancellationToken)
                ?? throw new AdministrationOperationRejectedException("No existe ese usuario.");

            var now = _clock.UtcNow;
            var hasPendingReset = await _codes.HasPendingAsync(user.Id, now, cancellationToken);
            var before = JsonSerializer.SerializeToElement(new
            {
                credentialVersion = user.CredentialVersion,
                passwordChangedAtUtc = user.PasswordChangedAtUtc,
                resetStatus = hasPendingReset ? "pending" : "not-pending",
            });
            user.ChangePassword(_hasher.Hash(OneTimeCodeGenerator.Generate()), now);
            await _users.SaveAsync(user, cancellationToken);
            await _permissions.GrantAsync(user.Id, PermissionNames.ResetPassword, caller.Id, cancellationToken);
            await _issuer.IssueForcedAsync(user.Id, caller.Id, cancellationToken);
            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "PasswordResetForced",
                "User",
                user.Id,
                now,
                before,
                JsonSerializer.SerializeToElement(new
                {
                    credentialVersion = user.CredentialVersion,
                    passwordChangedAtUtc = user.PasswordChangedAtUtc,
                    resetStatus = "pending",
                    origin = PasswordResetOrigin.Administrator.ToString(),
                    initiatedByUserId = caller.Id,
                })), cancellationToken);
            return true;
        }, cancellationToken);
    }
}
