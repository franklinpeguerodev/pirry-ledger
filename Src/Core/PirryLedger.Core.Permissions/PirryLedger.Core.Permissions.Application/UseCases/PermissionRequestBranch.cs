using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Permissions.Application.Exceptions;

namespace PirryLedger.Core.Permissions.Application;

internal static class PermissionRequestBranch
{
    public static async Task<Guid> ResolveAsync(
        IBranchDirectory directory, bool administrator, Guid? assignedBranch, CancellationToken cancellationToken)
    {
        if (assignedBranch is null || assignedBranch == Guid.Empty)
            throw new PermissionRequestRejectedException("El solicitante debe tener una sucursal asignada.");
        if (administrator)
        {
            var branches = await directory.ListAsync(cancellationToken);
            return branches.SingleOrDefault(branch => branch.IsGlobal)?.Id
                ?? throw new PermissionRequestRejectedException("La sucursal global no está disponible.");
        }

        var assigned = await directory.FindAsync(assignedBranch.Value, cancellationToken);
        if (assigned is null || assigned.IsGlobal)
            throw new PermissionRequestRejectedException("El Estándar debe tener una sucursal física.");
        return assigned.Id;
    }
}
