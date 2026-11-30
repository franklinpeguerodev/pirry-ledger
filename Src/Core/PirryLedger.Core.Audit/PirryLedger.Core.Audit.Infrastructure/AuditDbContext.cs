using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Audit.Domain;

namespace PirryLedger.Core.Audit.Infrastructure;

public sealed partial class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options) : base(options)
    {
    }

    public DbSet<AuditEntry> Entries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AuditDbContext).Assembly);
}
