namespace WissididomApi.JsonModels.Api;

public class WeekdayRequest
{
    /// <summary>The date to get the weekday of. If omitted, the current date is used.</summary>
    public string? Date { get; init; }

    /// <summary>
    /// Format of <see cref="Date"/>. Either a .NET format string or one of "iso", "unix", "unixms".
    /// If omitted, the date is parsed leniently.
    /// </summary>
    public string? Format { get; init; }

    /// <summary>Culture used for parsing and for the weekday name (e.g. "de-DE"). Defaults to the invariant culture (English).</summary>
    public string? Culture { get; init; }

    /// <summary>Time zone (IANA or Windows id) used to determine the current date or to interpret the given date. Defaults to UTC.</summary>
    public string? TimeZone { get; init; }
}
