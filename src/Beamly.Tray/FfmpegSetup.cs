using System.Diagnostics;
using Beamly.Domain.Ports;

namespace Beamly.Tray;

/// <summary>Offers to install ffmpeg with winget when it is missing. It is not bundled because of its GPL licence.</summary>
internal sealed class FfmpegSetup(IStreamerPrerequisite ffmpeg)
{
    public async Task<bool> EnsureInstalledAsync()
    {
        if (ffmpeg.IsInstalled)
        {
            return true;
        }

        var answer = MessageBox.Show(
            "Beamly uses the free ffmpeg tool to encode the screen, and it isn't installed yet.\n\n"
            + "Install it now with Windows Package Manager (winget)? This takes a minute.",
            "Beamly needs ffmpeg",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            return false;
        }

        try
        {
            using var winget = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe"),
                "install --id Gyan.FFmpeg --exact --accept-source-agreements --accept-package-agreements")
            {
                UseShellExecute = true, // visible console so the user sees progress
            });
            if (winget is not null)
            {
                await winget.WaitForExitAsync();
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(
                "winget isn't available on this PC. Install ffmpeg from https://ffmpeg.org and add it to PATH, then try again.",
                "Beamly",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        return ffmpeg.IsInstalled;
    }
}
