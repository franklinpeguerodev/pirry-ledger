using PirryLedger.Business.Application.Ports;
using PirryLedger.Business.Domain.Rules;
using PirryLedger.Core.Contracts.Notifications;

namespace PirryLedger.Business.Application.UseCases;

public sealed class BillingOverdueNotificationSource(IOverdueBillingRepository repository) : IOverdueNotificationSource
{
    public bool Handles(NotificationEventKind kind) => kind is NotificationEventKind.TransferOverdue or NotificationEventKind.BusinessDayOverdue;

    public async Task<IReadOnlyList<OverdueNotificationCandidate>> FindCandidatesAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        UtcTime.Ensure(nowUtc);
        var payments = await repository.FindDuePendingTransfersAsync(nowUtc, cancellationToken);
        var days = await repository.FindDueOpenDaysAsync(nowUtc, cancellationToken);
        return payments.Where(payment => IsDue(payment, nowUtc))
            .Select(payment => new OverdueNotificationCandidate(
                NotificationEventKind.TransferOverdue, payment.Id, payment.VerificationDueAtUtc))
            .Concat(days.Select(day => new OverdueNotificationCandidate(
                NotificationEventKind.BusinessDayOverdue, day.Day.Id, day.Day.IssueDeadlineUtc)))
            .ToArray();
    }

    public Task<NotificationEvent?> RevalidateAsync(OverdueNotificationCandidate candidate, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        FindEventAsync(candidate.Kind, candidate.SourceId, nowUtc, true, cancellationToken);

    public async Task<bool> IsRelevantAsync(NotificationEventKind kind, Guid sourceId, DateTime nowUtc, CancellationToken cancellationToken = default) =>
        await FindEventAsync(kind, sourceId, nowUtc, false, cancellationToken) is not null;

    private async Task<NotificationEvent?> FindEventAsync(NotificationEventKind kind, Guid id, DateTime now, bool locked, CancellationToken ct)
    {
        if (kind == NotificationEventKind.TransferOverdue)
        {
            var payment = await repository.FindTransferAsync(id, locked, ct);
            if (payment is null || !IsDue(payment, now)) return null;

            var days = (payment.VerificationDueAtUtc - payment.RegisteredAtUtc).Days;
            var window = days == 1 ? "1 día" : $"{days} días";
            return new NotificationEvent(kind, id,
                $"Transferencia de {payment.Amount:F2} en factura {payment.InvoiceId}, sucursal {payment.BranchName}, " +
                $"pendiente de verificar tras superar su plazo de {window}.", BranchId: payment.BranchId);
        }
        if (kind == NotificationEventKind.BusinessDayOverdue)
        {
            var day = await repository.FindDayAsync(id, locked, ct);
            return day is not null && OverdueBillingRules.IsBusinessDayDue(day.Day.IsOpen, day.Day.IssueDeadlineUtc, now)
                ? new NotificationEvent(kind, id, $"La jornada {day.Day.BusinessDate:yyyy-MM-dd} de {day.BranchName} sigue abierta después de su límite de cierre.", BranchId: day.Day.BranchId)
                : null;
        }
        throw new ArgumentException("El tipo de aviso no corresponde a Billing.");
    }

    private static bool IsDue(OverdueTransfer payment, DateTime now) => OverdueBillingRules.IsTransferDue(
        payment.Method, payment.Status, payment.InvoiceState, payment.VerificationDueAtUtc, now);
}
