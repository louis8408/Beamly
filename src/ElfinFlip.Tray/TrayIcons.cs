using System.Drawing.Drawing2D;
using ElfinFlip.Application.Casting;

namespace ElfinFlip.Tray;

/// <summary>A small projector glyph whose lens colour shows the cast state.</summary>
internal sealed class TrayIcons : IDisposable
{
    private readonly Dictionary<CastState, Icon> _icons = new()
    {
        [CastState.Idle] = Draw(Color.FromArgb(150, 150, 150)),
        [CastState.Connecting] = Draw(Color.FromArgb(240, 170, 20)),
        [CastState.Casting] = Draw(Color.FromArgb(40, 180, 90)),
        [CastState.Stopping] = Draw(Color.FromArgb(240, 170, 20)),
    };

    public Icon For(CastState state) => _icons[state];

    public void Dispose()
    {
        foreach (var icon in _icons.Values)
        {
            icon.Dispose();
        }
    }

    private static Icon Draw(Color lens)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var body = new SolidBrush(Color.FromArgb(235, 235, 235));
            using var outline = new Pen(Color.FromArgb(60, 60, 60), 2);
            using var lensBrush = new SolidBrush(lens);
            g.FillRectangle(body, 3, 9, 26, 15);
            g.DrawRectangle(outline, 3, 9, 26, 15);
            g.FillEllipse(lensBrush, 16, 10, 12, 12);
            g.DrawEllipse(outline, 16, 10, 12, 12);
            g.FillRectangle(lensBrush, 6, 13, 7, 3);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone(); // owns its own copy, so the native handle can be released
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
        }
    }
}

internal static partial class NativeMethods
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    internal static partial bool DestroyIcon(IntPtr handle);
}
