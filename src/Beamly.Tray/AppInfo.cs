using System.Reflection;

namespace Beamly.Tray;

internal static class AppInfo
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S1075", Justification = "The project's public home; also where updates come from.")]
    public const string RepositoryUrl = "https://github.com/louis8408/Beamly";

    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "dev";

    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Beamly");
}
