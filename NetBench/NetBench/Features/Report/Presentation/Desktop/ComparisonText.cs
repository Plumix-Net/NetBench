using NetBench.Features.Report.Domain;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Report.Presentation.Desktop;

/// <summary>Строка таблицы «Что отличалось»: значение у этого прогона и у второго.</summary>
public sealed record ConditionRow(string Label, string Value, string OtherValue, bool IsAddress = false);

/// <summary>Сравнение прогонов словами и числами: заголовок-вывод, разница и отличия условий.</summary>
public static class ComparisonText
{
    // ---- Разница ----

    public static string RpsDelta(TestRunStats now, TestRunStats then)
    {
        if (then.RequestsPerSecond <= 0)
            return Strings.Instance.Root.TestRun.NoValue;

        var percent = (now.RequestsPerSecond / then.RequestsPerSecond - 1) * 100;
        return Signed(percent, Math.Abs(percent) < 10 ? 1 : 0, Strings.Instance.Root.Bench.PercentValue);
    }

    /// <summary>
    /// Разница показанных чисел, а не точных: 50 и 44 — это «+6», даже если на самом деле 50,4 и 43,6.
    /// </summary>
    public static string LatencyDelta(TestRunStats now, TestRunStats then, Func<TestRunStats, double> metric)
    {
        if (!now.HasLatency || !then.HasLatency)
            return Strings.Instance.Root.TestRun.NoValue;

        var (value, digits) = Shown(metric(now));
        var (other, otherDigits) = Shown(metric(then));
        return Signed(value - other, Math.Max(digits, otherDigits), text => text);

        static (double Value, int Digits) Shown(double ms) =>
            ReportFormatting.HasTenths(ms) ? (Math.Round(ms, 1), 1) : (Math.Round(ms), 0);
    }

    public static string ErrorsDelta(TestRunStats now, TestRunStats then) =>
        Signed((now.ErrorRate - then.ErrorRate) * 100, 1, Strings.Instance.Root.Bench.PercentagePoints);

    private static string Signed(double value, int digits, Func<string, string> format)
    {
        var rounded = Math.Round(value, digits);
        var text = Math.Abs(rounded).ToString(digits == 0 ? "N0" : "0.#");
        return rounded switch
        {
            0 => format(text),
            > 0 => "+" + format(text),
            _ => "\u2212" + format(text),
        };
    }

    // ---- Вывод ----

    /// <summary>
    /// Заголовок результата: что стало хуже, а если ничего — что стало лучше. Не больше двух фактов,
    /// остальное есть в строке «Разница». Максимум сюда не попадает: это один запрос из тысяч.
    /// </summary>
    public static string Verdict(RunComparison comparison, bool withBaseline)
    {
        var strings = Strings.Instance.Root.Bench;
        if (!comparison.IsRated)
            return strings.ConditionsDiffer;

        var facts = Facts(comparison, MetricChange.Worse);
        if (facts.Count == 0)
            facts = Facts(comparison, MetricChange.Better);
        if (facts.Count == 0)
            return withBaseline ? strings.NoDifference : strings.NoDifferenceRun;
        return string.Join(", ", facts.Take(2));
    }

    private static List<string> Facts(RunComparison c, MetricChange change)
    {
        var strings = Strings.Instance.Root.Bench;
        var common = Strings.Instance.Root.Common;
        var worse = change == MetricChange.Worse;
        TestRunStats now = c.Run.Summary, then = c.Other.Summary;
        var facts = new List<string>();

        if (c.Errors == change)
        {
            var value = Unsigned(ErrorsDelta(now, then));
            facts.Add(worse ? strings.ErrorsUp(value) : strings.ErrorsDown(value));
        }

        var latencyNamed = false;
        AddLatency(c.P95, common.P95, s => s.LatencyP95Ms);
        AddLatency(c.P99, common.P99, s => s.LatencyP99Ms);
        // Медиана — только когда хвост на месте: обычно она растёт вместе с ним.
        if (!latencyNamed)
            AddLatency(c.P50, common.P50, s => s.LatencyP50Ms);

        if (c.Rps == change)
        {
            var value = Unsigned(RpsDelta(now, then));
            var fact = worse ? strings.RpsDown(value) : strings.RpsUp(value);
            facts.Add(fact);
        }

        return facts;

        void AddLatency(MetricChange metricChange, string name, Func<TestRunStats, double> metric)
        {
            if (metricChange != change)
                return;

            var value = Unsigned(LatencyDelta(now, then, metric));
            facts.Add((worse, latencyNamed) switch
            {
                (true, false) => strings.LatencyUp(name, value),
                (true, true) => strings.LatencyUpAlso(name, value),
                (false, false) => strings.LatencyDown(name, value),
                (false, true) => strings.LatencyDownAlso(name, value),
            });
            latencyNamed = true;
        }

        static string Unsigned(string delta) => delta.TrimStart('+', '\u2212');
    }

    // ---- Условия ----

    public static IReadOnlyList<ConditionRow> Conditions(RunComparison comparison)
    {
        var strings = Strings.Instance.Root.Bench;
        LoadScenario now = comparison.Run.Scenario, then = comparison.Other.Scenario;
        var rows = new List<ConditionRow>();

        if (Differs(ConditionDifference.Requests))
        {
            var single = now.EffectiveSteps.Count == 1 && then.EffectiveSteps.Count == 1;
            var pathOnly = SameHost(now.Target, then.Target);
            rows.Add(new ConditionRow(single ? strings.Address : strings.Steps,
                Requests(now, pathOnly), Requests(then, pathOnly), IsAddress: true));
        }

        if (Differs(ConditionDifference.Payload))
        {
            // Сами значения не показываем: в заголовках бывают токены.
            var (value, other) = (Payload(now), Payload(then));
            rows.Add(new ConditionRow(strings.HeadersAndBody, value, value == other ? strings.OtherContent(other) : other));
        }

        if (Differs(ConditionDifference.Users))
            Add(strings.Users, s => s.Load.ConcurrentUsers.ToString("N0"));
        if (Differs(ConditionDifference.Duration))
            Add(strings.Duration, s => Seconds(s.Load.Duration));
        if (Differs(ConditionDifference.RampUp))
            Add(strings.RampUp, s => Seconds(s.Load.RampUp));
        if (Differs(ConditionDifference.Pause))
            Add(strings.Pause, s => Strings.Instance.Root.Report.LatencyValue(s.Load.ThinkTime.TotalMilliseconds.ToString("0.#")));
        if (Differs(ConditionDifference.Elapsed))
            rows.Add(new ConditionRow(strings.Elapsed, Elapsed(comparison.Run), Elapsed(comparison.Other)));
        return rows;

        bool Differs(ConditionDifference condition) => comparison.Conditions.HasFlag(condition);

        void Add(string label, Func<LoadScenario, string> value) => rows.Add(new ConditionRow(label, value(now), value(then)));

        string Seconds(TimeSpan time) => strings.SecondsValue(time.TotalSeconds.ToString("0.#"));

        string Elapsed(TestRunReport report)
        {
            var (elapsed, duration) = ReportFormatting.Progress(report.Summary.Elapsed, report.Scenario.Load.Duration);
            return strings.ElapsedValue(report.StoppedEarly ? elapsed : duration, duration);
        }
    }

    /// <summary>«GET /api/orders» по строке на шаг; хост — только если он разный.</summary>
    private static string Requests(LoadScenario scenario, bool pathOnly) => string.Join('\n', scenario.EffectiveSteps.Select(step =>
    {
        var url = TargetUrl.Combine(scenario.Target, step.Path);
        return $"{step.Method} {(pathOnly && Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.PathAndQuery : url)}";
    }));

    private static bool SameHost(string target, string other) =>
        Uri.TryCreate(target, UriKind.Absolute, out var a) &&
        Uri.TryCreate(other, UriKind.Absolute, out var b) &&
        Uri.Compare(a, b, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    private static string Payload(LoadScenario scenario)
    {
        var strings = Strings.Instance.Root.Bench;
        var hasBody = scenario.Requests.Any(step => !string.IsNullOrEmpty(step.Body));
        return $"{strings.HeaderCount(scenario.Requests.Sum(step => step.Headers.Count))}, {(hasBody ? strings.WithBody : strings.NoBody)}";
    }
}
