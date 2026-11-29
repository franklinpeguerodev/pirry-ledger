using PirryLedger.Core.Contracts.Auth;
using PirryLedger.Core.Permissions.Application.Ports;

namespace PirryLedger.Core.Permissions.Application.UseCases;

// RF-GP-02: un usuario autenticado lista sus propias solicitudes. El
// filtro por RequesterId vive aqui, en el caso de uso, no en el endpoint
// (mismo patron que ListUsers de AccessControl: la proyeccion al record
// de salida va aqui tambien).
public sealed class ListOwnPermissionRequests
{
    private readonly IPermissionRequestRepository _requests;
    private readonly ICurrentOperationAuthorization _authorization;

    public ListOwnPermissionRequests(IPermissionRequestRepository requests, ICurrentOperationAuthorization authorization)
    {
        _requests = requests;
        _authorization = authorization;
    }

    public async Task<IReadOnlyList<ListedPermissionRequest>> ExecuteAsync(
        CancellationToken cancellationToken = default)
    {
        var caller = await _authorization.RevalidateAsync(Operation.ListOwnPermissionRequests, cancellationToken);

        var requests = await _requests.ListByRequesterAsync(caller.Id, cancellationToken);

        return requests.Select(PermissionRequestMapping.ToListed).ToList();
    }
}