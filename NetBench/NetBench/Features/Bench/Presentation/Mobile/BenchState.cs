using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>Идущий прогон. <paramref name="Stats"/> пуст, пока движок не снял первый снапшот.</summary>
/// <param name="Baseline">Эталон с теми же настройками — рядом с живыми цифрами; иначе сравнивать нечего.</param>
public sealed record LiveRun(
    LoadScenario Scenario, TestRunStats? Stats, IReadOnlyList<ChartPoint> Points, TestRunReport? Baseline);

/// <summary>Иммутабельное состояние экрана сценария.</summary>
/// <param name="IsSaved">Сценарий лежит в репозитории; <c>false</c> — тест живёт только в истории прогонов.</param>
/// <param name="Runs">Прогоны сценария, новые первыми, вместе с эталоном.</param>
/// <param name="Selected">Прогон, чей результат открыт; <c>null</c> — сценарий ещё не запускали.</param>
public sealed record BenchState(
    LoadScenario Scenario,
    bool IsSaved,
    IReadOnlyList<TestRunReport> Runs,
    TestRunReport? Selected,
    TestRunReport? Baseline,
    LiveRun? Live = null)
{
    public bool IsRunning => Live is not null;

    public bool IsBaseline(TestRunReport report) => Baseline is not null && Baseline.IsSameRun(report);

    /// <summary>Чем настройки открытого прогона отличаются от нынешних; <c>null</c> — ничем.</summary>
    public string? SettingsDifference => Selected is null ? null : SettingsText.Difference(Selected.Scenario, Scenario);

    /// <summary>Сравнение открытого прогона с эталоном: только у полного и не у самого эталона.</summary>
    public RunComparison? Comparison =>
        Baseline is not null && Selected is not null && !IsBaseline(Selected) && RunComparison.CanBeBaseline(Selected)
            ? new RunComparison(Selected, Baseline)
            : null;
}
