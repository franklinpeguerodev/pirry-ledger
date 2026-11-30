using PirryLedger.Business.Application;

namespace PirryLedger.Business.Tests;

internal static class CalendarioDePrueba
{
    public static TimeZoneInfo Zona { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Santo_Domingo");
    public static BusinessDayCalendar Predeterminado { get; } = new(Zona, new TimeOnly(16, 0));
}
