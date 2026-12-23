namespace Beamly.Domain.Ports;

/// <summary>A Wi-Fi adapter as Windows reports it, including whether its driver supports Miracast.</summary>
public sealed record WifiAdapterInfo(string Name, string Vendor, string WirelessDisplay);

/// <summary>The PC details that matter when a receiver does not work: OS build, Wi-Fi adapters and GPUs.</summary>
public sealed record SystemSnapshot(string WindowsVersion, IReadOnlyList<WifiAdapterInfo> WifiAdapters, IReadOnlyList<string> Gpus);

public interface ISystemInfoProvider
{
    Task<SystemSnapshot> CaptureAsync(CancellationToken cancellationToken);
}

/// <summary>Whether the external tool the screen streamer needs is present on this PC.</summary>
public interface IStreamerPrerequisite
{
    bool IsInstalled { get; }
}

/// <summary>Whether the app starts when the user signs in to Windows.</summary>
public interface IStartupRegistration
{
    bool IsEnabled { get; }

    void Enable(string executablePath);

    void Disable();
}
