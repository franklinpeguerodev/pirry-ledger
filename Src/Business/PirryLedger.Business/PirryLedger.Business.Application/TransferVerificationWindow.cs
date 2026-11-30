using PirryLedger.Business.Domain.Rules;

namespace PirryLedger.Business.Application;

public sealed class TransferVerificationWindow(TimeSpan duration)
{
    public DateTime DeadlineFor(DateTime registeredAtUtc)
    {
        if (duration > DateTime.MaxValue - registeredAtUtc)
        {
            throw new InvoiceRuleViolationException("El plazo de verificación de la transferencia supera la fecha admitida.");
        }

        return registeredAtUtc.Add(duration);
    }
}
