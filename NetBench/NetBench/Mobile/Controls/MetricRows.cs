using NetBench.Localization;
using NetBench.Mobile.Theme;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Mobile.Controls;

/// <summary>Метрика прогона, а если сравниваем — ещё эталон и разница.</summary>
public sealed record MetricLine(
    string Label, string Value, string? Baseline = null, string? Difference = null, bool IsBad = false, bool IsWorse = false);

/// <summary>
/// Таблица метрик: по строке на метрику, чтобы числа читались сверху вниз. Скринридер слышит строку целиком —
/// «P95, мс: 46, эталон 43, разница +3», а не россыпь чисел.
/// </summary>
public sealed class MetricRows(string valueHeader, IReadOnlyList<MetricLine> lines, bool large = false) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context).Bench;
        var hasBaseline = lines.Any(line => line.Baseline is not null);
        var hasDifference = lines.Any(line => line.Difference is not null);

        Widget Cell(string text, TextStyle style, int flex) => new Expanded(
            new FittedBox(
                fit: BoxFit.ScaleDown,
                alignment: Alignment.CenterRight,
                child: new Text(text, style: style, maxLines: 1)),
            flex: flex);

        Widget Line(Widget label, IReadOnlyList<Widget> cells, double minHeight) => new Container(
            constraints: new BoxConstraints(MinHeight: minHeight),
            decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
            padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 6),
            child: new Row(spacing: 8, children: [new Expanded(label, flex: large ? 9 : 10), .. cells]));

        IReadOnlyList<Widget> Cells(string value, string? baseline, string? difference, Func<int, TextStyle> style)
        {
            var cells = new List<Widget> { Cell(value, style(0), large ? 12 : 9) };
            if (hasBaseline)
                cells.Add(Cell(baseline ?? "", style(1), 8));
            if (hasDifference)
                cells.Add(Cell(difference ?? "", style(2), 9));
            return cells;
        }

        var header = NetBenchText.Ui(14, palette.TextMid);
        return new Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            children:
            [
                new ExcludeSemantics(Line(
                    new SizedBox(),
                    Cells(valueHeader, strings.BaselineRow, strings.Difference, _ => header),
                    minHeight: 30)),
                .. lines.Select(Widget (line) => new Semantics(
                    container: true,
                    label: Spoken(line, strings.BaselineRow, strings.Difference),
                    excludeSemantics: true,
                    child: Line(
                        new FittedBox(
                            fit: BoxFit.ScaleDown,
                            alignment: Alignment.CenterLeft,
                            child: new Text(line.Label, style: NetBenchText.Ui(16, palette.TextMid), maxLines: 1)),
                        Cells(line.Value, line.Baseline, line.Difference, column => column switch
                        {
                            0 => NetBenchText.Number(large ? 28 : 17, line.IsBad ? palette.Error : palette.Text, FontWeight.W600),
                            1 => NetBenchText.Number(16, palette.TextMid),
                            _ => NetBenchText.Number(
                                16,
                                line.IsWorse ? palette.Error : palette.TextMid,
                                line.IsWorse ? FontWeight.W600 : FontWeight.Normal),
                        }),
                        minHeight: large ? 50 : 40))),
            ]);
    }

    private static string Spoken(MetricLine line, string baseline, string difference)
    {
        var text = $"{line.Label}: {line.Value}";
        if (line.Baseline is not null)
            text += $", {baseline.ToLower(DisplayCulture.Current)} {line.Baseline}";
        if (line.Difference is not null)
            text += $", {difference.ToLower(DisplayCulture.Current)} {line.Difference}";
        return text;
    }
}
