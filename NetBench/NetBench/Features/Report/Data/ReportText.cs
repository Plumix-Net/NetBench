using System.Globalization;
using System.Net;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Report.Data;

/// <summary>Общие подписи отчёта — для экранов и экспорта.</summary>
public static class ReportText
{
    /// <summary>Когда и сколько шёл прогон; у остановленного — сколько из заданного времени.</summary>
    public static string Meta(TestRunReport report)
    {
        var date = report.StartedAt.ToLocalTime().ToString("g");
        return report.StoppedEarly
            ? StoppedMeta(Strings.Instance.Root, report, date, CultureInfo.CurrentCulture)
            : Strings.Instance.Root.Report.Meta(date, report.Summary.Elapsed.TotalSeconds.ToString("F0"));
    }

    public static string StoppedMeta(Strings strings, TestRunReport report, string date, CultureInfo culture) =>
        strings.Report.MetaStopped(
            date,
            report.Summary.Elapsed.TotalSeconds.ToString("F1", culture),
            report.Scenario.Load.Duration.TotalSeconds.ToString("0.#", culture));

    /// <summary>«503 Service Unavailable»; у незнакомых кодов — только число, код 0 — сервер не ответил.</summary>
    public static string StatusCode(int code)
    {
        if (code == 0)
            return Strings.Instance.Root.Bench.NoResponse;

        using var response = new HttpResponseMessage((HttpStatusCode)code);
        return string.IsNullOrEmpty(response.ReasonPhrase) ? code.ToString() : $"{code} {response.ReasonPhrase}";
    }
}
