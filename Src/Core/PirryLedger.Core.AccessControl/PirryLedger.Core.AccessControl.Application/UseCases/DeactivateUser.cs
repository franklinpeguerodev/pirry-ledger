using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Core.AccessControl.Application;

// RF-CA-20: un Administrator desactiva y reactiva usuarios.
//
// La session abierta del user desactivado deja de servir por el mecanismo de
// CredentialVersion, sin tocar ninguna fila de session: es el dominio quien sube el
// numero (user.Deactivate). Este caso de uso solo guarda el cambio.
//
// Cuatro rechazos, y el orden importa:
//
// 1. Role insuficiente: el 403 de RF-CA-06, igual que en las otras operaciones.
// 2. Desactivarse a si mismo. El enunciado lo pide explicitamente, y el motivo
//    es que un Administrator que se desactiva se queda sin su propia
//    administracion y no puede deshacerlo desde la aplicacion.
// 3. Cuenta ya inactiva. Va antes que el cuarto a proposito, para que el message
//    describa lo que de verdad pasa.
// 4. Quedarse sin ningun Administrator Active. Esta regla NO la pide el
//    enunciado: se decidio a proposito el 2026-10-01, porque Deactivate al
//    ultimo Administrator deja el sistema sin administracion y despues no hay
//    forma de arreglarlo por la API, solo por intervencion manual en la base.
public sealed class DeactivateUser
{
    private readonly IUserRepository _users;
    private readonly Authenticate _authenticate;
    private readonly IAuditWriter _auditWriter;
    private readonly IApplicationTransaction _transaction;
    private readonly IClock _clock;

    public DeactivateUser(
        IUserRepository users,
        Authenticate authenticate,
        IAuditWriter auditWriter,
        IApplicationTransaction transaction,
        IClock clock)
    {
        _users = users;
        _authenticate = authenticate;
        _auditWriter = auditWriter;
        _transaction = transaction;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string plainToken,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authenticate.ExecuteWithRoleAsync(
            plainToken,
            RoleRequirements.RequiredRole(Operation.DeactivateUser),
            cancellationToken);

        await _transaction.ExecuteAsync(async () =>
        {
            if (caller.Id == userId)
                throw new AdministrationOperationRejectedException(
                    "Un Administrator no puede desactivar su propia cuenta.");

            var user = await _users.FindByIdForUpdateAsync(userId, cancellationToken);
            if (user is null)
                throw new AdministrationOperationRejectedException("No existe ese usuario.");

            if (!user.Active)
                throw new AdministrationOperationRejectedException("La cuenta ya esta inactiva.");

            if (user.Role == Role.Administrator
                && await _users.CountActiveAdministratorsAsync(cancellationToken) <= 1)
            {
                throw new AdministrationOperationRejectedException(
                    "No se puede desactivar al ultimo Administrator Active de la aplicacion.");
            }

            var before = JsonSerializer.SerializeToElement(new { active = user.Active });
            var now = _clock.UtcNow;
            try
            {
                user.Deactivate();
            }
            catch (InvalidOperationException)
            {
                throw new AdministrationOperationRejectedException("La cuenta ya esta inactiva.");
            }

            await _users.SaveAsync(user, cancellationToken);
            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "UserDeactivated",
                "User",
                user.Id,
                now,
                before,
                JsonSerializer.SerializeToElement(new { active = user.Active })), cancellationToken);
            return true;
        }, cancellationToken);
    }

    // Reactivate es la misma operation vista al reves, y por eso comparte caso de
    // uso. Lo que NO comparte son las reglas: Reactivate no tiene los dos
    // rechazos de Deactivate, porque no hay nada que romper al devolver una
    // cuenta a la vida.
    public async Task ReactivateAsync(
        string plainToken,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authenticate.ExecuteWithRoleAsync(
            plainToken,
            RoleRequirements.RequiredRole(Operation.ReactivateUser),
            cancellationToken);

        await _transaction.ExecuteAsync(async () =>
        {
            var user = await _users.FindByIdForUpdateAsync(userId, cancellationToken);
            if (user is null)
                throw new AdministrationOperationRejectedException("No existe ese usuario.");

            var before = JsonSerializer.SerializeToElement(new { active = user.Active });
            var now = _clock.UtcNow;
            try
            {
                user.Reactivate();
            }
            catch (InvalidOperationException)
            {
                throw new AdministrationOperationRejectedException("La cuenta ya esta activa.");
            }

            await _users.SaveAsync(user, cancellationToken);
            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "UserReactivated",
                "User",
                user.Id,
                now,
                before,
                JsonSerializer.SerializeToElement(new { active = user.Active })), cancellationToken);
            return true;
        }, cancellationToken);
    }
}
