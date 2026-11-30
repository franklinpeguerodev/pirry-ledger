namespace PirryLedger.Business.Application;

public sealed class TransferVerificationWindow(TimeSpan duration)
{
    public DateTime DeadlineFor(DateTime registeredAtUtc) => registeredAtUtc.Add(duration);
}
