using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Business.Domain.Rules;

public sealed class BusinessDayCalendar(TimeZoneInfo zone, TimeOnly cutoff)
{
    public DateOnly DateAt(DateTime utcNow)
    {
        EnsureUtc(utcNow);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone));
    }

    public DateTime IssueDeadline(DateOnly businessDate) =>
        LocalTimeBoundary.ToUtc(businessDate.AddDays(1), cutoff, zone);

    public static void EnsureUtc(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("La fecha debe estar en UTC.", "now");
        }
    }
}
