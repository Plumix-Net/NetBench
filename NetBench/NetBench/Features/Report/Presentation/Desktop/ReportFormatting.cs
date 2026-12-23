using System.Globalization;
using NetBench.Desktop.Controls;
using NetBench.Features.Report.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Report.Presentation.Desktop;

/// <summary>Строка распределения задержек.</summary>
public sealed class LatencyRow(string label, double percentage, string display)
{
    public string Label { get; } = label;
    public double Percentage { get; } = percentage;
    public string Display { get; } = display;
}

/// <summary>Строка таблицы кодов ответов.</summary>
public sealed class StatusRow(StatusCodeBucket bucket, long total)
{
    public string CodeLabel { get; } = ReportText.StatusCode(bucket.StatusCode);
    public string CountText { get; } = bucket.Count.ToString("N0");
    public string PctText { get; } = ReportFormatting.Percent(bucket.Count / (double)Math.Max(total, 1));
    public bool IsError { get; } = bucket.StatusCode is 0 or >= 400;
}

/// <summary>
/// Чем кончился прогон одной фразой: <paramref name="Status"/> — строка сайдбара, <paramref name="Title"/> —
/// заголовок результата.
/// </summary>
public sealed record RunOutcome(string Status, string Title, bool IsError);

/// <summary>Строка таблицы «Запросы без ответа»: причина, что с ней делать и точный текст исключения.</summary>
public sealed class ErrorRow(ErrorBucket bucket, long total)
{
    public string Label { get; } = ErrorText.Label(bucket.Kind);
    public string Hint { get; } = ErrorText.Hint(bucket.Kind);
    public string? Message { get; } = bucket.Message;
    public bool HasMessage => !string.IsNullOrWhiteSpace(Message);
    public string CountText { get; } = bucket.Count.ToString("N0");
    public string PctText { get; } = ReportFormatting.Percent((double)bucket.Count / Math.Max(total, 1));
}

/// <summary>Общее форматирование отчёта для «Стенда» и сайдбара.</summary>
public static class ReportFormatting
{
    public static string Meta(TestRunReport report) => ReportText.Meta(report);

    /// <summary>Когда шёл прогон и сколько успел — под заголовком результата.</summary>
    public static string Summary(TestRunReport report) => Strings.Instance.Root.Bench.ReportSummary(
        $"{report.StartedAt.ToLocalTime():g}",
        report.Summary.TotalRequests.ToString("N0"),
        report.Scenario.Load.ConcurrentUsers.ToString("N0"),
        ErrorText.Bytes(report.Summary.TotalBytesReceived));

    /// <summary>
    /// Задержка в мс или «—», если сервер не ответил ни разу (<see cref="TestRunStats.HasLatency"/>):
    /// нулевая задержка была бы враньём.
    /// </summary>
    public static string Latency(TestRunStats summary, double ms) =>
        summary.HasLatency ? Ms(ms) : Strings.Instance.Root.TestRun.NoValue;

    /// <summary>Миллисекунды: до 10 мс — с десятыми (на быстрых API «0 ms» ничего не говорит), дальше — целыми.</summary>
    public static string Ms(double ms) => ms.ToString(HasTenths(ms) ? "F1" : "F0");

    public static bool HasTenths(double ms) => ms is > 0 and < 10;

    public static IReadOnlyList<ErrorRow> ErrorRows(TestRunReport report) =>
        [.. report.Errors.Select(e => new ErrorRow(e, report.Summary.TotalRequests))];

    /// <summary>Ошибок от 5 % — доля выделяется красным.</summary>
    public static bool HasManyErrors(TestRunStats summary) => summary.ErrorRate >= 0.05;

    public static IReadOnlyList<LatencyRow> LatencyRows(TestRunStats s)
    {
        var max = Math.Max(s.LatencyMaxMs, 1);
        return
        [
            Row(Strings.Instance.Root.Report.LatencyMin, s.LatencyMinMs, max),
            Row(Strings.Instance.Root.Common.P50, s.LatencyP50Ms, max),
            Row(Strings.Instance.Root.Report.LatencyMean, s.LatencyMeanMs, max),
            Row(Strings.Instance.Root.Common.P95, s.LatencyP95Ms, max),
            Row(Strings.Instance.Root.Common.P99, s.LatencyP99Ms, max),
            Row(Strings.Instance.Root.Report.LatencyMax, s.LatencyMaxMs, max),
        ];

        static LatencyRow Row(string label, double ms, double max) =>
            new(label, ms / max * 100,
                Strings.Instance.Root.Report.LatencyValue(Ms(ms)));
    }

    /// <summary>Коды ответов по возрастанию; запросы без ответа — в конце.</summary>
    public static IReadOnlyList<StatusRow> StatusRows(IReadOnlyList<StatusCodeBucket> codes)
    {
        var total = codes.Sum(b => b.Count);
        return [.. codes.OrderBy(b => b.StatusCode == 0 ? int.MaxValue : b.StatusCode).Select(b => new StatusRow(b, total))];
    }

    /// <summary>Доля от 0 до 1 в процентах; ненулевую малую долю не округляем до нуля.</summary>
    public static string Percent(double share)
    {
        var strings = Strings.Instance.Root.Bench;
        var percent = share * 100;
        return percent switch
        {
            0 => strings.PercentValue("0"),
            < 0.1 => strings.PercentValue("<" + 0.1.ToString("0.0")),
            // 99,96 % — это ещё не «100 %»
            > 99.9 and < 100 => strings.PercentValue(99.9.ToString("0.0")),
            _ => strings.PercentValue(percent.ToString("0.#")),
        };
    }

    /// <summary>Ни один запрос не получил ответа; 100 % ответов 500 — другая история, её видно в кодах.</summary>
    public static bool AllFailed(TestRunReport report) =>
        report.Summary.TotalRequests > 0 && report.StatusCodes.All(b => b.StatusCode == 0);

    public static RunOutcome Outcome(TestRunReport report)
    {
        var strings = Strings.Instance.Root.Bench;
        var s = report.Summary;

        if (AllFailed(report))
        {
            return report.Errors is [{ Kind: RequestErrorKind.InvalidRequest }, ..]
                ? new RunOutcome(strings.NotSent, strings.NotSentTitle, IsError: true)
                : new RunOutcome(strings.NoAnswer, strings.NoAnswerTitle, IsError: true);
        }

        if (report.StoppedEarly)
        {
            var (elapsed, duration) = Progress(s.Elapsed, report.Scenario.Load.Duration);
            return new RunOutcome(strings.StoppedStatus(elapsed, duration), strings.StoppedTitle(elapsed, duration), IsError: false);
        }

        if (s.TotalRequests == 0)
            return new RunOutcome(strings.NoRequests, strings.NoRequestsTitle, IsError: false);

        var errors = s.ErrorCount == 0 ? strings.NoErrors : strings.Errors(Percent(s.ErrorRate));
        var title = strings.Outcome(Ms(s.LatencyP95Ms), errors);
        return HasManyErrors(s)
            ? new RunOutcome(errors, title, IsError: true)
            : new RunOutcome(title, title, IsError: false);
    }

    /// <summary>«9 из 20»: сколько секунд прошло и сколько всего.</summary>
    public static (string Elapsed, string Duration) Progress(TimeSpan elapsed, TimeSpan duration) =>
        (Math.Min(Math.Floor(elapsed.TotalSeconds), Math.Floor(duration.TotalSeconds)).ToString("0"),
         duration.TotalSeconds.ToString("0.#"));

    /// <summary>Когда был прогон: сегодняшний — только время, остальные — «22 дек., 18:12».</summary>
    public static string When(DateTime startedAtUtc, DateTime now)
    {
        var local = startedAtUtc.ToLocalTime();
        if (local.Date == now.Date)
            return local.ToString("t");

        var day = CultureInfo.CurrentCulture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
        return $"{local.ToString(day)}, {local:t}";
    }

    /// <summary>
    /// P95 по интервалам — та же линия, что на экране прогона: накопленный P95 сгладил бы всплески.
    /// </summary>
    public static ObservableCollection<ChartPoint> LatencyTimeline(TestRunReport report) =>
        new(FullIntervals(report).Select(LatencyPoint));

    public static ObservableCollection<ChartPoint> RpsTimeline(TestRunReport report) =>
        new(FullIntervals(report).Select(s => new ChartPoint(s.Elapsed.TotalSeconds, s.CurrentRequestsPerSecond)));

    /// <summary>Интервал без единого ответа — разрыв линии: нулевой задержки там не было.</summary>
    public static ChartPoint LatencyPoint(TestRunStats stats) => stats.IntervalLatencyP95Ms > 0
        ? new ChartPoint(stats.Elapsed.TotalSeconds, stats.IntervalLatencyP95Ms)
        : ChartPoint.Gap(stats.Elapsed.TotalSeconds);

    /// <summary>
    /// Последний снапшот движок снимает в момент остановки — через миллисекунды после предыдущего.
    /// «Запросов в секунду» по такому обрывку — случайное число, на графике ему не место.
    /// Не место и интервалам после срока: новых запросов уже нет, отвечают только самые медленные,
    /// и каждый прогон кончался бы ложным всплеском задержки. В итогах отчёта эти ответы учтены.
    /// </summary>
    private static IEnumerable<TestRunStats> FullIntervals(TestRunReport report)
    {
        var previous = TimeSpan.Zero;
        foreach (var stats in report.Timeline)
        {
            var middle = (previous + stats.Elapsed) / 2;
            if (stats.Elapsed - previous >= _shortestInterval && middle < report.Scenario.Load.Duration)
                yield return stats;
            previous = stats.Elapsed;
        }
    }

    // Половина интервала снапшотов движка (250 мс).
    private static readonly TimeSpan _shortestInterval = TimeSpan.FromMilliseconds(125);
}
