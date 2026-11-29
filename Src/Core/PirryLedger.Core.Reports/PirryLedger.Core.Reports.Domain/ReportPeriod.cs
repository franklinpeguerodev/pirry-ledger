namespace PirryLedger.Core.Reports.Domain;

public sealed record ReportPeriod(DateOnly From, DateOnly To)
{
    public DateOnly GetExclusiveEnd()
    {
        if (From > To || To == DateOnly.MaxValue)
            throw new ArgumentException("El rango de fechas es inválido.");
        return To.AddDays(1);
    }
}
