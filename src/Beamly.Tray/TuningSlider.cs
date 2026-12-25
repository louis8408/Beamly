using System.Globalization;

namespace Beamly.Tray;

/// <summary>
/// A slider for one tuning value: the minimum and maximum at its ends and the current value (with its unit) beside it.
/// Works with the mouse, the arrow keys and Page Up/Down.
/// </summary>
internal sealed class TuningSlider : UserControl
{
    private readonly TrackBar _track;
    private readonly Label _value = new() { AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold) };
    private readonly decimal _scale;
    private readonly int _decimals;
    private readonly string _unit;

    public TuningSlider(decimal min, decimal max, decimal step, int decimals, string unit)
    {
        _decimals = decimals;
        _unit = unit;
        _scale = 1 / step; // the TrackBar works in whole steps
        _track = new TrackBar
        {
            Minimum = (int)(min * _scale),
            Maximum = (int)(max * _scale),
            SmallChange = 1,
            LargeChange = Math.Max(1, (int)((max - min) * _scale / 10)),
            TickStyle = TickStyle.None,
            AutoSize = false,
            Height = 28,
            Width = 190,
            Margin = Padding.Empty,
        };
        _track.ValueChanged += (_, _) => ShowValue();

        var minLabel = new Label { Text = Format(min), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };
        var maxLabel = new Label { Text = Format(max), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty, Dock = DockStyle.Fill };
        row.Controls.Add(minLabel);
        row.Controls.Add(_track);
        row.Controls.Add(maxLabel);
        row.Controls.Add(_value);
        _value.Margin = new Padding(12, 0, 0, 0);
        _value.MinimumSize = new Size(70, 0);

        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = new Padding(0, 2, 0, 2);
        Controls.Add(row);
        ShowValue();
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public decimal Value
    {
        get => _track.Value / _scale;
        set => _track.Value = Math.Clamp((int)Math.Round(value * _scale), _track.Minimum, _track.Maximum);
    }

    private string Format(decimal value) => value.ToString(_decimals == 0 ? "0" : "0.0", CultureInfo.CurrentCulture);

    private void ShowValue() => _value.Text = $"{Format(Value)} {_unit}".TrimEnd();
}
