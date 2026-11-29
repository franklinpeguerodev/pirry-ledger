using PirryLedger.Business.Domain.Entities;
using PirryLedger.Business.Domain.Rules;
using PirryLedger.Core.Contracts.Time;

namespace PirryLedger.Business.Application;

public sealed class BusinessDayCalendar(TimeZoneInfo zone, TimeOnly cutoff)
{
    public BusinessDay OpenDay(Guid branchId, DateTime nowUtc)
    {
        UtcTime.Ensure(nowUtc);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone));
        var deadline = LocalTimeBoundary.ToUtc(date.AddDays(1), cutoff, zone);
        return BusinessDay.Open(branchId, nowUtc, date, deadline);
    }
}
