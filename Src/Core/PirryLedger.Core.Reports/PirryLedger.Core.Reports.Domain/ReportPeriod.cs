using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Core.Reports.Domain;

public sealed record ReportPeriod(DateOnly From, DateOnly To)
{
    public (DateTime FromUtc, DateTime UntilUtc) ToUtc(TimeZoneInfo zone)
    {
        if (From > To || To == DateOnly.MaxValue)
            throw new ArgumentException("El rango de fechas es inválido.");
        return (LocalTimeBoundary.ToUtc(From, TimeOnly.MinValue, zone),
            LocalTimeBoundary.ToUtc(To.AddDays(1), TimeOnly.MinValue, zone));
    }
}
