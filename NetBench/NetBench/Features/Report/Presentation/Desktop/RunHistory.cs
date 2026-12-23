using NetBench.Features.TestRun.Domain;

namespace NetBench.Features.Report.Presentation.Desktop;

/// <summary>Прогоны сценария вместе с эталоном — одни и те же в таблице «Прогоны» и в списке «Сравнить с».</summary>
public static class RunHistory
{
    /// <summary>
    /// Новые первыми. Эталон, выпавший из истории, остаётся в конце; после перезапуска он же подменяет свою
    /// запись в истории: у него сохранилась хроника.
    /// </summary>
    public static List<TestRunReport> For(Guid scenarioId, IReportStore reports, IBaselineStore baselines)
    {
        List<TestRunReport> history = [.. reports.GetHistory().Where(r => r.Scenario.Id == scenarioId)];
        if (baselines.Get(scenarioId) is not { } baseline)
            return history;

        var at = history.FindIndex(baseline.IsSameRun);
        if (at < 0)
            history.Add(baseline);
        else
            history[at] = baseline;
        return history;
    }
}
