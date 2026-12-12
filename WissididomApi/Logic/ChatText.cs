using System.Text;

namespace WissididomApi.Logic;

public static class ChatText
{
    /// <summary>Twitch rejects chat messages longer than 500 characters.</summary>
    public const int TwitchMessageLimit = 500;

    /// <summary>Collapses whitespace and removes control characters, so third-party text stays on one line.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var builder = new StringBuilder(text.Length);
        var lastWasSpace = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (!lastWasSpace && builder.Length > 0)
                    builder.Append(' ');
                lastWasSpace = true;
            }
            else
            {
                builder.Append(c);
                lastWasSpace = false;
            }
        }
        return builder.ToString().TrimEnd();
    }

    /// <summary>Shortens text to at most <paramref name="maxLength"/> characters, cutting at a word boundary.</summary>
    public static string Truncate(string text, int maxLength)
    {
        if (text.Length <= maxLength)
            return text;
        var cut = text[..Math.Max(0, maxLength - 1)];
        var lastSpace = cut.LastIndexOf(' ');
        if (lastSpace > maxLength / 2)
            cut = cut[..lastSpace];
        return cut.TrimEnd(' ', ',', ';', ':', '.') + "…";
    }
}
