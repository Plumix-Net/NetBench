using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using Plumix;
using Plumix.Bloc;

namespace NetBench.Features.Scenarios.Presentation.Mobile;

/// <summary>
/// Стейт-менеджер мобильного экрана списка сценариев.
/// Мобильный аналог desktop-ного <c>ScenarioListViewModel</c>: работает
/// с тем же доменным <see cref="IScenarioRepository"/>, но состояние
/// раздаёт по-Flutter'овски — через Cubit и иммутабельные снапшоты.
/// Дополнительно следит за <see cref="IReportStore"/>: в списке видно, чем кончился последний прогон,
/// а несохранённые тесты существуют только в истории.
/// </summary>
public sealed class ScenarioListCubit : Cubit<ScenarioListState>
{
    private readonly IScenarioRepository _repository;
    private readonly IReportStore _reports;
    private readonly IBaselineStore _baselines;

    public ScenarioListCubit(IScenarioRepository repository, IReportStore reports, IBaselineStore baselines)
        : base(ScenarioListState.Initial)
    {
        _repository = repository;
        _reports = reports;
        _baselines = baselines;
        _reports.Changed += OnReportsChanged;
    }

    public Task LoadAsync(CancellationToken ct = default)
    {
        Emit(State with { Status = ScenarioListStatus.Loading, Error = null });
        return RefreshAsync(ct);
    }

    /// <summary>
    /// Перечитывает список, не сбрасывая экран в состояние загрузки:
    /// pull-to-refresh рисует свой индикатор поверх уже показанных строк.
    /// </summary>
    public async Task RefreshAsync(CancellationToken ct = default)
    {
        try
        {
            var scenarios = await _repository.LoadAllAsync(ct);
            EmitSafe(new ScenarioListState(
                ScenarioListStatus.Ready,
                scenarios,
                LastRuns: SnapshotLastRuns()));
        }
        catch (Exception ex)
        {
            EmitSafe(State with { Status = ScenarioListStatus.Failure, Error = ex.Message });
        }
    }

    /// <summary>
    /// Создаёт или обновляет сценарий (по <see cref="LoadScenario.Id"/>): сначала запись
    /// на диск, затем состояние — строка появляется, только если сценарий сохранён.
    /// </summary>
    /// <returns><c>false</c>, если записать сценарий не удалось.</returns>
    public async Task<bool> SaveScenarioAsync(LoadScenario scenario, CancellationToken ct = default)
    {
        try
        {
            await _repository.SaveAsync(scenario, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return false;
        }

        var scenarios = State.Scenarios.ToList();
        var index = scenarios.FindIndex(s => s.Id == scenario.Id);
        if (index >= 0)
            scenarios[index] = scenario;
        else
            scenarios.Add(scenario);

        EmitSafe(State with { Status = ScenarioListStatus.Ready, Scenarios = scenarios });
        return true;
    }

    /// <summary>
    /// Удаляет сценарий или несохранённый тест вместе с его прогонами и эталоном. Из состояния строка уходит сразу,
    /// до записи на диск: Dismissible уже отыграл анимацию и ждёт, что его выкинут из дерева в этом же кадре. Если
    /// удалить файл не вышло — перечитываем репозиторий, и строка возвращается вместе с прогонами.
    /// </summary>
    /// <returns><c>false</c>, если сценарий удалить не удалось.</returns>
    public async Task<bool> DeleteAsync(Guid scenarioId, CancellationToken ct = default)
    {
        var isSaved = State.Scenarios.Any(s => s.Id == scenarioId);
        EmitSafe(State with
        {
            Scenarios = [.. State.Scenarios.Where(s => s.Id != scenarioId)],
            LastRuns = State.LastRuns.Where(run => run.Key != scenarioId).ToDictionary(),
        });

        try
        {
            if (isSaved)
                await _repository.DeleteAsync(scenarioId, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            await RefreshAsync(CancellationToken.None);
            return false;
        }

        _baselines.Clear(scenarioId);
        _reports.Remove(scenarioId);
        return true;
    }

    public override Task CloseAsync()
    {
        _reports.Changed -= OnReportsChanged;
        return base.CloseAsync();
    }

    // Отчёт сохраняется на UI-потоке (см. BenchCubit), но не полагаемся на это
    private void OnReportsChanged() => EventLoop.ScheduleMicrotask(
        () => EmitSafe(State with { LastRuns = SnapshotLastRuns() }));

    private Dictionary<Guid, TestRunReport> SnapshotLastRuns() =>
        _reports.GetAll().ToDictionary(report => report.Scenario.Id);

    // После await кубит мог быть закрыт (виджет размонтирован) — молча выходим.
    private void EmitSafe(ScenarioListState state)
    {
        if (!IsClosed)
            Emit(state);
    }
}
