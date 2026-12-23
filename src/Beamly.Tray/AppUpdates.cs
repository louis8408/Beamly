using Velopack;
using Velopack.Sources;

namespace Beamly.Tray;

/// <summary>Checks GitHub Releases for a newer Beamly and installs it. Does nothing when running from a build folder.</summary>
internal sealed class AppUpdates
{
    private readonly UpdateManager _manager = new(new GithubSource(AppInfo.RepositoryUrl, accessToken: null, prerelease: false));
    private UpdateInfo? _pending;

    public bool IsInstalled => _manager.IsInstalled;

    public string? PendingVersion => _pending?.TargetFullRelease.Version.ToString();

    /// <summary>Returns the new version's number when one was downloaded and is ready to install.</summary>
    public async Task<string?> CheckAndDownloadAsync()
    {
        if (!_manager.IsInstalled)
        {
            return null;
        }

        var update = await _manager.CheckForUpdatesAsync();
        if (update is null)
        {
            return null;
        }

        await _manager.DownloadUpdatesAsync(update);
        _pending = update;
        return PendingVersion;
    }

    public void InstallAndRestart()
    {
        if (_pending is not null)
        {
            _manager.ApplyUpdatesAndRestart(_pending);
        }
    }
}
