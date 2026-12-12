using System.ComponentModel.DataAnnotations;

namespace WissididomApi.JsonModels.Api;

public class DateTimeConvertRequest
{
    /// <summary>The date/time value to convert.</summary>
    [Required]
    public string? Value { get; init; }

    /// <summary>
    /// Format of <see cref="Value"/>. Either a .NET format string (e.g. "dd.MM.yyyy HH:mm"),
    /// or one of the special values "iso", "unix" (seconds) or "unixms" (milliseconds).
    /// If omitted, the value is parsed leniently.
    /// </summary>
    public string? From { get; init; }

    /// <summary>
    /// Output format. Either a .NET format string or one of "iso", "unix", "unixms".
    /// Defaults to "iso".
    /// </summary>
    public string? To { get; init; }

    /// <summary>Culture used for parsing and formatting (e.g. "de-DE"). Defaults to the invariant culture.</summary>
    public string? Culture { get; init; }

    /// <summary>Time zone (IANA or Windows id) assumed for input values without an offset. Defaults to UTC.</summary>
    public string? FromTimeZone { get; init; }

    /// <summary>Time zone (IANA or Windows id) the result is converted to. Defaults to <see cref="FromTimeZone"/>.</summary>
    public string? ToTimeZone { get; init; }
}
