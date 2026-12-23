namespace NetBench.Features.TestRun.Domain;

/// <summary>
/// Эталоны сценариев — прогоны, с которыми сравнивают новые, по одному на сценарий. Лежат отдельно от
/// истории: эталон переживает и её глубину, и перезапуск — вместе с хроникой, то есть с графиками.
/// </summary>
public interface IBaselineStore
{
    TestRunReport? Get(Guid scenarioId);

    /// <summary>Сделать прогон эталоном его сценария вместо прежнего.</summary>
    void Set(TestRunReport report);

    void Clear(Guid scenarioId);
}
