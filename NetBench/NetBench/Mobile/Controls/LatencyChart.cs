using NetBench.Features.Report.Domain;
using NetBench.Localization;
using NetBench.Mobile.Theme;
using Plumix.Painting;
using Plumix.Rendering;
using Plumix.UI;
using Plumix.Widgets;
using Path = Plumix.UI.Path;

namespace NetBench.Mobile.Controls;

/// <summary>
/// Задержка P95 по ходу прогона: ось от нуля с круглыми делениями, ось времени на всю длительность и серая линия
/// эталона под основной. Расчёты шкал — общий с desktop <see cref="ChartScale"/>.
/// </summary>
public sealed class LatencyChart(
    IReadOnlyList<ChartPoint> points,
    double span,
    string semanticsLabel,
    string secondsUnit,
    IReadOnlyList<ChartPoint>? reference = null,
    double height = 156) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        // Подписи осей растут вместе с шрифтом системы, но не больше чем вполовину: график — не текст.
        var scale = Math.Min(MediaQuery.TextScalerOf(context).Scale(1), 1.5);

        return new Semantics(
            image: true,
            label: semanticsLabel,
            child: new CustomPaint(
                painter: new LatencyChartPainter(points, reference ?? [], span, secondsUnit, palette, scale),
                size: new Size(double.PositiveInfinity, height)));
    }
}

internal sealed class LatencyChartPainter(
    IReadOnlyList<ChartPoint> points,
    IReadOnlyList<ChartPoint> reference,
    double span,
    string secondsUnit,
    NetBenchPalette palette,
    double labelScale) : CustomPainter
{
    private const double PadTop = 10;
    private const double PadRight = 2;

    private readonly IReadOnlyList<ChartPoint> _points = points;
    private readonly IReadOnlyList<ChartPoint> _reference = reference;
    private readonly double _span = span;
    private readonly NetBenchPalette _palette = palette;
    private readonly double _labelScale = labelScale;

    public override void Paint(Canvas canvas, Size size)
    {
        double maxX = _span, maxY = 0;
        foreach (var point in _points.Concat(_reference))
        {
            maxX = Math.Max(maxX, point.X);
            if (point.Y > maxY)
                maxY = point.Y;
        }

        if (maxX <= 0 || size.Width <= 0)
            return;

        var culture = DisplayCulture.Current;
        var (top, step) = ChartScale.Values(maxY, 3);
        // Нет ни одного значения — только ноль: верх шкалы был бы выдуман.
        var ticksTop = maxY > 0 ? top + step * 1e-6 : 0;
        var labels = new List<(double Value, TextPainter Text)>();
        for (var i = 0; i * step <= ticksTop; i++)
            labels.Add((i * step, Label(ChartScale.ValueLabel(i * step, step, culture))));

        var left = labels.Max(label => label.Text.Width) + 8;
        var bottom = size.Height - labels[0].Text.Height - 6;
        var plot = Rect.FromLTWH(left, PadTop, size.Width - left - PadRight, bottom - PadTop);
        if (plot.Width <= 0 || plot.Height <= 0)
            return;

        foreach (var (value, text) in labels)
        {
            // Линия в один пиксель чёткая, только если проходит через его середину.
            var y = Math.Round(plot.Bottom - value / top * plot.Height) + 0.5;
            canvas.DrawLine(
                new Offset(plot.Left, y),
                new Offset(plot.Right, y),
                new Paint { Color = value == 0 ? _palette.Border : _palette.GridLine, StrokeWidth = 1 });
            text.Paint(canvas, new Offset(plot.Left - 8 - text.Width, y - text.Height / 2));
            text.Dispose();
        }

        DrawTimeAxis(canvas, plot, maxX);

        DrawLine(canvas, _reference, plot, maxX, top, _palette.Reference, 1.5);
        DrawLine(canvas, _points, plot, maxX, top, _palette.Data, 2);
    }

    private void DrawTimeAxis(Canvas canvas, Rect plot, double maxX)
    {
        var culture = DisplayCulture.Current;
        var step = ChartScale.TimeStep(maxX, 3);
        for (var i = 0; i * step <= maxX; i++)
        {
            using var text = Label(ChartScale.TimeLabel(i * step, maxX, secondsUnit, culture));
            var center = plot.Left + i * step / maxX * plot.Width;
            var x = Math.Clamp(center - text.Width / 2, plot.Left, Math.Max(plot.Left, plot.Right - text.Width));
            text.Paint(canvas, new Offset(x, plot.Bottom + 6));
        }
    }

    private static void DrawLine(
        Canvas canvas, IReadOnlyList<ChartPoint> source, Rect plot, double maxX, double top, Color color, double thickness)
    {
        var points = ChartScale.Thin(source, maxX, (int)plot.Width);
        var path = new Path();
        for (var i = 0; i < points.Count; i++)
        {
            if (points[i].IsGap)
                continue;

            var startsHere = i == 0 || points[i - 1].IsGap;
            var endsHere = i == points.Count - 1 || points[i + 1].IsGap;
            var x = plot.Left + points[i].X / maxX * plot.Width;
            var y = plot.Bottom - points[i].Y / top * plot.Height;

            // Одинокий ответ между разрывами линией не нарисовать — ставим точку.
            if (startsHere && endsHere)
                canvas.DrawCircle(new Offset(x, y), thickness, new Paint { Color = color });
            else if (startsHere)
                path.MoveTo(x, y);
            else
                path.LineTo(x, y);
        }

        canvas.DrawPath(path, new Paint
        {
            Color = color,
            Style = PaintingStyle.Stroke,
            StrokeWidth = thickness,
            StrokeCap = StrokeCap.Round,
            StrokeJoin = StrokeJoin.Round,
        });
    }

    private TextPainter Label(string text)
    {
        var painter = new TextPainter(
            new TextSpan(text, style: NetBenchText.Number(13 * _labelScale, _palette.TextMid)),
            textDirection: TextDirection.Ltr);
        painter.Layout();
        return painter;
    }

    public override bool ShouldRepaint(CustomPainter oldDelegate) =>
        oldDelegate is not LatencyChartPainter old
        || !ReferenceEquals(old._points, _points)
        || !ReferenceEquals(old._reference, _reference)
        || old._span != _span
        || old._labelScale != _labelScale
        || old._palette != _palette;
}

/// <summary>Подпись линии графика: цвет и имя.</summary>
public sealed class ChartLegend(string current, string? reference) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        Widget Item(Color color, string text) => new Row(
            mainAxisSize: MainAxisSize.Min,
            spacing: 6,
            children:
            [
                new Container(width: 12, height: 2, color: color),
                new Text(text, style: NetBenchText.Ui(14, palette.TextMid)),
            ]);

        return new Wrap(
            spacing: 14,
            runSpacing: 4,
            children: reference is null
                ? [Item(palette.Data, current)]
                : [Item(palette.Data, current), Item(palette.Reference, reference)]);
    }
}
