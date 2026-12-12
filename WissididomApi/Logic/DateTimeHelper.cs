using System.Globalization;

namespace WissididomApi.Logic;

public static class DateTimeHelper
{
    public static CultureInfo ResolveCulture(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return CultureInfo.InvariantCulture;
        try
        {
            return CultureInfo.GetCultureInfo(culture, predefinedOnly: true);
        }
        catch (CultureNotFoundException)
        {
            throw new ArgumentException($"Unknown culture '{culture}'.");
        }
    }

    public static TimeZoneInfo ResolveTimeZone(string? timeZone)
    {
        if (string.IsNullOrWhiteSpace(timeZone))
            return TimeZoneInfo.Utc;
        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var tz))
            return tz;
        throw new ArgumentException($"Unknown time zone '{timeZone}'.");
    }

    /// <summary>
    /// Parses <paramref name="value"/> using the given format (or leniently if none is given).
    /// Values without offset information are interpreted in <paramref name="timeZone"/>.
    /// </summary>
    public static DateTimeOffset Parse(string value, string? format, CultureInfo culture, TimeZoneInfo timeZone)
    {
        value = value.Trim();
        switch (format?.Trim().ToLowerInvariant())
        {
            case "unix":
                if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
                    return ToZone(DateTimeOffset.FromUnixTimeSeconds(seconds), timeZone);
                throw new FormatException($"'{value}' is not a valid unix timestamp (seconds).");
            case "unixms":
                if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var millis))
                    return ToZone(DateTimeOffset.FromUnixTimeMilliseconds(millis), timeZone);
                throw new FormatException($"'{value}' is not a valid unix timestamp (milliseconds).");
        }

        var isIso = string.Equals(format?.Trim(), "iso", StringComparison.OrdinalIgnoreCase);
        var parseCulture = isIso ? CultureInfo.InvariantCulture : culture;
        var styles = DateTimeStyles.AllowWhiteSpaces;
        DateTime parsed;
        bool ok;
        if (string.IsNullOrWhiteSpace(format) || isIso)
            ok = DateTime.TryParse(value, parseCulture, styles | DateTimeStyles.RoundtripKind, out parsed);
        else
            ok = DateTime.TryParseExact(value, format, parseCulture, styles | DateTimeStyles.RoundtripKind, out parsed);
        if (!ok)
            throw new FormatException(string.IsNullOrWhiteSpace(format)
                ? $"Could not parse '{value}' as a date/time."
                : $"Could not parse '{value}' using format '{format}'.");

        // Prefer explicit offsets from the input when present
        if (parsed.Kind != DateTimeKind.Unspecified &&
            DateTimeOffset.TryParse(value, parseCulture, styles, out var withOffset) &&
            (string.IsNullOrWhiteSpace(format) || isIso))
            return withOffset;
        if (parsed.Kind != DateTimeKind.Unspecified && !string.IsNullOrWhiteSpace(format) && !isIso &&
            DateTimeOffset.TryParseExact(value, format, parseCulture, styles, out var exactWithOffset))
            return exactWithOffset;

        var unspecified = DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, timeZone.GetUtcOffset(unspecified));
    }

    public static string Format(DateTimeOffset value, string? format, CultureInfo culture)
    {
        switch (format?.Trim().ToLowerInvariant())
        {
            case null or "" or "iso":
                return value.ToString("o", CultureInfo.InvariantCulture);
            case "unix":
                return value.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            case "unixms":
                return value.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
            default:
                return value.ToString(format, culture);
        }
    }

    public static DateTimeOffset ToZone(DateTimeOffset value, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTime(value, timeZone);
}
