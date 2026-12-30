using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>Идущий прогон: сколько прошло, цифры последнего интервала рядом с эталоном и растущий график.</summary>
internal sealed class LiveRunView(LiveRun run) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);
        var stats = run.Stats ?? new TestRunStats();
        var duration = run.Scenario.Load.Duration;
        var (elapsed, total) = ReportFormatting.Progress(stats.Elapsed, duration);
        // Срок вышел, но последние запросы ещё ждут ответа.
        var title = stats.Elapsed >= duration ? strings.TestRun.Finishing : strings.Mobile.ElapsedTitle(elapsed, total);

        return new Padding(
            EdgeInsets.Only(top: 16),
            new Column(
                crossAxisAlignment: CrossAxisAlignment.Stretch,
                children:
                [
                    new Semantics(
                        header: true,
                        headingLevel: 2,
                        child: new Text(title, style: NetBenchText.Number(22, palette.Text, FontWeight.Bold))),
                    new SizedBox(height: 12),
                    // Роль полосы на Android требует числа: текст TalkBack читает как «0.0», процент — как «32.0. 32».
                    // Поэтому скринридер получает не полосу, а подпись со временем
                    new Semantics(
                        label: strings.Mobile.Progress,
                        value: strings.Bench.ElapsedValue(elapsed, total),
                        excludeSemantics: true,
                        child: new LinearProgressIndicator(
                            value: Math.Clamp(stats.Elapsed / duration, 0, 1),
                            minHeight: 4,
                            color: palette.Data,
                            backgroundColor: palette.Border,
                            borderRadius: BorderRadius.Circular(2))),
                    new SizedBox(height: 8),
                    new MetricRows(strings.Bench.Now, Lines(strings, stats, run.Baseline?.Summary), large: true),
                    .. stats.TopError is { } error
                        ? new Widget[]
                        {
                            new SizedBox(height: 14),
                            new Text(
                                strings.TestRun.TopError(ErrorText.Label(error.Kind), ErrorText.Hint(error.Kind)),
                                style: NetBenchText.Ui(15, palette.Error, height: 1.4)),
                        }
                        : [],
                    new SizedBox(height: 22),
                    new LatencySection(
                        run.Points,
                        duration.TotalSeconds,
                        strings.Bench.NowLegend,
                        run.Baseline is null ? [] : ReportFormatting.LatencyTimeline(run.Baseline)),
                ]));
    }

    private static IReadOnlyList<MetricLine> Lines(Strings strings, TestRunStats now, TestRunStats? then)
    {
        var none = strings.TestRun.NoValue;
        return
        [
            new MetricLine(
                strings.Common.Errors,
                ReportFormatting.Percent(now.ErrorRate),
                then is null ? null : ReportFormatting.Percent(then.ErrorRate),
                IsBad: ReportFormatting.HasManyErrors(now)),
            new MetricLine(
                strings.Mobile.MetricWithUnit(strings.Common.P95),
                now.IntervalLatencyP95Ms > 0 ? ReportFormatting.Ms(now.IntervalLatencyP95Ms) : none,
                then is null ? null : ReportFormatting.Latency(then, then.LatencyP95Ms)),
            new MetricLine(
                strings.Common.Rps,
                now.CurrentRequestsPerSecond.ToString("N0"),
                then?.RequestsPerSecond.ToString("N0")),
            new MetricLine(
                strings.Bench.Requests,
                now.TotalRequests.ToString("N0"),
                then?.TotalRequests.ToString("N0")),
        ];
    }
}

/// <summary>График задержки P95 с заголовком и подписями линий — у идущего прогона и у результата.</summary>
internal sealed class LatencySection(
    IReadOnlyList<ChartPoint> points, double span, string legend, IReadOnlyList<ChartPoint> reference) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var strings = Translations<Strings>.Of(context);
        var maximum = points.Where(static point => !point.IsGap).Select(static point => point.Y).DefaultIfEmpty().Max();
        var hasReference = reference.Count > 0;

        return new Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 8,
            children:
            [
                new Wrap(
                    alignment: WrapAlignment.SpaceBetween,
                    crossAxisAlignment: WrapCrossAlignment.Center,
                    spacing: 16,
                    runSpacing: 4,
                    children:
                    [
                        new SectionTitle(strings.TestRun.LatencyChart),
                        // Одна линия в подписи не нуждается — её назвал заголовок.
                        .. hasReference
                            ? new Widget[] { new ChartLegend(legend, strings.Bench.Baseline) }
                            : [],
                    ]),
                new LatencyChart(
                    points,
                    span,
                    $"{strings.TestRun.LatencyChart}, {strings.Mobile.ChartMaximum(ReportFormatting.Ms(maximum))}",
                    strings.Common.SecondsShort,
                    reference),
            ]);
    }
}
