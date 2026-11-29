namespace PirryLedger.Business.Domain.Rules;

public static class UtcTime
{
    public static void Ensure(DateTime now)
    {
        if (now.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("La fecha debe estar en UTC.", nameof(now));
        }
    }
}
