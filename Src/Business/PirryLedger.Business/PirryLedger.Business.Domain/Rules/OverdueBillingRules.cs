using PirryLedger.Business.Domain.Enums;

namespace PirryLedger.Business.Domain.Rules;

public static class OverdueBillingRules
{
    public static bool IsTransferDue(PaymentMethod method, PaymentStatus status, InvoiceState invoiceState,
        DateTime verificationDueAtUtc, DateTime nowUtc)
    {
        UtcTime.Ensure(nowUtc);
        UtcTime.Ensure(verificationDueAtUtc);
        return method == PaymentMethod.Transfer && status == PaymentStatus.Registered
            && invoiceState != InvoiceState.Cancelled && nowUtc > verificationDueAtUtc;
    }

    public static bool IsBusinessDayDue(bool isOpen, DateTime issueDeadlineUtc, DateTime nowUtc)
    {
        UtcTime.Ensure(nowUtc);
        UtcTime.Ensure(issueDeadlineUtc);
        return isOpen && nowUtc >= issueDeadlineUtc;
    }
}
