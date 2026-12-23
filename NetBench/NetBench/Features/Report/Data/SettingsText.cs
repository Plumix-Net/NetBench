using NetBench.Features.Scenarios.Domain;
using NetBench.Localization;

namespace NetBench.Features.Report.Data;

/// <summary>Чем настройки прошлого прогона отличаются от нынешних — одной строкой.</summary>
public static class SettingsText
{
    /// <summary>С какими настройками шёл прогон — только те, что отличаются от нынешних; null — отличий нет.</summary>
    public static string? Difference(LoadScenario then, LoadScenario now)
    {
        if (then.HasSameSettings(now))
            return null;

        var strings = Strings.Instance.Root.Bench;
        var parts = new List<string>();
        if (then.Target != now.Target)
            parts.Add(then.Target);
        if (!then.HasSameRequests(now.Requests))
            parts.Add(strings.DiffRequest);
        if (then.Load.ConcurrentUsers != now.Load.ConcurrentUsers)
            parts.Add(strings.DiffUsers(then.Load.ConcurrentUsers.ToString("N0")));
        if (then.Load.Duration != now.Load.Duration)
            parts.Add(strings.DiffDuration(then.Load.Duration.TotalSeconds.ToString("0.#")));
        if (then.Load.RampUp != now.Load.RampUp)
            parts.Add(strings.DiffRampUp(then.Load.RampUp.TotalSeconds.ToString("0.#")));
        if (then.Load.ThinkTime != now.Load.ThinkTime)
            parts.Add(strings.DiffPause(then.Load.ThinkTime.TotalMilliseconds.ToString("0.#")));
        return string.Join(", ", parts);
    }
}
