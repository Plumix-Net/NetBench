using NetBench.Features.Report.Data;
using NetBench.Features.TestRun.Domain;

namespace NetBench.Localization;

/// <summary>Подписи прогонов на телефоне: чем кончился и когда был.</summary>
public static class RunText
{
    /// <summary>Чем кончился прогон — строкой списка; <c>IsError</c> — показать красным.</summary>
    public static (string Text, bool IsError) RunLine(this Strings strings, TestRunReport report)
    {
        var stats = report.Summary;
        if (ReportFormatting.AllFailed(report))
        {
            return report.Errors is [var top, ..]
                ? (strings.Mobile.NoAnswerRow(LowerFirst(ErrorText.Label(top.Kind))), true)
                : (strings.Mobile.NoAnswerTitle, true);
        }

        if (report.StoppedEarly)
            return (strings.Mobile.StoppedAfter(Elapsed(report)), false);

        var latency = ReportFormatting.Ms(stats.LatencyP95Ms);
        return ReportFormatting.HasManyErrors(stats)
            ? (strings.Mobile.OutcomeFailing(ReportFormatting.Percent(stats.ErrorRate), latency), true)
            : (ReportFormatting.Outcome(report).Title, false);
    }

    /// <summary>Сколько секунд шёл прогон: «3,5».</summary>
    public static string Elapsed(TestRunReport report) =>
        report.Summary.Elapsed.TotalSeconds.ToString("0.#");

    /// <summary>В списке сценариев: сегодня — «13:10», вчера — «вчера», раньше — «21 дек.».</summary>
    public static string ShortWhen(this Strings strings, TestRunReport report)
    {
        var at = report.StartedAt.ToLocalTime();
        return DaysAgo(at) switch
        {
            0 => at.ToString("t", DisplayCulture.Current),
            1 => strings.Mobile.Yesterday,
            _ => at.ToString(DayPattern().Replace("MMMM", "MMM", StringComparison.Ordinal), DisplayCulture.Current),
        };
    }

    /// <summary>Под заголовком результата: «Сегодня в 13:10», «21 декабря в 18:32».</summary>
    public static string LongWhen(this Strings strings, TestRunReport report) =>
        When(report, strings.Mobile.TodayAt, strings.Mobile.YesterdayAt, strings.Mobile.DateAt);

    /// <summary>В списке прогонов: «Сегодня, 13:10».</summary>
    public static string RowWhen(this Strings strings, TestRunReport report) =>
        When(report, strings.Mobile.TodayRow, strings.Mobile.YesterdayRow, strings.Mobile.DateRow);

    /// <summary>Подсказки причин написаны как продолжение фразы — отдельному предложению нужны заглавная и точка.</summary>
    public static string Sentence(string text) => text.Length == 0
        ? text
        : string.Concat(text[..1].ToUpper(DisplayCulture.Current), text.AsSpan(1), text[^1] is '.' or '?' or '!' ? "" : ".");

    private static string When(
        TestRunReport report, Func<string, string> today, Func<string, string> yesterday, Func<string, string, string> date)
    {
        var at = report.StartedAt.ToLocalTime();
        var time = at.ToString("t", DisplayCulture.Current);
        return DaysAgo(at) switch
        {
            0 => today(time),
            1 => yesterday(time),
            _ => date(
                at.ToString(at.Year == DateTime.Now.Year ? DayPattern() : "D", DisplayCulture.Current), time),
        };
    }

    private static string DayPattern() => DisplayCulture.Current.DateTimeFormat.MonthDayPattern;

    private static int DaysAgo(DateTime local) => (DateTime.Now.Date - local.Date).Days;

    // «Соединение отклонено» → «соединение отклонено», но «DNS…» и «TLS…» остаются как есть.
    private static string LowerFirst(string text) => text.Length > 1 && char.IsLower(text[1])
        ? string.Concat(text[..1].ToLower(DisplayCulture.Current), text.AsSpan(1))
        : text;
}
