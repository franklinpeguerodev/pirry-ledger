using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PirryLedger.Core.Audit.Domain;

namespace PirryLedger.Core.Audit.Infrastructure;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("aud_entries");
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).HasColumnName("id");
        builder.Property(entry => entry.ActorId).HasColumnName("actor_id").IsRequired();
        builder.Property(entry => entry.Action).HasColumnName("action").HasMaxLength(100).IsRequired();
        builder.Property(entry => entry.Entity).HasColumnName("entity").HasMaxLength(100).IsRequired();
        builder.Property(entry => entry.EntityId).HasColumnName("entity_id").IsRequired();
        builder.Property(entry => entry.OccurredAtUtc).HasColumnName("occurred_at_utc").IsRequired();
        builder.Property(entry => entry.BeforeValueJson).HasColumnName("before_value").HasColumnType("jsonb").IsRequired();
        builder.Property(entry => entry.AfterValueJson).HasColumnName("after_value").HasColumnType("jsonb").IsRequired();
        builder.HasIndex(entry => new { entry.OccurredAtUtc, entry.Id })
            .HasDatabaseName("ix_aud_entries_occurred_id");
        builder.HasIndex(entry => new { entry.ActorId, entry.OccurredAtUtc })
            .HasDatabaseName("ix_aud_entries_actor_occurred");
        builder.HasIndex(entry => new { entry.Entity, entry.OccurredAtUtc })
            .HasDatabaseName("ix_aud_entries_entity_occurred");
    }
}
