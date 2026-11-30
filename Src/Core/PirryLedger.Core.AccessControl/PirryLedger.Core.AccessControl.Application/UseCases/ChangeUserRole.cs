using PirryLedger.Core.AccessControl.Domain.Entities;
using PirryLedger.Core.AccessControl.Domain.Enums;
using System.Text.Json;
using PirryLedger.Core.Contracts.Audit;
using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Contracts.Persistence;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Core.AccessControl.Application;

// RF-CA-08: cambiar el role de un user, reservado al Administrator.
//
// Dos rechazos distintos, y la diferencia importa:
//
// - Si quien llama es un Standard, el rechazo es el 403 de RF-CA-06, y sale de
//   Authenticate.ExecuteWithRoleAsync. Un Standard no puede cambiar NINGUN role,
//   ni el suyo propio.
// - Si quien llama es Administrator pero se cambia el role a si mismo, el
//   rechazo es otro: es una operation invalida, no falta de permisos. Cambiarte
//   el role a ti mismo te deja encerrado fuera de la administracion en un solo
//   paso, sin que nadie mas lo decida.
//
// Que se pueda cambiar el propio role no es un caso forgotten por la prisa: es la
// unica forma de que un Administrator se quede sin su propio role, y a partir de
// ahi ya no puede deshacerlo.
public sealed class ChangeUserRole
{
    private readonly IUserRepository _users;
    private readonly Authenticate _authenticate;
    private readonly IAuditWriter _auditWriter;
    private readonly IApplicationTransaction _transaction;
    private readonly IClock _clock;

    public ChangeUserRole(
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
        string newRole,
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        var caller = await _authenticate.ExecuteWithRoleAsync(
            plainToken,
            RoleRequirements.RequiredRole(Operation.ChangeUserRole),
            cancellationToken);

        // RD-07: el role llega como texto y se convierte aqui. El endpoint no
        // hace Enum.Parse a proposito: si lo hiciera, un JSON con "Role": "inventado"
        // lanzaria una excepcion sin manejar dentro de la capa HTTP, que es donde
        // RD-07 dice que no puede pasar.
        //
        // TryParse devuelve false en vez de lanzar, y por eso el rechazo sale
        // como un 400 controlado con este message.
        if (!Enum.TryParse(newRole, ignoreCase: true, out Role role) || !Enum.IsDefined(typeof(Role), role))
        {
            throw new AdministrationOperationRejectedException("El role indicado no existe.");
        }

        // El que cambia su propio role queda sin poder deshacerlo. Se rechaza
        // aunque sea el unico caso en que el role permite hacerlo.
        if (caller.Id == userId)
        {
            throw new AdministrationOperationRejectedException(
                "Un Administrator no puede cambiar su propio role.");
        }

        await _transaction.ExecuteAsync(async () =>
        {
            var user = await _users.FindByIdForUpdateAsync(userId, cancellationToken);
            if (user is null)
                throw new AdministrationOperationRejectedException("No existe ese usuario.");

            var targetBranchId = role == Role.Standard ? branchId : Branch.AllId;
            if (role == Role.Standard
                && (branchId is null || branchId == Guid.Empty || branchId == Branch.AllId))
            {
                throw new AdministrationOperationRejectedException(
                    "Un usuario Estándar debe tener una sucursal física.");
            }

            if (user.Role == role)
            {
                if (user.BranchId != targetBranchId)
                {
                    user.AssignBranch(targetBranchId!.Value);
                    await _users.SaveAsync(user, cancellationToken);
                }
                return true;
            }

            var before = JsonSerializer.SerializeToElement(new
            {
                role = user.Role.ToString(),
                branchId = user.BranchId,
            });
            var now = _clock.UtcNow;
            if (role == Role.Standard)
            {
                user.AssignBranch(targetBranchId!.Value);
                user.ChangeRole(role);
            }
            else
            {
                user.ChangeRole(role);
                user.AssignBranch(Branch.AllId);
            }

            await _users.SaveAsync(user, cancellationToken);
            await _auditWriter.WriteAsync(new AuditEvent(
                caller.Id,
                "UserRoleChanged",
                "User",
                user.Id,
                now,
                before,
                JsonSerializer.SerializeToElement(new
                {
                    role = user.Role.ToString(),
                    branchId = user.BranchId,
                })), cancellationToken);
            return true;
        }, cancellationToken);
    }
}
