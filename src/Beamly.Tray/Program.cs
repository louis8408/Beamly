namespace Beamly.Tray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var singleInstance = new Mutex(initiallyOwned: true, @"Local\Beamly.Tray", out var isFirst);
        if (!isFirst)
        {
            return; // already running in the tray
        }

        ApplicationConfiguration.Initialize();
        using var context = new TrayApplicationContext();
        System.Windows.Forms.Application.Run(context);
    }
}
