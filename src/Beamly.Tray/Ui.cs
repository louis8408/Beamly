namespace Beamly.Tray;

/// <summary>Small helpers so Beamly's windows look alike without a designer.</summary>
internal static class Ui
{
    public const int TextWidth = 460;

    public static void StyleDialog(Form form, string title)
    {
        form.Text = title;
        form.Font = SystemFonts.MessageBoxFont;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.MaximizeBox = false;
        form.MinimizeBox = false;
        form.ShowInTaskbar = true;
        form.TopMost = true; // a tray app has no main window, so dialogs otherwise open behind whatever is in front
        form.StartPosition = FormStartPosition.CenterScreen;
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.AutoSize = true;
        form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        form.Padding = new Padding(16);
        form.Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
    }

    public static Label Heading(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(TextWidth, 0),
        Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, SystemFonts.MessageBoxFont.Size * 1.35f, FontStyle.Bold),
        Margin = new Padding(0, 0, 0, 8),
    };

    public static Label Text(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(TextWidth, 0),
        Margin = new Padding(0, 0, 0, 8),
    };

    public static FlowLayoutPanel Row(FlowDirection direction, params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            FlowDirection = direction,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = Padding.Empty,
        };
        row.Controls.AddRange(controls);
        return row;
    }

    /// <summary>Stacks <paramref name="controls"/> top to bottom in <paramref name="form"/>.</summary>
    public static void Layout(Form form, params Control[] controls)
    {
        var table = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            MinimumSize = new Size(TextWidth, 0),
        };
        foreach (var control in controls)
        {
            table.Controls.Add(control);
        }

        form.Controls.Add(table);
    }
}
