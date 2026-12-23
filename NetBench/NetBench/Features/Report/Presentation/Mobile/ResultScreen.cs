using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.Scenarios.Presentation.Mobile;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Bloc;
using Plumix.UI;
using Plumix.Material;
using Plumix.Painting;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.Widgets;
using Colors = Plumix.Material.Colors;

namespace NetBench.Features.Report.Presentation.Mobile;

/// <summary>
/// Экран результата прогона: сводка, сетка метрик, распределение задержек и коды ответов;
/// «Поделиться» отдаёт отчёт в системное меню текстом или файлом (HTML/CSV/JSON).
/// </summary>
public sealed class ResultScreen : StatelessWidget
{
    private readonly TestRunReport _report;
    private readonly bool _stoppedInBackground;

    /// <param name="stoppedInBackground">Прогон оборвал уход приложения в фон — покажем пометку.</param>
    public ResultScreen(TestRunReport report, bool stoppedInBackground = false)
    {
        _report = report;
        _stoppedInBackground = stoppedInBackground;
    }

    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        return new Scaffold(
            body: new SafeArea(
                new Padding(
                    EdgeInsets.FromLTRB(20, 8, 20, 0),
                    new Column(
                        crossAxisAlignment: CrossAxisAlignment.Stretch,
                        children:
                        [
                            BuildTopBar(context, palette, strings.Mobile.ResultTitle),
                            new Expanded(
                                new SingleChildScrollView(
                                    new Column(
                                        crossAxisAlignment: CrossAxisAlignment.Stretch,
                                        children:
                                        [
                                            .. BuildNotice(strings, palette),
                                            BuildSummaryCard(strings, palette),
                                            new SizedBox(height: 20),
                                            BuildMetricGrid(strings),
                                            BuildSectionHead(palette, strings.Mobile.LatencyDistribution),
                                            BuildLatencyRows(strings),
                                            BuildSectionHead(palette, strings.Mobile.StatusCodes),
                                            // Колонка кода растёт с шрифтом: при крупном «200» не переносится по цифрам
                                            .. BuildStatusRows(strings, palette, MediaQuery.TextScalerOf(context)),
                                            new SizedBox(height: 24),
                                            new Semantics(button: true, child: BuildShareButton(context, strings, palette)),
                                            .. BuildSaveAsScenario(context, strings, palette),
                                            new SizedBox(height: 24),
                                        ]))),
                        ]))));
    }

    private static Padding BuildTopBar(BuildContext context, NetBenchPalette palette, string title)
    {
        return new Padding(
            EdgeInsets.FromLTRB(0, 0, 0, 8),
            new Row(
                spacing: 12,
                children:
                [
                    new ToolButton(
                        icon: new Icon(Icons.ArrowBackIosNewRounded, size: 16, color: palette.Text),
                        onPressed: () => Navigator.Pop(context),
                        tooltip: Translations<Strings>.Of(context).Mobile.Back,
                        size: 34,
                        radius: 8),
                    new Expanded(new ScreenTitle(title)),
                ]));
    }

    private Container BuildSummaryCard(Strings strings, NetBenchPalette palette)
    {
        var scenario = _report.Scenario;
        var seconds = (_report.FinishedAt - _report.StartedAt).TotalSeconds;
        // Дата — на языке интерфейса, как в списке сессий
        var date = _report.FinishedAt.ToLocalTime().ToString("g", DisplayCulture.Current);
        var meta = _report.StoppedEarly
            ? ReportText.StoppedMeta(strings, _report, date, DisplayCulture.Current)
            : strings.Mobile.RunMeta(date, seconds.ToString("F0"));

        return new Container(
            padding: EdgeInsets.All(18),
            decoration: new BoxDecoration(
                Color: palette.BgCard,
                BorderRadius: BorderRadius.Circular(10)),
            child: new Column(
                crossAxisAlignment: CrossAxisAlignment.Start,
                children:
                [
                    new Text(
                        strings.DisplayNameOf(scenario),
                        style: new TextStyle(
                            FontSize: 19,
                            FontWeight: FontWeight.W800,
                            Color: palette.TextHi,
                            FontFamily: NetBenchFonts.Ui),
                        maxLines: 1),
                    new SizedBox(height: 3),
                    // SelectableText: длинный URL можно выделить и скопировать по частям
                    new SelectableText(
                        scenario.Target,
                        style: new TextStyle(
                            FontFamily: NetBenchFonts.Mono,
                            FontSize: 12.5,
                            Color: palette.TextMid),
                        maxLines: 1),
                    new SizedBox(height: 10),
                    new Text(
                        meta,
                        style: new TextStyle(
                            FontSize: 11.5,
                            Color: palette.TextFaint,
                            FontFamily: NetBenchFonts.Mono),
                        maxLines: 1),
                ]));
    }

    private Column BuildMetricGrid(Strings strings)
    {
        var summary = _report.Summary;
        var errorPct = summary.ErrorRate * 100;
        var errorTone = errorPct >= 5 ? MetricTone.Error : MetricTone.Success;
        var ms = strings.Common.MillisecondsShort;

        // Не Stretch: в скролле высота не ограничена, растяжение по вертикали дало бы Infinity
        Widget Pair(Widget left, Widget right) => new Row(
            spacing: 10,
            crossAxisAlignment: CrossAxisAlignment.Start,
            children: [new Expanded(left), new Expanded(right)]);

        return new Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 10,
            children:
            [
                Pair(
                    new MetricCard(strings.Mobile.AvgRps, summary.RequestsPerSecond.ToString("N0"), tone: MetricTone.Rps),
                    new MetricCard(strings.Mobile.TotalRequests, summary.TotalRequests.ToString("N0"))),
                Pair(
                    new MetricCard(strings.Mobile.P95Latency, summary.LatencyP95Ms.ToString("F0"), ms, MetricTone.Latency),
                    new MetricCard(strings.Mobile.P99Latency, summary.LatencyP99Ms.ToString("F0"), ms, MetricTone.Latency)),
                Pair(
                    new MetricCard(strings.Mobile.ErrorRate, errorPct.ToString("F1"), strings.Common.Percent, errorTone),
                    new MetricCard(strings.Mobile.P50Latency, summary.LatencyP50Ms.ToString("F0"), ms, MetricTone.Latency)),
            ]);
    }

    private static Padding BuildSectionHead(NetBenchPalette palette, string title)
    {
        return new Padding(
            EdgeInsets.FromLTRB(0, 26, 0, 12),
            new Semantics(header: true, child: new Text(
                title.ToUpperInvariant(),
                style: new TextStyle(
                    FontSize: 12,
                    FontWeight: FontWeight.Bold,
                    Color: palette.TextMid,
                    LetterSpacing: 0.6,
                    FontFamily: NetBenchFonts.Ui))));
    }

    private Column BuildLatencyRows(Strings strings)
    {
        var summary = _report.Summary;
        (string Label, double Ms)[] rows =
        [
            (strings.Report.LatencyMin, summary.LatencyMinMs),
            (strings.Common.P50, summary.LatencyP50Ms),
            (strings.Report.LatencyMean, summary.LatencyMeanMs),
            (strings.Common.P95, summary.LatencyP95Ms),
            (strings.Common.P99, summary.LatencyP99Ms),
            (strings.Report.LatencyMax, summary.LatencyMaxMs),
        ];
        var max = Math.Max(1, summary.LatencyMaxMs);

        return new Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 9,
            children:
            [
                .. rows.Select(Widget (row) => new LatencyBar(
                    row.Label,
                    row.Ms / max,
                    strings.Report.LatencyValue(row.Ms.ToString("F0")))),
            ]);
    }

    private IEnumerable<Widget> BuildStatusRows(Strings strings, NetBenchPalette palette, TextScaler scaler)
    {
        var total = Math.Max(1, _report.Summary.TotalRequests);

        foreach (var bucket in _report.StatusCodes.OrderBy(b => b.StatusCode == 0 ? 999 : b.StatusCode))
        {
            var color = StatusColor(palette, bucket.StatusCode);
            var codeLabel = bucket.StatusCode == 0 ? "ERR" : bucket.StatusCode.ToString();
            var pct = bucket.Count * 100.0 / total;

            yield return new MergeSemantics(new Container(
                padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 10),
                decoration: new BoxDecoration(),
                child: new Row(
                    spacing: 10,
                    children:
                    [
                        new Container(
                            width: 7,
                            height: 7,
                            decoration: new BoxDecoration(Color: color, Shape: BoxShape.Circle)),
                        new SizedBox(
                            width: scaler.Scale(44),
                            child: new Text(
                                codeLabel,
                                style: new TextStyle(
                                    FontSize: 14,
                                    FontWeight: FontWeight.Bold,
                                    Color: color,
                                    FontFamily: NetBenchFonts.Mono))),
                        new Expanded(
                            new Text(
                                strings.Mobile.StatusRequests(bucket.Count.ToString("N0")),
                                style: new TextStyle(
                                    FontSize: 13,
                                    Color: palette.TextMid,
                                    FontFamily: NetBenchFonts.Mono),
                                maxLines: 1)),
                        new Text(
                            $"{pct.ToString("F1")}{strings.Common.Percent}",
                            style: new TextStyle(
                                FontSize: 13,
                                Color: palette.TextMid,
                                FontFamily: NetBenchFonts.Mono)),
                    ])));
            yield return new Container(height: 1, color: palette.Border);
        }
    }

    private static Color StatusColor(NetBenchPalette palette, int statusCode) => statusCode switch
    {
        >= 200 and < 300 => palette.Success,
        >= 300 and < 400 => palette.Rps,
        >= 400 and < 500 => palette.Latency,
        _ => palette.Error,
    };

    private IEnumerable<Widget> BuildNotice(Strings strings, NetBenchPalette palette)
    {
        if (!_stoppedInBackground)
            yield break;

        yield return new Container(
            margin: EdgeInsets.FromLTRB(0, 0, 0, 12),
            padding: EdgeInsets.Symmetric(horizontal: 14, vertical: 12),
            decoration: new BoxDecoration(
                Color: palette.LatencyTint,
                BorderRadius: BorderRadius.Circular(10)),
            child: new Text(
                strings.Mobile.StoppedInBackground,
                style: new TextStyle(
                    FontSize: 13,
                    FontWeight: FontWeight.W600,
                    Color: palette.TextHi,
                    FontFamily: NetBenchFonts.Ui)));
    }

    private Material BuildShareButton(BuildContext context, Strings strings, NetBenchPalette palette)
    {
        var radius = BorderRadius.Circular(12);

        return new Material(
            color: palette.Rps,
            borderRadius: radius,
            child: new InkWell(
                onTap: () => _ = ShareAsync(context),
                borderRadius: radius,
                child: new Container(
                    height: 54,
                    alignment: Alignment.Center,
                    child: new Row(
                        mainAxisSize: MainAxisSize.Min,
                        spacing: 8,
                        children:
                        [
                            new IconGlyph(GlyphKind.Share, Colors.White, 14),
                            new Text(
                                strings.Mobile.ShareReport,
                                style: new TextStyle(
                                    FontSize: 15,
                                    FontWeight: FontWeight.Bold,
                                    Color: Colors.White,
                                    FontFamily: NetBenchFonts.Ui)),
                        ]))));
    }

    /// <summary>
    /// Быстрый тест не сохраняется как сценарий сам — даём превратить удачный прогон
    /// в сценарий с тем же адресом и нагрузкой.
    /// </summary>
    private IEnumerable<Widget> BuildSaveAsScenario(BuildContext context, Strings strings, NetBenchPalette palette)
    {
        if (!_report.Scenario.IsQuickTest)
            yield break;

        yield return new SizedBox(height: 10);
        yield return new SizedBox(
            height: 54,
            child: new OutlinedButton(
                onPressed: () => _ = Navigator.Of(context).Push(new MaterialPageRoute(
                    _ => ScenarioEditorScreen.FromQuickTest(_report.Scenario))),
                style: OutlinedButton.StyleFrom(
                    foregroundColor: palette.Rps,
                    side: new BorderSide(palette.Rps),
                    shape: new RoundedRectangleBorder(borderRadius: BorderRadius.Circular(12))),
                child: new Text(
                    strings.Mobile.SaveAsScenario,
                    style: new TextStyle(FontSize: 15, FontWeight: FontWeight.Bold, FontFamily: NetBenchFonts.Ui))));
    }

    /// <summary>Выбор формата в нижней шторке, затем системное меню «Поделиться».</summary>
    private async Task ShareAsync(BuildContext context)
    {
        // Всё из контекста — до await: пока открыта шторка, экран мог смениться.
        var strings = Translations<Strings>.ReadOf(context);
        var palette = NetBenchTheme.PaletteOf(context);
        var sharer = RepositoryProvider<IReportSharer>.ReadOf(context);
        var messenger = ScaffoldMessenger.Of(context);

        var choice = await MaterialBottomSheets.ShowModalBottomSheet<ShareChoice>(
            context,
            sheetContext => BuildShareSheet(sheetContext, strings, palette),
            backgroundColor: palette.BgPanel,
            showDragHandle: true,
            useSafeArea: true);
        if (choice is null)
            return;

        try
        {
            if (choice.Format is { } format)
                await sharer.ShareAsync(_report, format, strings.Mobile.ShareReport);
            else
                await sharer.ShareTextAsync(BuildShareText(strings), strings.Mobile.ShareReport);
        }
        catch (Exception)
        {
            messenger.ShowSnackBar(new SnackBar(content: new Text(strings.Mobile.ShareFailed)));
        }
    }

    private static Padding BuildShareSheet(BuildContext context, Strings strings, NetBenchPalette palette)
    {
        Widget Option(IconData icon, string label, ShareChoice choice) => new ListTile(
            leading: new Icon(icon, color: palette.Rps),
            title: new Text(
                label,
                style: new TextStyle(FontSize: 15, Color: palette.TextHi, FontFamily: NetBenchFonts.Ui)),
            onTap: () => Navigator.Pop(context, choice));

        // Шторка рисуется до низа экрана — последний пункт не должен лечь под жестовую панель.
        return new Padding(
            EdgeInsets.FromLTRB(0, 0, 0, 12 + MediaQuery.ViewPaddingOf(context).Bottom),
            new Column(
                mainAxisSize: MainAxisSize.Min,
                crossAxisAlignment: CrossAxisAlignment.Stretch,
                children:
                [
                    new Padding(
                        EdgeInsets.FromLTRB(24, 0, 24, 8),
                        new Semantics(
                            header: true,
                            child: new Text(
                                strings.Mobile.ShareAs,
                                style: new TextStyle(
                                    FontSize: 16,
                                    FontWeight: FontWeight.Bold,
                                    Color: palette.TextHi,
                                    FontFamily: NetBenchFonts.Ui)))),
                    Option(Icons.NotesRounded, strings.Mobile.ShareText, new ShareChoice(null)),
                    Option(Icons.HtmlRounded, strings.Mobile.ShareHtml, new ShareChoice(ReportFormat.Html)),
                    Option(Icons.TableChartRounded, strings.Mobile.ShareCsv, new ShareChoice(ReportFormat.Csv)),
                    Option(Icons.DataObjectRounded, strings.Mobile.ShareJson, new ShareChoice(ReportFormat.Json)),
                ]));
    }

    /// <summary>Выбор в шторке; <see cref="Format"/> = null — текстовая сводка.</summary>
    private sealed record ShareChoice(ReportFormat? Format);

    private string BuildShareText(Strings strings)
    {
        var summary = _report.Summary;
        return $"""
            {strings.App.Title} — {strings.DisplayNameOf(_report.Scenario)}
            {_report.Scenario.Target}
            {strings.Mobile.AvgRps}: {summary.RequestsPerSecond:N0}
            {strings.Mobile.TotalRequests}: {summary.TotalRequests:N0}
            {strings.Mobile.ErrorRate}: {summary.ErrorRate * 100:F1}%
            p50/p95/p99: {summary.LatencyP50Ms:F0}/{summary.LatencyP95Ms:F0}/{summary.LatencyP99Ms:F0} {strings.Common.MillisecondsShort}
            """;
    }
}
