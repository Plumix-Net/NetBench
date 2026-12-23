using NetBench.Features.Report.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>
/// «Проверить»: каждый шаг один раз, без нагрузки, — видно код и опечатку в адресе до прогона. Закрытая шторка
/// отменяет незаконченную проверку.
/// </summary>
internal sealed class CheckSheet(LoadScenario scenario) : StatefulWidget
{
    public LoadScenario Scenario { get; } = scenario;

    /// <returns><c>true</c> — ответ устроил, пора запускать прогон.</returns>
    public static Task<bool> ShowAsync(BuildContext context, LoadScenario scenario) =>
        BottomSheets.ShowAsync<bool>(context, _ => new CheckSheet(scenario));

    public override State CreateState() => new CheckSheetState();
}

internal sealed class CheckSheetState : State<CheckSheet>, IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private IReadOnlyList<RequestResult>? _results;

    public override void InitState()
    {
        base.InitState();
        _ = CheckAsync();
    }

    public override void Dispose()
    {
        _cancellation.Cancel();
        _cancellation.Dispose();
        base.Dispose();
    }

    private async Task CheckAsync()
    {
        try
        {
            var token = _cancellation.Token;
            await using var engine = new LoadEngine();
            var results = await engine.CheckStepsAsync(Widget.Scenario, token);
            EventLoop.ScheduleMicrotask(() =>
            {
                if (Mounted)
                    SetState(() => _results = results);
            });
        }
        catch (OperationCanceledException)
        {
            // Шторку закрыли, не дождавшись ответа
        }
    }

    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);
        var steps = Widget.Scenario.EffectiveSteps;

        return new Column(
            mainAxisSize: MainAxisSize.Min,
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            children:
            [
                BottomSheets.Title(palette, Title(strings), _results?.Any(static result => result.IsError) == true),
                new SizedBox(height: 6),
                new Text(
                    steps.Count == 1 ? strings.Mobile.CheckNote : strings.Mobile.CheckNoteSteps,
                    style: NetBenchText.Ui(15, palette.TextMid, height: 1.4)),
                new SizedBox(height: 14),
                .. _results is null
                    ? new Widget[] { new LinearProgressIndicator(minHeight: 4, color: palette.Data, backgroundColor: palette.Border) }
                    : steps.Count == 1
                        ? SingleResult(palette, strings, _results[0])
                        : _results.Select((result, index) => StepResult(palette, strings, index, steps[index], result)),
                new SizedBox(height: 18),
                .. _results is null
                    ? Array.Empty<Widget>()
                    : [new AppButton(strings.Mobile.StartRun, () => Navigator.Pop(context, true)), new SizedBox(height: 6)],
                new AppButton(strings.Common.Close, () => Navigator.Pop(context, false), AppButtonKind.Plain),
            ]);
    }

    private string Title(Strings strings) => _results switch
    {
        null => strings.Bench.CheckRunning,
        [{ HasResponse: true } single] => strings.Mobile.CheckAnswered(ReportText.StatusCode(single.StatusCode)),
        [_] => strings.Mobile.CheckNoAnswer,
        _ when _results.Any(static result => result.IsError) => strings.Mobile.CheckSomeFailed,
        _ => strings.Mobile.CheckAllAnswered,
    };

    private static IEnumerable<Widget> SingleResult(NetBenchPalette palette, Strings strings, RequestResult result) =>
        result.HasResponse
            ?
            [
                Row(palette, strings.Mobile.ResponseTime, strings.Report.LatencyValue(ReportFormatting.Ms(result.LatencyMs))),
                Row(palette, strings.Mobile.ResponseSize, ErrorText.Bytes(result.BytesReceived)),
            ]
            :
            [
                new SectionTitle(ErrorText.Label(result.ErrorKind)),
                new SizedBox(height: 4),
                new Text(
                    RunText.Sentence(ErrorText.Hint(result.ErrorKind)),
                    style: NetBenchText.Ui(15, palette.TextMid, height: 1.45)),
            ];

    private static MergeSemantics StepResult(NetBenchPalette palette, Strings strings, int index, RequestStep step, RequestResult result) =>
        Row(
            palette,
            $"{index + 1}. {step.Method} {step.Path}",
            result.HasResponse
                ? $"{result.StatusCode}, {strings.Report.LatencyValue(ReportFormatting.Ms(result.LatencyMs))}"
                : ErrorText.Label(result.ErrorKind),
            result.IsError);

    private static MergeSemantics Row(NetBenchPalette palette, string label, string value, bool isError = false) =>
        new MergeSemantics(new Container(
            constraints: new BoxConstraints(MinHeight: 44),
            padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 8),
            decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
            child: new Row(
                spacing: 12,
                children:
                [
                    new Expanded(new Text(label, style: NetBenchText.Ui(16, palette.TextMid))),
                    new Expanded(new Text(
                        value,
                        style: NetBenchText.Number(16, isError ? palette.Error : palette.Text, FontWeight.W600),
                        textAlign: TextAlign.Right)),
                ])));
}
