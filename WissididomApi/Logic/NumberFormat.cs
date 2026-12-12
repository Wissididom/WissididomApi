using System.Globalization;

namespace WissididomApi.Logic;

public static class NumberFormat
{
    /// <summary>
    /// Formats a result for chat: up to <paramref name="decimals"/> decimals, but small values keep
    /// three significant digits instead of rounding to 0.
    /// </summary>
    public static string Format(double value, int decimals = 2)
    {
        if (!double.IsFinite(value))
            throw new ArgumentException("The result is not a finite number.");
        var abs = Math.Abs(value);
        if (abs is > 0 and < 1)
        {
            var digits = Math.Clamp(2 - (int)Math.Floor(Math.Log10(abs)), decimals, 15);
            value = Math.Round(value, digits);
        }
        else if (abs < 1e15)
        {
            value = Math.Round(value, decimals);
        }
        var text = value.ToString("0.###############", CultureInfo.InvariantCulture);
        return text == "-0" ? "0" : text;
    }
}
