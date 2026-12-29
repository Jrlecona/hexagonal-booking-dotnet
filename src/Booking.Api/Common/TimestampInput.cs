using System.Globalization;
using System.Text.RegularExpressions;

namespace Booking.Api.Common;

public static partial class TimestampInput
{
    public static bool TryParse(string? input, out DateTimeOffset value)
    {
        value = default;
        return input is not null && ExplicitOffsetPattern().IsMatch(input)
            && DateTimeOffset.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out value);
    }

    public static bool TryParseRange(string? start, string? end, bool required,
        out DateTimeOffset? from, out DateTimeOffset? to)
    {
        from = null;
        to = null;
        if (!required && start is null && end is null)
        {
            return true;
        }

        if (!TryParse(start, out DateTimeOffset parsedStart) || !TryParse(end, out DateTimeOffset parsedEnd))
        {
            return false;
        }

        from = parsedStart;
        to = parsedEnd;
        return true;
    }

    [GeneratedRegex(@"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitOffsetPattern();
}
