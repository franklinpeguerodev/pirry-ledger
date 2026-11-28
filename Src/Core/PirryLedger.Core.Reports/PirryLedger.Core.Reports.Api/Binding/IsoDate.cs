using System.Globalization;

namespace PirryLedger.Core.Reports.Api.Binding;

public readonly record struct IsoDate
{
    private IsoDate(DateOnly value) => Value = value;

    public DateOnly Value { get; }

    public static bool TryParse(string? text, out IsoDate date)
    {
        var valid = DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var value);
        date = valid ? new IsoDate(value) : default;
        return valid;
    }
}
