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

/// <summary>
/// Результат открытого прогона: вывод словами, таблица (рядом с эталоном, если он есть), график, коды ответов и
/// остальные прогоны сценария.
/// </summary>
internal sealed class ResultView(
    BenchState state,
    Action onRestore,
    Action onSave,
    Action onToggleBaseline,
    Action<TestRunReport> onSelect) : StatelessWidget
{
    private readonly TestRunReport _report = state.Selected!;
    private readonly RunComparison? _comparison = state.Comparison;

    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        List<Widget> sections = [];
        if (state.SettingsDifference is { } difference)
            sections.Add(new Notice(strings.Mobile.SettingsChanged(difference), strings.Bench.Restore, onRestore));

        sections.Add(BuildHeadline(palette, strings));
        if (Remark(strings) is { } remark)
            sections.Add(new Notice(remark));

        if (ReportFormatting.AllFailed(_report))
        {
            sections.Add(BuildErrors(palette));
            sections.Add(new Text(strings.Mobile.NoAnswerNote, style: NetBenchText.Ui(15, palette.TextMid, height: 1.45)));
        }
        else if (_report.Summary.TotalRequests > 0)
        {
            sections.Add(new MetricRows(ValueHeader(strings), Lines(strings)));
            sections.Add(BuildChart(palette, strings));
            sections.Add(BuildResponses(palette, strings));
        }

        if (Offer(strings) is { } offer)
            sections.Add(offer);
        if (state.Runs.Count > 1)
            sections.Add(BuildRuns(palette, strings));

        return new Padding(
            EdgeInsets.Only(top: 16),
            new Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 20, children: sections));
    }

    // ---- Вывод ----

    private Column BuildHeadline(NetBenchPalette palette, Strings strings)
    {
        var (title, isError) = Headline(strings);
        var when = strings.LongWhen(_report);
        var count = _report.Summary.TotalRequests.ToString("N0");
        var summary = ReportFormatting.AllFailed(_report)
            ? strings.Mobile.NoAnswerSummary(when, count)
            : strings.Mobile.RunSummary(when, count);

        return new Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 4,
            children:
            [
                // liveRegion: прогон закончился — скринридер прочтёт вывод сам, искать его на экране не нужно
                new Semantics(
                    header: true,
                    headingLevel: 2,
                    liveRegion: true,
                    child: new Text(
                        title,
                        style: NetBenchText.Ui(22, isError ? palette.Error : palette.Text, FontWeight.Bold, 1.25))),
                new Text(
                    state.IsBaseline(_report) ? strings.Mobile.BaselineSummary(summary) : summary,
                    style: NetBenchText.Ui(14, palette.TextMid)),
            ]);
    }

    private (string Title, bool IsError) Headline(Strings strings)
    {
        var stats = _report.Summary;
        if (ReportFormatting.AllFailed(_report))
        {
            return _report.Errors is [{ Kind: RequestErrorKind.InvalidRequest }, ..]
                ? (strings.Bench.NotSentTitle, true)
                : (strings.Mobile.NoAnswerTitle, true);
        }

        if (_report.StoppedEarly)
        {
            return (strings.Mobile.StoppedAfterOf(
                RunText.Elapsed(_report),
                _report.Scenario.Load.Duration.TotalSeconds.ToString("0.#")), false);
        }

        if (_comparison is { IsRated: true })
            return (ComparisonText.Verdict(_comparison, withBaseline: true), false);

        return ReportFormatting.HasManyErrors(stats)
            ? (strings.Mobile.OutcomeFailing(ReportFormatting.Percent(stats.ErrorRate), ReportFormatting.Ms(stats.LatencyP95Ms)), true)
            : (ReportFormatting.Outcome(_report).Title, false);
    }

    /// <summary>Почему прогон неполный или почему разница с эталоном не оценена.</summary>
    private string? Remark(Strings strings)
    {
        if (_report.StoppedEarly)
        {
            string?[] parts =
            [
                _report.StoppedInBackground ? strings.Mobile.StoppedInBackground : null,
                state.Baseline is not null && !ReportFormatting.AllFailed(_report) ? strings.Bench.StoppedNotCompared : null,
            ];
            var text = string.Join(' ', parts.Where(static part => part is not null));
            return text.Length == 0 ? null : text;
        }

        return _comparison is { IsRated: false }
            ? strings.Mobile.ConditionsNote(string.Join("; ", ComparisonText.Conditions(_comparison).Select(row =>
                strings.Mobile.ConditionPair(row.Label, row.Value.Replace("\n", ", "), row.OtherValue.Replace("\n", ", ")))))
            : null;
    }

    // ---- Таблица и график ----

    private string ValueHeader(Strings strings)
    {
        if (_comparison is null)
            return strings.Mobile.WholeRun;

        // «Сейчас» — только последний прогон с нынешними настройками, остальные уже история.
        return IsLatest && state.SettingsDifference is null ? strings.Bench.Now : strings.Mobile.Then;
    }

    private bool IsLatest => state.Runs is [var latest, ..] && latest.IsSameRun(_report);

    private IReadOnlyList<MetricLine> Lines(Strings strings)
    {
        TestRunStats now = _report.Summary;
        var then = _comparison?.Other.Summary;

        MetricLine Latency(string name, Func<TestRunStats, double> metric, MetricChange? change) => new(
            strings.Mobile.MetricWithUnit(name),
            ReportFormatting.Latency(now, metric(now)),
            then is null ? null : ReportFormatting.Latency(then, metric(then)),
            then is null ? null : ComparisonText.LatencyDelta(now, then, metric),
            IsWorse: change == MetricChange.Worse);

        return
        [
            new MetricLine(
                strings.Common.Errors,
                ReportFormatting.Percent(now.ErrorRate),
                then is null ? null : ReportFormatting.Percent(then.ErrorRate),
                then is null ? null : ComparisonText.ErrorsDelta(now, then),
                IsBad: ReportFormatting.HasManyErrors(now),
                IsWorse: _comparison?.Errors == MetricChange.Worse),
            Latency(strings.Common.P99, static s => s.LatencyP99Ms, _comparison?.P99),
            Latency(strings.Common.P95, static s => s.LatencyP95Ms, _comparison?.P95),
            Latency(strings.Common.P50, static s => s.LatencyP50Ms, _comparison?.P50),
            new MetricLine(
                strings.Common.Rps,
                now.RequestsPerSecond.ToString("N0"),
                then?.RequestsPerSecond.ToString("N0"),
                then is null ? null : ComparisonText.RpsDelta(now, then),
                IsWorse: _comparison?.Rps == MetricChange.Worse),
        ];
    }

    private Widget BuildChart(NetBenchPalette palette, Strings strings)
    {
        var points = ReportFormatting.LatencyTimeline(_report);
        if (points.Count < 2)
        {
            // Хроника не хранится на диске; у остановленного сразу прогона её и не было.
            return _report.Timeline.Count > 0
                ? new SizedBox()
                : new Column(
                    crossAxisAlignment: CrossAxisAlignment.Stretch,
                    spacing: 4,
                    children:
                    [
                        new SectionTitle(strings.Mobile.NoChartTitle),
                        new Text(strings.Mobile.NoChartHint, style: NetBenchText.Ui(15, palette.TextMid, height: 1.4)),
                    ]);
        }

        return new LatencySection(
            points,
            (_report.StoppedEarly ? _report.Summary.Elapsed : _report.Scenario.Load.Duration).TotalSeconds,
            ValueHeader(strings).ToLower(DisplayCulture.Current),
            _comparison is null ? [] : ReportFormatting.LatencyTimeline(_comparison.Other));
    }

    // ---- Ответы сервера ----

    private Column BuildResponses(NetBenchPalette palette, Strings strings) => new(
        crossAxisAlignment: CrossAxisAlignment.Stretch,
        children:
        [
            new Padding(EdgeInsets.Only(bottom: 4), new SectionTitle(strings.Mobile.Responses)),
            .. ReportFormatting.StatusRows(_report.StatusCodes).Select(Widget (row) =>
            {
                var color = row.IsError ? palette.Error : palette.Text;
                return new MergeSemantics(new Container(
                    constraints: new BoxConstraints(MinHeight: 40),
                    padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 6),
                    decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
                    child: new Row(
                        spacing: 12,
                        children:
                        [
                            new Expanded(new Text(row.CodeLabel, style: NetBenchText.Number(16, color))),
                            new Text(row.CountText, style: NetBenchText.Number(16, palette.TextMid)),
                            new ConstrainedBox(
                                new BoxConstraints(MinWidth: 64),
                                new Text(
                                    row.PctText,
                                    style: NetBenchText.Number(16, color, FontWeight.W600),
                                    textAlign: TextAlign.Right)),
                        ])));
            }),
            .. _report.Errors.Count == 0
                ? Array.Empty<Widget>()
                : [new Padding(EdgeInsets.Only(top: 16), BuildErrors(palette))],
        ]);

    /// <summary>Запросы без ответа: причина, что с ней делать и точный текст исключения.</summary>
    private Column BuildErrors(NetBenchPalette palette) => new(
        crossAxisAlignment: CrossAxisAlignment.Stretch,
        spacing: 16,
        children:
        [
            .. ReportFormatting.ErrorRows(_report).Select(Widget (row) => new Column(
                crossAxisAlignment: CrossAxisAlignment.Stretch,
                spacing: 6,
                children:
                [
                    new SectionTitle(_report.Errors.Count > 1 ? $"{row.Label}: {row.CountText}" : row.Label),
                    new Text(RunText.Sentence(row.Hint), style: NetBenchText.Ui(15, palette.TextMid, height: 1.45)),
                    .. row.HasMessage
                        ? new Widget[] { new SelectableText(row.Message!, style: NetBenchText.Address(13, palette.TextMid)) }
                        : [],
                ])),
        ]);

    // ---- Что дальше ----

    /// <summary>Одно предложение за раз: несохранённый тест — сохранить, сохранённый без эталона — выбрать эталон.</summary>
    private Notice? Offer(Strings strings)
    {
        if (!state.IsSaved)
            return new Notice(strings.Mobile.NotSavedHint, strings.Bench.SaveAsScenario, onSave);

        // Прогон с ошибками эталоном сделать можно, но предлагать такое не стоит.
        return state.Baseline is null
            && RunComparison.CanBeBaseline(_report)
            && !ReportFormatting.HasManyErrors(_report.Summary)
            ? new Notice(strings.Bench.BaselineHint, strings.Bench.MakeBaseline, onToggleBaseline)
            : null;
    }

    private Column BuildRuns(NetBenchPalette palette, Strings strings) => new(
        crossAxisAlignment: CrossAxisAlignment.Stretch,
        children:
        [
            new SectionTitle(strings.Bench.Runs),
            .. state.Runs.Select(Widget (run) =>
            {
                var isOpen = run.IsSameRun(_report);
                var (outcome, isError) = strings.RunLine(run);
                var marks = string.Join(", ", new[]
                {
                    state.IsBaseline(run) ? strings.Bench.Baseline : null,
                    isOpen ? strings.Mobile.Opened : null,
                }.Where(static mark => mark is not null));

                return new Semantics(
                    button: true,
                    selected: isOpen,
                    child: new InkWell(
                        onTap: isOpen ? null : () => onSelect(run),
                        child: new Container(
                            padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 11),
                            decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
                            child: new Column(
                                crossAxisAlignment: CrossAxisAlignment.Stretch,
                                spacing: 2,
                                children:
                                [
                                    new Row(
                                        crossAxisAlignment: CrossAxisAlignment.Baseline,
                                        textBaseline: TextBaseline.Alphabetic,
                                        spacing: 10,
                                        children:
                                        [
                                            new Expanded(new Text(
                                                strings.RowWhen(run),
                                                style: NetBenchText.Number(16, palette.Text, FontWeight.W600))),
                                            new Text(marks, style: NetBenchText.Ui(14, palette.TextMid)),
                                        ]),
                                    new Text(outcome, style: NetBenchText.Ui(15, isError ? palette.Error : palette.TextMid)),
                                ]))));
            }),
        ]);
}
