using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using NetBench.Features.Report.Domain;
using NetBench.Localization;

namespace NetBench.Desktop.Controls;

/// <summary>
/// График значения во времени: ось значений от нуля с круглыми делениями, ось времени на всю
/// длительность прогона (незаполненная часть — ещё не прошедшее время), подсказка под курсором.
/// </summary>
public class LineChart : Control
{
    private const double FontSize = 12;
    private const double MinGutter = 52;
    private const double PadTop = 8;
    private const double PadRight = 10;
    private const double SnapDistance = 24;

    public static readonly StyledProperty<ObservableCollection<ChartPoint>?> PointsProperty =
        AvaloniaProperty.Register<LineChart, ObservableCollection<ChartPoint>?>(nameof(Points));

    /// <summary>Длина оси времени, секунды. Если точки ушли дальше, ось растягивается до них.</summary>
    public static readonly StyledProperty<double> SpanProperty =
        AvaloniaProperty.Register<LineChart, double>(nameof(Span));

    /// <summary>Единица значения в подсказке.</summary>
    public static readonly StyledProperty<string?> UnitProperty =
        AvaloniaProperty.Register<LineChart, string?>(nameof(Unit));

    /// <summary>Подписи времени; у верхнего из двух графиков с общей осью их можно убрать.</summary>
    public static readonly StyledProperty<bool> ShowTimeLabelsProperty =
        AvaloniaProperty.Register<LineChart, bool>(nameof(ShowTimeLabels), true);

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> GridBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(GridBrush));

    public static readonly StyledProperty<IBrush?> AxisBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(AxisBrush));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(LabelBrush));

    public static readonly StyledProperty<IBrush?> TextBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(TextBrush));

    /// <summary>Фон под графиком — кольцо вокруг точек и подложка подсказки.</summary>
    public static readonly StyledProperty<IBrush?> SurfaceBrushProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(SurfaceBrush));

    /// <summary>Вторая линия — прогон, с которым сравнивают: тоньше и под основной.</summary>
    public static readonly StyledProperty<ObservableCollection<ChartPoint>?> ReferenceProperty =
        AvaloniaProperty.Register<LineChart, ObservableCollection<ChartPoint>?>(nameof(Reference));

    /// <summary>Как назвать вторую линию в подсказке.</summary>
    public static readonly StyledProperty<string?> ReferenceNameProperty =
        AvaloniaProperty.Register<LineChart, string?>(nameof(ReferenceName));

    public static readonly StyledProperty<IBrush?> ReferenceStrokeProperty =
        AvaloniaProperty.Register<LineChart, IBrush?>(nameof(ReferenceStroke));

    private double? _pointerX;

    static LineChart()
    {
        AffectsRender<LineChart>(SpanProperty, UnitProperty, ShowTimeLabelsProperty, StrokeProperty, GridBrushProperty,
            AxisBrushProperty, LabelBrushProperty, TextBrushProperty, SurfaceBrushProperty,
            ReferenceProperty, ReferenceNameProperty, ReferenceStrokeProperty);
        PointsProperty.Changed.AddClassHandler<LineChart>((c, e) =>
        {
            if (e.OldValue is ObservableCollection<ChartPoint> old)
                old.CollectionChanged -= c.OnCollectionChanged;
            if (e.NewValue is ObservableCollection<ChartPoint> next)
                next.CollectionChanged += c.OnCollectionChanged;
            c.InvalidateVisual();
        });
    }

    public ObservableCollection<ChartPoint>? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public double Span
    {
        get => GetValue(SpanProperty);
        set => SetValue(SpanProperty, value);
    }

    public string? Unit
    {
        get => GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public bool ShowTimeLabels
    {
        get => GetValue(ShowTimeLabelsProperty);
        set => SetValue(ShowTimeLabelsProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public IBrush? GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public IBrush? AxisBrush
    {
        get => GetValue(AxisBrushProperty);
        set => SetValue(AxisBrushProperty, value);
    }

    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    public IBrush? TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush? SurfaceBrush
    {
        get => GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    public ObservableCollection<ChartPoint>? Reference
    {
        get => GetValue(ReferenceProperty);
        set => SetValue(ReferenceProperty, value);
    }

    public string? ReferenceName
    {
        get => GetValue(ReferenceNameProperty);
        set => SetValue(ReferenceNameProperty, value);
    }

    public IBrush? ReferenceStroke
    {
        get => GetValue(ReferenceStrokeProperty);
        set => SetValue(ReferenceStrokeProperty, value);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointerX = e.GetPosition(this).X;
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointerX = null;
        InvalidateVisual();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new LineChartAutomationPeer(this);

    public override void Render(DrawingContext ctx)
    {
        // Прозрачная заливка: без неё курсор «проваливался» бы между линиями.
        ctx.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var points = Points ?? [];
        var reference = Reference ?? [];
        double maxX = Span, maxY = 0;
        foreach (var point in points.Concat(reference))
        {
            maxX = Math.Max(maxX, point.X);
            if (point.Y > maxY)
                maxY = point.Y;
        }

        if (maxX <= 0)
            return;

        var plotHeight = Bounds.Height - PadTop - (ShowTimeLabels ? 24 : 8);
        var (top, step) = ChartScale.Values(maxY, plotHeight < 120 ? 3 : 4);
        var labels = new List<(double Value, FormattedText Text)>();
        // Нет ни одного значения (сервер не ответил) — только ноль: верх шкалы был бы выдуман.
        var ticksTop = maxY > 0 ? top + step * 1e-6 : 0;
        for (var i = 0; i * step <= ticksTop; i++)
            labels.Add((i * step, Label(ChartScale.ValueLabel(i * step, step, CultureInfo.CurrentCulture), LabelBrush)));

        var left = Math.Max(MinGutter, labels.Max(l => l.Text.Width) + 8);
        var plot = new Rect(left, PadTop, Bounds.Width - left - PadRight, plotHeight);
        if (plot.Width <= 0 || plot.Height <= 0)
            return;

        Point Map(ChartPoint p) => new(plot.X + p.X / maxX * plot.Width, plot.Bottom - p.Y / top * plot.Height);

        DrawValueAxis(ctx, plot, labels, top);
        if (ShowTimeLabels)
            DrawTimeAxis(ctx, plot, maxX);

        DrawLine(ctx, ChartScale.Thin(reference, maxX, (int)plot.Width), Map, ReferenceStroke, 1.5);
        if (points.Count == 0)
            return;

        DrawLine(ctx, ChartScale.Thin(points, maxX, (int)plot.Width), Map, Stroke, 2);

        // Прогон ещё идёт (или остановлен раньше срока) — отмечаем, где линия кончилась.
        if (points[^1] is { IsGap: false } last && last.X < maxX * 0.98)
            DrawMarker(ctx, Map(last), Stroke);

        var snap = SnapDistance / plot.Width * maxX;
        if (_pointerX is not { } x || Nearest(points, (x - plot.X) / plot.Width * maxX, snap) is not { } hovered)
            return;

        var other = Nearest(reference, hovered.X, snap);
        DrawCrosshair(ctx, plot, Map(hovered).X);
        if (other is { } at)
            DrawMarker(ctx, Map(at), ReferenceStroke);
        DrawMarker(ctx, Map(hovered), Stroke);
        DrawTooltip(ctx, plot, Map(hovered).X, hovered, other, maxX);
    }

    private void DrawValueAxis(DrawingContext ctx, Rect plot, List<(double Value, FormattedText Text)> labels, double top)
    {
        foreach (var (value, text) in labels)
        {
            var y = Snap(plot.Bottom - value / top * plot.Height);
            ctx.DrawLine(new Pen(value == 0 ? AxisBrush : GridBrush), new Point(plot.X, y), new Point(plot.Right, y));
            ctx.DrawText(text, new Point(plot.X - 8 - text.Width, y - text.Height / 2));
        }
    }

    private void DrawTimeAxis(DrawingContext ctx, Rect plot, double maxX)
    {
        var step = ChartScale.TimeStep(maxX, Math.Clamp((int)(plot.Width / 100), 1, 6));
        for (var i = 0; i * step <= maxX; i++)
        {
            var text = Label(ChartScale.TimeLabel(i * step, maxX, SecondsUnit, CultureInfo.CurrentCulture), LabelBrush);
            var center = plot.X + i * step / maxX * plot.Width;
            var x = Math.Clamp(center - text.Width / 2, plot.X, Math.Max(plot.X, Bounds.Width - text.Width));
            ctx.DrawText(text, new Point(x, plot.Bottom + 6));
        }
    }

    private static void DrawLine(
        DrawingContext ctx, IReadOnlyList<ChartPoint> points, Func<ChartPoint, Point> map, IBrush? stroke, double thickness)
    {
        var geometry = new StreamGeometry();
        using (var figure = geometry.Open())
        {
            for (var i = 0; i < points.Count; i++)
            {
                if (points[i].IsGap)
                    continue;

                var startsHere = i == 0 || points[i - 1].IsGap;
                var endsHere = i == points.Count - 1 || points[i + 1].IsGap;
                var at = map(points[i]);

                // Одинокий ответ между разрывами линией не нарисовать — ставим точку.
                if (startsHere && endsHere)
                    ctx.DrawEllipse(stroke, null, at, thickness, thickness);
                else if (startsHere)
                    figure.BeginFigure(at, isFilled: false);
                else
                    figure.LineTo(at);

                if (endsHere && !startsHere)
                    figure.EndFigure(isClosed: false);
            }
        }

        ctx.DrawGeometry(null, new Pen(stroke, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geometry);
    }

    private void DrawMarker(DrawingContext ctx, Point at, IBrush? fill) =>
        ctx.DrawEllipse(fill, new Pen(SurfaceBrush, 2), at, 4, 4);

    private void DrawCrosshair(DrawingContext ctx, Rect plot, double at)
    {
        var x = Snap(at);
        ctx.DrawLine(new Pen(LabelBrush), new Point(x, plot.Y), new Point(x, plot.Bottom));
    }

    private void DrawTooltip(DrawingContext ctx, Rect plot, double at, ChartPoint point, ChartPoint? other, double maxX)
    {
        var culture = CultureInfo.CurrentCulture;
        var value = Label(ValueText(point), TextBrush, FontWeight.SemiBold);
        var time = Label(ChartScale.TimeLabel(point.X, maxX, SecondsUnit, culture, "0.0"), LabelBrush);
        var reference = other is { } o ? Label($"{ReferenceName} {ValueText(o)}", LabelBrush) : null;

        var x = Snap(at);
        var width = Math.Max(value.Width + 8 + time.Width, reference?.Width ?? 0) + 16;
        var size = new Size(width, value.Height + (reference is null ? 0 : reference.Height + 2) + 8);
        var boxX = x + 8 + size.Width <= Bounds.Width ? x + 8 : x - 8 - size.Width;
        var box = new Rect(new Point(boxX, plot.Y), size);
        ctx.DrawRectangle(SurfaceBrush, new Pen(AxisBrush), box, 4, 4);
        ctx.DrawText(value, new Point(box.X + 8, box.Y + 4));
        ctx.DrawText(time, new Point(box.X + 16 + value.Width, box.Y + 4));
        if (reference is not null)
            ctx.DrawText(reference, new Point(box.X + 8, box.Y + 6 + value.Height));

        string ValueText(ChartPoint p) => $"{p.Y.ToString(p.Y < 10 ? "0.#" : "N0", culture)} {Unit}".TrimEnd();
    }

    /// <summary>Ближайшая по времени точка; за краем данных — только если курсор почти у них.</summary>
    private static ChartPoint? Nearest(ObservableCollection<ChartPoint> points, double x, double snap)
    {
        ChartPoint? nearest = null;
        double first = double.MaxValue, last = double.MinValue;
        foreach (var point in points)
        {
            if (point.IsGap)
                continue;
            first = Math.Min(first, point.X);
            last = Math.Max(last, point.X);
            if (nearest is not { } best || Math.Abs(point.X - x) < Math.Abs(best.X - x))
                nearest = point;
        }

        return x >= first - snap && x <= last + snap ? nearest : null;
    }

    private static string SecondsUnit => Strings.Instance.Root.Common.SecondsShort;

    private FormattedText Label(string text, IBrush? brush, FontWeight weight = FontWeight.Normal) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, weight), FontSize, brush);

    // Линия в один пиксель чёткая, только если проходит через его середину.
    private static double Snap(double value) => Math.Round(value) + 0.5;

    /// <summary>Для экранного диктора график — изображение с именем из AutomationProperties.Name.</summary>
    private sealed class LineChartAutomationPeer(LineChart owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
    }
}
