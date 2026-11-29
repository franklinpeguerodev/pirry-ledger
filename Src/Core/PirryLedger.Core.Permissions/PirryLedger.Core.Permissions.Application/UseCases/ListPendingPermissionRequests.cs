using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Permissions.Application.Ports;
using PirryLedger.Core.Permissions.Domain.Enums;

namespace PirryLedger.Core.Permissions.Application.UseCases;

// RF-GP-02: un Administrador lista las solicitudes pendientes.
// El contrato de revalidación aplica la política que declara AccessControl.
public sealed class ListPendingPermissionRequests
{
    private readonly IPermissionRequestRepository _requests;
    private readonly ICurrentOperationAuthorization _authorization;

    public ListPendingPermissionRequests(IPermissionRequestRepository requests, ICurrentOperationAuthorization authorization)
    {
        _requests = requests;
        _authorization = authorization;
    }

    public async Task<IReadOnlyList<ListedPermissionRequest>> ExecuteAsync(
        CancellationToken cancellationToken = default)
    {
        _ = await _authorization.RevalidateAsync(Operation.ListPendingPermissionRequests, cancellationToken);

        var requests = await _requests.ListByStateAsync(PermissionRequestState.Pending, cancellationToken);

        return requests.Select(PermissionRequestMapping.ToListed).ToList();
    }
}
