using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Report.Presentation.Desktop;

/// <summary>Значение в таблице метрик; <paramref name="IsBad"/> — красным.</summary>
public sealed record MetricCell(string Text, bool IsBad = false);

/// <summary>Строка таблицы метрик: прогон, эталон или разница между ними.</summary>
public sealed record MetricsRow(
    string Label, MetricCell Rps, MetricCell P50, MetricCell P95, MetricCell P99, MetricCell Max, MetricCell Errors)
{
    /// <summary>Итоги прогона.</summary>
    public static MetricsRow Of(string label, TestRunStats s) => new(
        label,
        new MetricCell(s.RequestsPerSecond.ToString("N0")),
        new MetricCell(ReportFormatting.Latency(s, s.LatencyP50Ms)),
        new MetricCell(ReportFormatting.Latency(s, s.LatencyP95Ms)),
        new MetricCell(ReportFormatting.Latency(s, s.LatencyP99Ms)),
        new MetricCell(ReportFormatting.Latency(s, s.LatencyMaxMs)),
        new MetricCell(ReportFormatting.Percent(s.ErrorRate), ReportFormatting.HasManyErrors(s)));

    /// <summary>
    /// Идущий прогон: RPS и P95 — за последний интервал, как на графиках. Средний с начала RPS сглаживает
    /// всё в плоскую линию и не показывает, что сервер «лёг» на середине.
    /// </summary>
    public static MetricsRow Live(TestRunStats s) => Of(Strings.Instance.Root.Bench.Now, s) with
    {
        Rps = new MetricCell(s.CurrentRequestsPerSecond.ToString("N0")),
        P95 = new MetricCell(ReportFormatting.Latency(s, s.IntervalLatencyP95Ms > 0 ? s.IntervalLatencyP95Ms : s.LatencyP95Ms)),
    };

    public static MetricsRow Difference(RunComparison comparison)
    {
        TestRunStats now = comparison.Run.Summary, then = comparison.Other.Summary;
        return new MetricsRow(
            Strings.Instance.Root.Bench.Difference,
            Cell(ComparisonText.RpsDelta(now, then), comparison.Rps),
            Cell(ComparisonText.LatencyDelta(now, then, s => s.LatencyP50Ms), comparison.P50),
            Cell(ComparisonText.LatencyDelta(now, then, s => s.LatencyP95Ms), comparison.P95),
            Cell(ComparisonText.LatencyDelta(now, then, s => s.LatencyP99Ms), comparison.P99),
            Cell(ComparisonText.LatencyDelta(now, then, s => s.LatencyMaxMs), comparison.Max),
            Cell(ComparisonText.ErrorsDelta(now, then), comparison.Errors));

        static MetricCell Cell(string text, MetricChange change) => new(text, change == MetricChange.Worse);
    }
}

/// <summary>Таблица метрик: сам прогон и, если сравниваем, второй прогон и разница.</summary>
public sealed record MetricsTable(MetricsRow Run, MetricsRow? Other = null, MetricsRow? Difference = null)
{
    public bool HasOther => Other is not null;
    public bool HasDifference => Difference is not null;

    public static string P50Header => Header(Strings.Instance.Root.Common.P50);
    public static string P95Header => Header(Strings.Instance.Root.Common.P95);
    public static string P99Header => Header(Strings.Instance.Root.Common.P99);
    public static string MaxHeader => Header(Strings.Instance.Root.Bench.Max);

    private static string Header(string metric) => Strings.Instance.Root.Bench.LatencyHeader(metric);
}
