using PirryLedger.Core.Contracts.Audit;

namespace PirryLedger.Core.AccessControl.Tests;

internal sealed class HistorialEnMemoria : IAuditWriter
{
    public List<AuditEvent> Entries { get; } = [];

    public Task AppendAsync(AuditEvent entry, CancellationToken cancellationToken)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }
}
