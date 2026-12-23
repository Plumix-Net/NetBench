using NetBench.Features.TestRun.Domain;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetBench.Localization;

namespace NetBench.Features.Report.Data;

/// <summary>Экспорт отчёта прогона в JSON/CSV/HTML. Чистые функции — без файловой системы.</summary>
public static class ReportExporter
{
    public static string ToJson(TestRunReport report)
    {
        var s = report.Summary;
        var dto = new ReportExportDto(
            ScenarioName: report.Scenario.Name,
            Target: report.Scenario.Target,
            StartedAt: report.StartedAt,
            FinishedAt: report.FinishedAt,
            DurationSeconds: Math.Round(s.Elapsed.TotalSeconds, 1),
            StoppedEarly: report.StoppedEarly,
            RequestsPerSecond: Math.Round(s.RequestsPerSecond, 1),
            TotalRequests: s.TotalRequests,
            ErrorCount: s.ErrorCount,
            ErrorRatePercent: Math.Round(s.ErrorRate * 100, 2),
            TotalBytesReceived: s.TotalBytesReceived,
            LatencyMs: new LatencyDto(
                Min: Round(s.LatencyMinMs),
                P50: Round(s.LatencyP50Ms),
                Mean: Round(s.LatencyMeanMs),
                P95: Round(s.LatencyP95Ms),
                P99: Round(s.LatencyP99Ms),
                Max: Round(s.LatencyMaxMs)),
            StatusCodes: [.. report.StatusCodes.Select(b => new StatusCodeDto(b.StatusCode, b.Count))],
            Errors: [.. report.Errors.Select(e => new ErrorDto(ErrorText.Id(e.Kind), e.Count, e.Message))]);

        return JsonSerializer.Serialize(dto, ReportExportJsonContext.Default.ReportExportDto);
    }

    public static string ToCsv(TestRunReport report)
    {
        var s = report.Summary;
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();

        sb.AppendLine("metric,value");
        sb.AppendLine($"scenario,{Escape(report.Scenario.Name)}");
        sb.AppendLine($"target,{Escape(report.Scenario.Target)}");
        sb.AppendLine($"started_at,{report.StartedAt.ToString("O", inv)}");
        sb.AppendLine($"finished_at,{report.FinishedAt.ToString("O", inv)}");
        sb.AppendLine($"duration_s,{s.Elapsed.TotalSeconds.ToString("F1", inv)}");
        sb.AppendLine($"stopped_early,{(report.StoppedEarly ? "true" : "false")}");
        sb.AppendLine($"rps,{s.RequestsPerSecond.ToString("F1", inv)}");
        sb.AppendLine($"total_requests,{s.TotalRequests.ToString(inv)}");
        sb.AppendLine($"error_count,{s.ErrorCount.ToString(inv)}");
        sb.AppendLine($"error_rate_pct,{(s.ErrorRate * 100).ToString("F2", inv)}");
        sb.AppendLine($"bytes_received,{s.TotalBytesReceived.ToString(inv)}");
        sb.AppendLine($"latency_min_ms,{s.LatencyMinMs.ToString("F1", inv)}");
        sb.AppendLine($"latency_p50_ms,{s.LatencyP50Ms.ToString("F1", inv)}");
        sb.AppendLine($"latency_mean_ms,{s.LatencyMeanMs.ToString("F1", inv)}");
        sb.AppendLine($"latency_p95_ms,{s.LatencyP95Ms.ToString("F1", inv)}");
        sb.AppendLine($"latency_p99_ms,{s.LatencyP99Ms.ToString("F1", inv)}");
        sb.AppendLine($"latency_max_ms,{s.LatencyMaxMs.ToString("F1", inv)}");

        sb.AppendLine();
        sb.AppendLine("status_code,count");
        foreach (var bucket in report.StatusCodes)
            sb.AppendLine($"{bucket.StatusCode.ToString(inv)},{bucket.Count.ToString(inv)}");

        if (report.Errors.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("error,count,message");
            foreach (var error in report.Errors)
                sb.AppendLine($"{ErrorText.Id(error.Kind)},{error.Count.ToString(inv)},{Escape(error.Message ?? string.Empty)}");
        }

        return sb.ToString();
    }

    public static string ToHtml(TestRunReport report)
    {
        var s = report.Summary;
        var inv = CultureInfo.InvariantCulture;
        var strings = Strings.Instance.Root;
        var culture = Strings.SupportedCultures.FirstOrDefault(candidate =>
                candidate.Equals(CultureInfo.CurrentUICulture))
            ?? Strings.SupportedCultures.FirstOrDefault(candidate =>
                candidate.TwoLetterISOLanguageName == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
            ?? Strings.BaseCulture;

        var statusRows = new StringBuilder();
        foreach (var bucket in report.StatusCodes)
        {
            var pct = s.TotalRequests > 0 ? bucket.Count * 100.0 / s.TotalRequests : 0;
            statusRows.Append(inv,
                $"<tr><td>{(bucket.StatusCode == 0 ? "000" : bucket.StatusCode.ToString(inv))}</td>" +
                $"<td>{bucket.Count.ToString("N0", inv)}</td><td>{pct.ToString("F1", inv)}" +
                $"{Html(strings.Common.Percent)}</td></tr>");
        }

        var errorSection = new StringBuilder();
        if (report.Errors.Count > 0)
        {
            errorSection.Append(inv,
                $"<h2>{Html(strings.Report.ErrorsSection)}</h2><table><tr><th>{Html(strings.Report.Html.Reason)}</th>" +
                $"<th>{Html(strings.Report.Html.Count)}</th><th>{Html(strings.Report.Html.Details)}</th></tr>");
            foreach (var error in report.Errors)
            {
                errorSection.Append(inv,
                    $"<tr><td>{Html(ErrorText.Label(error.Kind))}</td><td>{error.Count.ToString("N0", inv)}</td>" +
                    $"<td>{Html(ErrorText.Hint(error.Kind))}<div class=\"meta mono\">{Html(error.Message ?? string.Empty)}</div></td></tr>");
            }

            errorSection.Append("</table>");
        }

        // Палитра — Desktop/Themes/Colors.axaml; тема — как у читателя.
        return $$"""
            <!DOCTYPE html>
            <html lang="{{culture.Name}}">
            <head>
            <meta charset="utf-8">
            <title>NetBench · {{Html(report.Scenario.Name)}}</title>
            <style>
            :root{color-scheme:light dark;--bg:#fff;--text:#18181A;--mid:#48484D;--dim:#66666C;--line:#DDDDE0;--err:#BF2F1C}
            @media (prefers-color-scheme:dark){:root{--bg:#1D1D1F;--text:#F2F2F3;--mid:#BDBDC2;--dim:#A0A0A6;--line:#3A3A3D;--err:#FF8370} }
            body{background:var(--bg);color:var(--text);font:13px/1.5 Inter,system-ui,sans-serif;font-variant-numeric:tabular-nums;margin:0;padding:32px}
            .mono{font-family:'JetBrains Mono',SF Mono,Menlo,Consolas,monospace}
            h1{font-size:20px;font-weight:600;margin:0 0 4px}
            .target{color:var(--mid)}
            .meta{color:var(--dim);font-size:12px;margin-top:6px}
            .cards{display:grid;grid-template-columns:repeat(5,1fr);gap:16px;margin:22px 0;padding:12px 0;border:solid var(--line);border-width:1px 0}
            .card .l{font-size:12px;color:var(--dim)}
            .card .v{font-size:22px;font-weight:600}
            .card .v span{font-size:14px;font-weight:400;margin-left:4px}
            .err{color:var(--err)}
            table{border-collapse:collapse;min-width:420px}
            th,td{text-align:left;padding:8px 24px 8px 0;border-bottom:1px solid var(--line)}
            th{color:var(--dim);font-size:12px;font-weight:400}
            h2{font-size:13px;font-weight:600;margin:26px 0 4px}
            </style>
            </head>
            <body>
            <h1>{{Html(report.Scenario.Name)}}</h1>
            <div class="target mono">{{Html(report.Scenario.Target)}}</div>
            <div class="meta mono">{{Html(ReportText.Meta(report))}}</div>
            <div class="cards">
            <div class="card"><div class="l">{{Html(strings.Common.Rps)}}</div><div class="v">{{s.RequestsPerSecond.ToString("N0", inv)}}</div></div>
            <div class="card"><div class="l">{{Html(strings.Common.P50)}}</div><div class="v">{{s.LatencyP50Ms.ToString("F0", inv)}}<span>{{Html(strings.Common.MillisecondsShort)}}</span></div></div>
            <div class="card"><div class="l">{{Html(strings.Common.P95)}}</div><div class="v">{{s.LatencyP95Ms.ToString("F0", inv)}}<span>{{Html(strings.Common.MillisecondsShort)}}</span></div></div>
            <div class="card"><div class="l">{{Html(strings.Common.P99)}}</div><div class="v">{{s.LatencyP99Ms.ToString("F0", inv)}}<span>{{Html(strings.Common.MillisecondsShort)}}</span></div></div>
            <div class="card"><div class="l">{{Html(strings.Report.Html.Errors)}}</div><div class="v{{(s.ErrorRate >= 0.05 ? " err" : "")}}">{{(s.ErrorRate * 100).ToString("F1", inv)}}<span>{{Html(strings.Common.Percent)}}</span></div></div>
            </div>
            <h2>{{Html(strings.Report.Html.ResponseCodes)}}</h2>
            <table><tr><th>{{Html(strings.Report.Html.Code)}}</th><th>{{Html(strings.Report.Html.Count)}}</th><th>{{Html(strings.Common.Percent)}}</th></tr>{{statusRows}}</table>
            {{errorSection}}
            </body>
            </html>
            """;
    }

    private static double Round(double ms) => Math.Round(ms, 1);

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    private static string Html(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}

public sealed record ReportExportDto(
    string ScenarioName,
    string Target,
    DateTime StartedAt,
    DateTime FinishedAt,
    double DurationSeconds,
    bool StoppedEarly,
    double RequestsPerSecond,
    long TotalRequests,
    long ErrorCount,
    double ErrorRatePercent,
    long TotalBytesReceived,
    LatencyDto LatencyMs,
    IReadOnlyList<StatusCodeDto> StatusCodes,
    IReadOnlyList<ErrorDto> Errors);

public sealed record LatencyDto(double Min, double P50, double Mean, double P95, double P99, double Max);

public sealed record StatusCodeDto(int Code, long Count);

public sealed record ErrorDto(string Kind, long Count, string? Message);

// Source-generated сериализация — рефлексия ломает trimming на мобильных таргетах.
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ReportExportDto))]
internal sealed partial class ReportExportJsonContext : JsonSerializerContext;
