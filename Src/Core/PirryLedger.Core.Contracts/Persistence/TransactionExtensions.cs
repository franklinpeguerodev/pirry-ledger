namespace PirryLedger.Core.Contracts.Persistence;

public static class TransactionExtensions
{
    public static Task ExecuteMutationAsync(
        this IApplicationTransaction? transaction, Func<Task> mutation, CancellationToken cancellationToken) =>
        transaction is null ? mutation() : transaction.ExecuteAsync(async () =>
        {
            await mutation();
            return true;
        }, cancellationToken);
}
