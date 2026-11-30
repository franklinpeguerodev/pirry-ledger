using Microsoft.EntityFrameworkCore;
using PirryLedger.Core.Audit.Domain;

namespace PirryLedger.Core.Audit.Infrastructure;

public sealed partial class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    internal DbSet<AuditEntry> Entries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entry = modelBuilder.Entity<AuditEntry>();
        entry.ToTable("aud_entries");
        entry.HasKey(row => row.Id);
        entry.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        entry.Property(row => row.ActorId).HasColumnName("actor_id");
        entry.Property(row => row.Action).HasColumnName("action").IsRequired();
        entry.Property(row => row.Entity).HasColumnName("entity").IsRequired();
        entry.Property(row => row.EntityId).HasColumnName("entity_id");
        entry.Property(row => row.OccurredAtUtc).HasColumnName("occurred_at_utc");
        entry.Property(row => row.Before).HasColumnName("before_value").HasColumnType("jsonb");
        entry.Property(row => row.After).HasColumnName("after_value").HasColumnType("jsonb");
        entry.HasIndex(row => new { row.OccurredAtUtc, row.Id });
        entry.HasIndex(row => new { row.ActorId, row.OccurredAtUtc, row.Id });
        entry.HasIndex(row => new { row.Entity, row.OccurredAtUtc, row.Id });
    }
}
