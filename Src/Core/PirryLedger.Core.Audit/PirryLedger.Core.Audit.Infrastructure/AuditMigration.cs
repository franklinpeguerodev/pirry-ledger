using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Contracts.Persistence;

namespace PirryLedger.Core.Audit.Infrastructure;

internal sealed class AuditMigration(AuditDbContext context) : IModuleMigration
{
    public string Name => "Audit";

    public Task ApplyAsync(CancellationToken cancellationToken) =>
        context.Database.MigrateAsync(cancellationToken);
}
