using System.Drawing.Drawing2D;
using System.Globalization;
using Beamly.Application.Diagnostics;

namespace Beamly.Tray;

/// <summary>
/// A small line chart of one <see cref="MetricSeries"/> over the cast. Values worth a look get a red dot;
/// hovering shows the time and value of the nearest point.
/// </summary>
internal sealed class MetricChart : Control
{
    private const int TitleHeight = 18;
    private static readonly Color Line = Color.FromArgb(0, 120, 212);
    private static readonly Color Warn = Color.FromArgb(209, 52, 56);
    private readonly MetricSeries _series;
    private readonly ToolTip _tip = new() { InitialDelay = 100, ReshowDelay = 50 };
    private int _hovered = -1;

    public MetricChart(MetricSeries series)
    {
        _series = series;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Size = new Size(222, 92);
        Margin = new Padding(0, 0, 8, 8);
        Font = SystemFonts.MessageBoxFont!;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(SystemColors.Window);

        var points = _series.Points;
        var unit = string.IsNullOrEmpty(_series.Unit) ? string.Empty : " " + _series.Unit;
        var latest = points.Count == 0 ? string.Empty : $": {Format(points[^1].Value)}{unit}";
        using var bold = new Font(Font, FontStyle.Bold);
        var title = _series.Name + latest;
        TextRenderer.DrawText(g, title, bold, new Point(2, 1), SystemColors.ControlText);
        var titleWidth = TextRenderer.MeasureText(title, bold).Width;

        var plot = PlotArea();
        using var border = new Pen(SystemColors.ControlLight);
        g.DrawRectangle(border, plot);
        if (points.Count == 0)
        {
            TextRenderer.DrawText(g, "No data yet", Font, plot, SystemColors.GrayText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var top = AxisTop(points);
        var max = "max " + Format(points.Max(p => p.Value));
        if (titleWidth + TextRenderer.MeasureText(max, Font).Width + 8 < Width)
        {
            TextRenderer.DrawText(g, max, Font, new Rectangle(0, 1, Width - 2, TitleHeight), SystemColors.GrayText, TextFormatFlags.Right);
        }
        var spots = points.Select((p, i) => Spot(plot, points, i, top)).ToArray();
        if (spots.Length > 1)
        {
            using var pen = new Pen(Line, 1.5f);
            g.DrawLines(pen, spots);
        }

        using var warn = new SolidBrush(Warn);
        using var dot = new SolidBrush(Line);
        for (var i = 0; i < spots.Length; i++)
        {
            var flagged = _series.IsWorthALook(points[i].Value);
            if (flagged || spots.Length == 1 || i == _hovered)
            {
                var size = flagged ? 6 : 5;
                g.FillEllipse(flagged ? warn : dot, spots[i].X - (size / 2f), spots[i].Y - (size / 2f), size, size);
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var points = _series.Points;
        if (points.Count == 0)
        {
            return;
        }

        var plot = PlotArea();
        var top = AxisTop(points);
        var nearest = Enumerable.Range(0, points.Count).MinBy(i => Math.Abs(Spot(plot, points, i, top).X - e.X));
        if (nearest == _hovered)
        {
            return;
        }

        _hovered = nearest;
        var unit = string.IsNullOrEmpty(_series.Unit) ? string.Empty : " " + _series.Unit;
        _tip.Show($"{points[nearest].At:HH:mm:ss}  {Format(points[nearest].Value)}{unit}", this, e.X + 12, e.Y - 20, 3000);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = -1;
        _tip.Hide(this);
        Invalidate();
    }

    private static string Format(double value) =>
        value.ToString(Math.Abs(value) >= 100 || Math.Abs(value - Math.Round(value)) < 0.05 ? "F0" : "F1", CultureInfo.CurrentCulture);

    /// <summary>The top of the y axis: a little above the highest value, and at least the series' minimum so normal wobble looks flat.</summary>
    private double AxisTop(IReadOnlyList<MetricPoint> points) => Math.Max(_series.MinimumAxisTop, points.Max(p => p.Value) * 1.15);

    private static PointF Spot(Rectangle plot, IReadOnlyList<MetricPoint> points, int index, double top)
    {
        var span = (points[^1].At - points[0].At).TotalSeconds;
        var x = span <= 0 ? plot.Left + (plot.Width / 2f) : plot.Left + (float)((points[index].At - points[0].At).TotalSeconds / span * plot.Width);
        var y = plot.Bottom - (float)(points[index].Value / top * plot.Height);
        return new PointF(x, y);
    }

    private Rectangle PlotArea() => new(1, TitleHeight + 2, Width - 3, Height - TitleHeight - 4);
}
