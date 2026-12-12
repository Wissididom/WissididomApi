namespace WissididomApi;

public static class DotEnv
{
    /// <summary>
    /// Sets an environment variable for each KEY=VALUE line of the file. Only the first '=' separates key and value,
    /// so values may contain '=' (e.g. OTEL_EXPORTER_OTLP_HEADERS=Authorization=Bearer abc). Blank lines and lines
    /// starting with '#' are skipped.
    /// </summary>
    public static void Load(string filePath = ".env")
    {
        if (!File.Exists(filePath))
            return;
        foreach (var rawLine in File.ReadAllLines(filePath))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            var separator = line.IndexOf('=');
            if (separator <= 0)
                continue;
            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            if (key.Length > 0 && value.Length > 0)
                Environment.SetEnvironmentVariable(key, value);
        }
    }
}
