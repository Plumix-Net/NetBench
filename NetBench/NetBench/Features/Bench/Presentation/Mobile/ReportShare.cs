using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using Plumix.Bloc;
using Plumix.Material;
using Plumix.Slang;
using Plumix.Widgets;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>Выбор формата отчёта в нижней шторке, затем системное меню «Поделиться».</summary>
internal static class ReportShare
{
    /// <summary>Выбор в шторке; <see cref="Format"/> = null — текстовая сводка.</summary>
    private sealed record ShareChoice(ReportFormat? Format);

    public static async Task ShowAsync(BuildContext context, TestRunReport report)
    {
        // Всё из контекста — до await: пока открыта шторка, экран мог смениться.
        var strings = Translations<Strings>.ReadOf(context);
        var sharer = RepositoryProvider<IReportSharer>.ReadOf(context);
        var messenger = ScaffoldMessenger.Of(context);
        var name = strings.DisplayNameOf(context.Read<BenchCubit>().State.Scenario);

        var choice = await BottomSheets.PickAsync<ShareChoice>(context, strings.Mobile.ShareAs,
        [
            new(strings.Mobile.ShareText, Icons.NotesRounded, new ShareChoice(null)),
            new(strings.Mobile.ShareHtml, Icons.HtmlRounded, new ShareChoice(ReportFormat.Html)),
            new(strings.Mobile.ShareCsv, Icons.TableChartOutlined, new ShareChoice(ReportFormat.Csv)),
            new(strings.Mobile.ShareJson, Icons.DataObjectRounded, new ShareChoice(ReportFormat.Json)),
        ]);
        if (choice is null)
            return;

        try
        {
            if (choice.Value.Format is { } format)
                await sharer.ShareAsync(report, format, strings.Mobile.ShareReport);
            else
                await sharer.ShareTextAsync(BuildText(strings, name, report), strings.Mobile.ShareReport);
        }
        catch (Exception)
        {
            messenger.ShowSnackBar(new SnackBar(content: new Text(strings.Mobile.ShareFailed)));
        }
    }

    private static string BuildText(Strings strings, string name, TestRunReport report)
    {
        var stats = report.Summary;
        string Latency(string metric, double ms) =>
            $"{strings.Mobile.MetricWithUnit(metric)}: {ReportFormatting.Latency(stats, ms)}";

        return $"""
            {name}
            {report.Scenario.AddressLabel()}
            {strings.LoadLabel(report.Scenario.Load)}
            {strings.LongWhen(report)}

            {strings.RunLine(report).Text}
            {strings.Common.Errors}: {ReportFormatting.Percent(stats.ErrorRate)}
            {Latency(strings.Common.P99, stats.LatencyP99Ms)}
            {Latency(strings.Common.P95, stats.LatencyP95Ms)}
            {Latency(strings.Common.P50, stats.LatencyP50Ms)}
            {strings.Common.Rps}: {stats.RequestsPerSecond:N0}
            {strings.Bench.Requests}: {stats.TotalRequests:N0}

            {strings.App.Title}
            """;
    }
}
