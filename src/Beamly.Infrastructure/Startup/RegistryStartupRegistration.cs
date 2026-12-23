using Beamly.Domain.Ports;
using Microsoft.Win32;

namespace Beamly.Infrastructure.Startup;

/// <summary>The per-user HKCU "Run" entry that starts the app when the user signs in.</summary>
public sealed class RegistryStartupRegistration(string valueName = "Beamly") : IStartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public bool IsEnabled => RegisteredCommand is not null;

    public string? RegisteredCommand
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(valueName) as string;
        }
    }

    public void Enable(string executablePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        key.SetValue(valueName, $"\"{executablePath}\"");
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }
}
