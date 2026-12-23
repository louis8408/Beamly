using System.Diagnostics;
using System.Globalization;
using System.Management;
using Beamly.Domain.Ports;
using Microsoft.Win32;

namespace Beamly.Infrastructure.Diagnostics;

/// <summary>Reads the Windows release, Wi-Fi adapters (via netsh) and graphics cards (via WMI).</summary>
public sealed class WindowsSystemInfoProvider : ISystemInfoProvider
{
    public async Task<SystemSnapshot> CaptureAsync(CancellationToken cancellationToken)
    {
        var adapters = NetshDriversParser.Parse(await RunNetshAsync(cancellationToken));
        return new SystemSnapshot(ReadWindowsVersion(), adapters, ReadGpus());
    }

    internal static string DescribeWindows(int build, string displayVersion, int revision) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Windows {(build >= 22000 ? 11 : 10)} {displayVersion} (build {build}.{revision})");

    private static string ReadWindowsVersion()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var build = int.TryParse(key?.GetValue("CurrentBuildNumber") as string, CultureInfo.InvariantCulture, out var b)
            ? b
            : Environment.OSVersion.Version.Build;
        var display = key?.GetValue("DisplayVersion") as string ?? "?";
        var revision = key?.GetValue("UBR") is int ubr ? ubr : 0;
        return DescribeWindows(build, display, revision);
    }

    private static List<string> ReadGpus()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
            using var results = searcher.Get();
            return results.Cast<ManagementBaseObject>()
                .Select(gpu => gpu["Name"] as string)
                .OfType<string>()
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
        catch (ManagementException)
        {
            return [];
        }
    }

    private static async Task<string> RunNetshAsync(CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), "wlan show drivers")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        try
        {
            using var netsh = Process.Start(start);
            if (netsh is null)
            {
                return string.Empty;
            }

            var output = await netsh.StandardOutput.ReadToEndAsync(cancellationToken);
            await netsh.WaitForExitAsync(cancellationToken);
            return output;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return string.Empty;
        }
    }
}

/// <summary>Parses `netsh wlan show drivers` (English output); unknown labels are ignored.</summary>
internal static class NetshDriversParser
{
    public static IReadOnlyList<WifiAdapterInfo> Parse(string output)
    {
        var adapters = new List<WifiAdapterInfo>();
        string? name = null, vendor = null, display = null;

        void Flush()
        {
            if (name is not null)
            {
                adapters.Add(new WifiAdapterInfo(name, vendor ?? "?", display ?? "unknown"));
            }

            name = vendor = display = null;
        }

        foreach (var raw in output.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("Interface name", StringComparison.OrdinalIgnoreCase))
            {
                Flush();
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            var label = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            switch (label)
            {
                case "Driver":
                    name = value;
                    break;
                case "Vendor":
                    vendor = value;
                    break;
                case "Wireless Display Supported":
                    display = value;
                    break;
                default:
                    break;
            }
        }

        Flush();
        return adapters;
    }
}
