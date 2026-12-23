using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;

namespace NetBench.Features.Report.Domain;

/// <summary>Чем отличались условия двух прогонов.</summary>
[Flags]
public enum ConditionDifference
{
    None = 0,

    /// <summary>Методы и адреса запросов.</summary>
    Requests = 1,

    /// <summary>Заголовки или тело.</summary>
    Payload = 2,

    Users = 4,
    Duration = 8,
    RampUp = 16,
    Pause = 32,

    /// <summary>Один из прогонов остановлен раньше срока.</summary>
    Elapsed = 64,
}

public enum MetricChange
{
    /// <summary>Не изменилось или изменилось в пределах обычного разброса.</summary>
    None,
    Better,
    Worse,
}

/// <summary>
/// Разница прогона с другим. <see cref="Change"/> говорит, стало ли заметно лучше или хуже, — но только если
/// условия были одинаковы: вдвое меньше пользователей — и задержка ниже сама собой.
/// </summary>
public sealed class RunComparison
{
    /// <summary>Меньшая разница RPS и задержек — обычный разброс от прогона к прогону.</summary>
    private const double NoticeableShare = 0.1;

    /// <summary>На быстрых API десятая доля — это микросекунды.</summary>
    private const double NoticeableMs = 1;

    /// <summary>0,1 процентного пункта ошибок: их в норме нет совсем.</summary>
    private const double NoticeableErrors = 0.001;

    public TestRunReport Run { get; }
    public TestRunReport Other { get; }

    public ConditionDifference Conditions { get; }

    /// <summary>Условия одинаковы и оба прогона дошли до конца — разницу можно оценивать.</summary>
    public bool IsRated { get; }

    public MetricChange Rps { get; }
    public MetricChange P50 { get; }
    public MetricChange P95 { get; }
    public MetricChange P99 { get; }
    public MetricChange Max { get; }
    public MetricChange Errors { get; }

    public RunComparison(TestRunReport run, TestRunReport other)
    {
        Run = run;
        Other = other;
        Conditions = Difference(run.Scenario, other.Scenario);
        if (run.StoppedEarly || other.StoppedEarly)
            Conditions |= ConditionDifference.Elapsed;
        IsRated = Conditions == ConditionDifference.None && CanBeBaseline(run) && CanBeBaseline(other);
        if (!IsRated)
            return;

        TestRunStats now = run.Summary, then = other.Summary;
        Rps = Change(then.RequestsPerSecond - now.RequestsPerSecond, then.RequestsPerSecond);
        P50 = Latency(now.LatencyP50Ms, then.LatencyP50Ms);
        P95 = Latency(now.LatencyP95Ms, then.LatencyP95Ms);
        P99 = Latency(now.LatencyP99Ms, then.LatencyP99Ms);
        Max = Latency(now.LatencyMaxMs, then.LatencyMaxMs);
        Errors = (now.ErrorRate - then.ErrorRate) switch
        {
            >= NoticeableErrors - 1e-9 => MetricChange.Worse,
            <= -NoticeableErrors + 1e-9 => MetricChange.Better,
            _ => MetricChange.None,
        };
    }

    /// <summary>Эталон — прогон, дошедший до конца, на который сервер отвечал.</summary>
    public static bool CanBeBaseline(TestRunReport report) => !report.StoppedEarly && report.Summary.HasLatency;

    /// <summary>
    /// Условия сравниваем по тому, что уходило на сервер: адрес с путём внутри и тот же путь отдельным
    /// шагом — один и тот же запрос. Имя сценария не считается.
    /// </summary>
    public static ConditionDifference Difference(LoadScenario now, LoadScenario then)
    {
        var (steps, otherSteps) = (now.EffectiveSteps, then.EffectiveSteps);
        var result = ConditionDifference.None;

        if (!steps.Select(s => (s.Method, TargetUrl.Combine(now.Target, s.Path)))
                .SequenceEqual(otherSteps.Select(s => (s.Method, TargetUrl.Combine(then.Target, s.Path)))))
            result |= ConditionDifference.Requests;
        if (steps.Count == otherSteps.Count
                ? !steps.Zip(otherSteps).All(pair => pair.First.HasSamePayload(pair.Second))
                : steps.Concat(otherSteps).Any(s => s.HasPayload))
            result |= ConditionDifference.Payload;
        if (now.Load.ConcurrentUsers != then.Load.ConcurrentUsers)
            result |= ConditionDifference.Users;
        if (now.Load.Duration != then.Load.Duration)
            result |= ConditionDifference.Duration;
        if (now.Load.RampUp != then.Load.RampUp)
            result |= ConditionDifference.RampUp;
        if (now.Load.ThinkTime != then.Load.ThinkTime)
            result |= ConditionDifference.Pause;
        return result;
    }

    private static MetricChange Latency(double now, double then) => Change(now - then, then, NoticeableMs);

    /// <param name="worsening">Насколько стало хуже: рост задержки или падение RPS; меньше нуля — лучше.</param>
    /// <param name="before">Значение, с которым сравниваем.</param>
    /// <param name="minimum">Меньшую разницу не замечаем, какую бы долю она ни составляла.</param>
    private static MetricChange Change(double worsening, double before, double minimum = 0)
    {
        var size = Math.Abs(worsening);
        if (size == 0 || size < minimum || size < before * NoticeableShare)
            return MetricChange.None;
        return worsening > 0 ? MetricChange.Worse : MetricChange.Better;
    }
}
