using NetBench.Features.Scenarios.Domain;

namespace NetBench.Localization;

public static class ScenarioDisplayName
{
    /// <summary>
    /// Имя сценария для UI: несохранённый тест — на текущем языке (а не на том, что был при запуске),
    /// у безымянного — локализованная заглушка, а не пустая строка.
    /// </summary>
    public static string DisplayNameOf(this Strings strings, LoadScenario scenario) =>
        scenario.IsQuickTest
            ? strings.Mobile.UntitledTest
            : string.IsNullOrWhiteSpace(scenario.Name)
                ? strings.Scenarios.Unnamed
                : scenario.Name;

    /// <summary>«15 с», «1 мин», «5 мин» — подпись длительности.</summary>
    public static string DurationLabel(this Strings strings, TimeSpan duration) =>
        duration < TimeSpan.FromMinutes(1)
            ? strings.Mobile.DurationSeconds(duration.TotalSeconds.ToString("0.#", DisplayCulture.Current))
            : strings.Mobile.DurationMinutes(duration.TotalMinutes.ToString("0.#", DisplayCulture.Current));

    // Внутри строки единица не должна уехать на следующую: «20» / «с».
    private static string UnbrokenDuration(this Strings strings, TimeSpan duration) =>
        strings.DurationLabel(duration).Replace(' ', '\u00A0');

    /// <summary>«50 пользователей, 20 с».</summary>
    public static string LoadLabel(this Strings strings, LoadConfig load) =>
        $"{strings.Mobile.UserCount(load.ConcurrentUsers)}, {strings.UnbrokenDuration(load.Duration)}";

    /// <summary>«GET, 50 пользователей, 20 с»; вместо метода у нескольких запросов — «3 шага».</summary>
    public static string RequestLabel(this Strings strings, LoadScenario scenario) => strings.Mobile.LoadLine(
        scenario.EffectiveSteps is [var step] ? step.Method : strings.Bench.StepCount(scenario.EffectiveSteps.Count),
        strings.Mobile.UserCount(scenario.Load.ConcurrentUsers),
        strings.UnbrokenDuration(scenario.Load.Duration));

    /// <summary>«GET https://api.shop.dev/orders»; у нескольких шагов — общий адрес.</summary>
    public static string AddressLabel(this LoadScenario scenario) => scenario.EffectiveSteps is [var step]
        ? $"{step.Method} {TargetUrl.Combine(scenario.Target, step.Path)}"
        : scenario.Target;

    /// <summary>«1 заголовок, без тела»; ничего не добавлено — «Нет».</summary>
    public static string PayloadLabel(this Strings strings, RequestStep step) => step.HasPayload
        ? $"{strings.Bench.HeaderCount(step.Headers.Count)}, {(string.IsNullOrEmpty(step.Body) ? strings.Bench.NoBody : strings.Bench.WithBody)}"
        : strings.Mobile.NoPayload;
}
