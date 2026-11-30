namespace PirryLedger.Core.Contracts.Auth;

public sealed record OperationCaller(Guid Id, string Name, Guid BranchId, bool IsAdministrator);

public interface ICurrentOperationAuthorization
{
    Task<OperationCaller> RevalidateAsync(Operation operation, CancellationToken cancellationToken = default);
}
