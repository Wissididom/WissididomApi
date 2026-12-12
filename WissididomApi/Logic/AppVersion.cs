using System.Reflection;

namespace WissididomApi.Logic;

/// <summary>
/// The API's version, set at build time with -p:Version (release builds use the version tag, otherwise 1.0.0).
/// </summary>
public static class AppVersion
{
    private static readonly Assembly Assembly = typeof(AppVersion).Assembly;

    /// <summary>The assembly version, e.g. 1.2.3.0. Used in the User-Agent and in telemetry.</summary>
    public static string Version { get; } = Assembly.GetName().Version?.ToString() ?? "unknown";

    /// <summary>A table of the assembly, file and product version, as returned by /api/info.</summary>
    public static string Describe()
    {
        var fileVersion = Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
        var productVersion = Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return
            $"{"Assembly",-20} {"Assemblyversion",-20} {"Fileversion",-20} {"Productversion",-20}\n" +
            $"{Assembly.GetName().Name,-20} {Version,-20} {fileVersion,-20} {productVersion,-20}";
    }
}
