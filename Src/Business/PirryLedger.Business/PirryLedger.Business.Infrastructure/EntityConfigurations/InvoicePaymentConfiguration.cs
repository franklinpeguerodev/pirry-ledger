using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PirryLedger.Business.Domain.Entities;
using PirryLedger.Business.Domain.Enums;

namespace PirryLedger.Business.Infrastructure.EntityConfigurations;

public sealed class InvoicePaymentConfiguration : IEntityTypeConfiguration<InvoicePayment>
{
    public void Configure(EntityTypeBuilder<InvoicePayment> builder)
    {
        var transfer = (int)PaymentMethod.Transfer;
        builder.ToTable("bil_invoice_payments", table => table.HasCheckConstraint(
            "ck_bil_invoice_payments_verification_deadline",
            $"(method = {transfer} AND verification_due_at_utc IS NOT NULL AND verification_due_at_utc > registered_at_utc) OR " +
            $"(method <> {transfer} AND verification_due_at_utc IS NULL)"));

        builder.HasKey(payment => payment.Id);

        builder.Property(payment => payment.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(payment => payment.InvoiceId).HasColumnName("invoice_id");

        builder.Property(payment => payment.Kind).HasColumnName("kind").HasConversion<int>();

        builder.Property(payment => payment.Method).HasColumnName("method").HasConversion<int>();

        builder.Property(payment => payment.Status).HasColumnName("status").HasConversion<int>();

        builder.Property(payment => payment.Amount).HasColumnName("amount").HasColumnType("numeric(12,2)");

        builder.Property(payment => payment.ReceivedAmount).HasColumnName("received_amount").HasColumnType("numeric(12,2)");

        builder.Property(payment => payment.ChangeAmount).HasColumnName("change_amount").HasColumnType("numeric(12,2)");

        builder.Property(payment => payment.RegisteredAtUtc).HasColumnName("registered_at_utc");
        builder.Property(payment => payment.VerificationDueAtUtc).HasColumnName("verification_due_at_utc");

        builder.Property(payment => payment.RegisteredByUserId).HasColumnName("registered_by_user_id");
        builder.Property(payment => payment.ResolvedAtUtc).HasColumnName("resolved_at_utc");
        builder.Property(payment => payment.ResolvedByUserId).HasColumnName("resolved_by_user_id");
        builder.Property(payment => payment.RejectionReason).HasColumnName("rejection_reason");

        builder.HasIndex(payment => payment.InvoiceId);
        builder.HasIndex(payment => payment.InvoiceId, "PendingDebtTransfer")
            .HasDatabaseName("ux_bil_pending_debt_transfer").IsUnique()
            .HasFilter($"kind = {(int)PaymentKind.Debt} AND method = {(int)PaymentMethod.Transfer} AND status = {(int)PaymentStatus.Registered}");
    }
}
