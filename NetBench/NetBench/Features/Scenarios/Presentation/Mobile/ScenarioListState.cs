using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;

namespace NetBench.Features.Scenarios.Presentation.Mobile;

public enum ScenarioListStatus
{
    Loading,
    Ready,
    Failure,
}

/// <summary>Иммутабельное состояние мобильного экрана списка сценариев.</summary>
/// <param name="LastRuns">Последний отчёт по каждому сценарию, в том числе несохранённому.</param>
public sealed record ScenarioListState(
    ScenarioListStatus Status,
    IReadOnlyList<LoadScenario> Scenarios,
    IReadOnlyDictionary<Guid, TestRunReport> LastRuns,
    string? Error = null)
{
    public static ScenarioListState Initial { get; } =
        new(ScenarioListStatus.Loading, [], new Dictionary<Guid, TestRunReport>());

    public TestRunReport? LastRunOf(Guid scenarioId) => LastRuns.GetValueOrDefault(scenarioId);

    /// <summary>Сценарии: недавно запускавшиеся первыми, ни разу не запускавшиеся — в конце, по имени.</summary>
    public IReadOnlyList<LoadScenario> Ordered =>
    [
        .. Scenarios
            .OrderByDescending(scenario => LastRunOf(scenario.Id)?.StartedAt ?? DateTime.MinValue)
            .ThenBy(scenario => scenario.Name, StringComparer.CurrentCultureIgnoreCase),
    ];

    /// <summary>
    /// Последние прогоны тестов, которые не сохраняли. Прогоны удалённых сценариев из старых версий сюда не
    /// попадают: их уже удалили.
    /// </summary>
    public IReadOnlyList<TestRunReport> Unsaved =>
    [
        .. LastRuns.Values
            .Where(report => report.Scenario.IsQuickTest && Scenarios.All(s => s.Id != report.Scenario.Id))
            .OrderByDescending(report => report.StartedAt),
    ];

    /// <summary>Показывать нечего — вместо пустого списка сразу форма нового теста.</summary>
    public bool IsEmpty => Status == ScenarioListStatus.Ready && Scenarios.Count == 0 && Unsaved.Count == 0;
}
