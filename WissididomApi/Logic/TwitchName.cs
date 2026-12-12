using System.Text.RegularExpressions;

namespace WissididomApi.Logic;

public static partial class TwitchName
{
    /// <summary>Trims whitespace and a leading '@', as chat bots often pass "@user".</summary>
    public static string? Normalize(string? login)
    {
        var trimmed = login?.Trim();
        return trimmed is not null && trimmed.StartsWith('@') ? trimmed[1..] : trimmed;
    }

    public static bool IsValidLogin(string? login) => login is not null && LoginRegex().IsMatch(login);

    public static bool IsValidId(string? id) => id is not null && IdRegex().IsMatch(id);

    [GeneratedRegex("^[A-Za-z0-9_]{1,25}$")]
    private static partial Regex LoginRegex();

    [GeneratedRegex("^[0-9]{1,20}$")]
    private static partial Regex IdRegex();
}
