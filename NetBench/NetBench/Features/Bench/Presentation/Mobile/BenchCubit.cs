using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using Plumix;
using Plumix.Bloc;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>
/// Стейт-менеджер экрана сценария — мобильный аналог <c>BenchViewModel</c>: настройки, прогоны, эталон и идущий
/// прогон. Снапшоты движка приходят из фоновых потоков и попадают в состояние через <see cref="EventLoop"/>.
/// </summary>
public sealed class BenchCubit : Cubit<BenchState>
{
    private readonly IReportStore _reports;
    private readonly IBaselineStore _baselines;
    private ActiveRun? _run;

    public BenchCubit(LoadScenario scenario, bool isSaved, IReportStore reports, IBaselineStore baselines)
        : base(new BenchState(MobileLoadLimits.Apply(scenario), isSaved, [], null, null))
    {
        _reports = reports;
        _baselines = baselines;
        RefreshRuns(reports.GetLatest(scenario.Id));
    }

    // ---- Прогон ----

    public void Start()
    {
        if (_run is not null || IsClosed)
            return;

        // С телефона нагрузка всегда в пределах лимитов — какой бы сценарий ни пришёл.
        var scenario = MobileLoadLimits.Apply(State.Scenario);
        var baseline = State.Baseline is { } saved
            && RunComparison.Difference(scenario, saved.Scenario) == ConditionDifference.None
                ? saved
                : null;

        // Движок одноразовый: на каждый прогон свой.
        var run = new ActiveRun(new LoadEngine(), new CancellationTokenSource());
        run.Engine.StatsUpdated += stats => EventLoop.ScheduleMicrotask(() => ApplyStats(run, stats));
        run.Engine.RunCompleted += report => run.Report = report;

        _run = run;
        Emit(State with { Live = new LiveRun(scenario, null, [], baseline) });
        _ = RunAsync(run, scenario);
    }

    private async Task RunAsync(ActiveRun run, LoadScenario scenario)
    {
        try
        {
            await run.Engine.RunAsync(scenario, run.Cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // «Остановить» или движок сам остановил прогон (битый запрос) — отчёт уже пришёл через RunCompleted
        }
        catch (ArgumentException)
        {
            // Негодный адрес: прогон не начался. Сюда не попадаем — адрес проверяет форма.
        }
        finally
        {
            EventLoop.ScheduleMicrotask(() => Complete(run));
            await run.Engine.DisposeAsync();
        }
    }

    public void Stop() => _run?.Cancellation.Cancel();

    /// <summary>Остановить прогон и дождаться, пока отчёт попадёт в историю, — перед уходом с экрана.</summary>
    public Task StopAndSaveAsync()
    {
        Stop();
        return _run?.Completed.Task ?? Task.CompletedTask;
    }

    /// <summary>
    /// Приложение ушло в фон: iOS через несколько секунд замораживает процесс, Android душит сеть — цифры дальше
    /// были бы мусором. Останавливаем и записываем причину в отчёт.
    /// </summary>
    public void StopInBackground()
    {
        if (_run is not { Cancellation.IsCancellationRequested: false } run)
            return;

        run.StoppedInBackground = true;
        run.Cancellation.Cancel();
    }

    private void ApplyStats(ActiveRun run, TestRunStats stats)
    {
        if (IsClosed || run != _run || State.Live is not { } live)
            return;

        Emit(State with { Live = live with { Stats = stats, Points = [.. live.Points, ReportFormatting.LatencyPoint(stats)] } });
    }

    private void Complete(ActiveRun run)
    {
        _run = null;
        run.Cancellation.Dispose();
        if (!IsClosed)
        {
            var report = run.StoppedInBackground ? run.Report?.MarkStoppedInBackground() : run.Report;
            if (report is not null)
                _reports.Save(report);
            RefreshRuns(report ?? State.Selected, isFinished: true);
        }

        run.Completed.SetResult();
    }

    // ---- Прогоны и эталон ----

    public void Select(TestRunReport report) => Emit(State with { Selected = report });

    /// <summary>Сделать открытый прогон эталоном; если он уже эталон — снять.</summary>
    public void ToggleBaseline()
    {
        if (State.Selected is not { } report)
            return;

        if (State.IsBaseline(report))
            _baselines.Clear(report.Scenario.Id);
        else
            _baselines.Set(report);
        RefreshRuns(report);
    }

    /// <summary>
    /// Прогоны — заново из хранилищ. Открытый ищем по времени начала: эталон в списке — другой объект того же
    /// прогона, а снятый эталон старше истории исчезает вместе с выбором.
    /// </summary>
    private void RefreshRuns(TestRunReport? selected, bool isFinished = false)
    {
        var id = State.Scenario.Id;
        var runs = RunHistory.For(id, _reports, _baselines);
        Emit(State with
        {
            Runs = runs,
            Baseline = _baselines.Get(id),
            Selected = (selected is null ? null : runs.Find(selected.IsSameRun)) ?? runs.FirstOrDefault(),
            Live = isFinished ? null : State.Live,
        });
    }

    // ---- Сценарий ----

    /// <summary>Настройки или имя изменились; записывает сценарий тот, кто их менял.</summary>
    public void Update(LoadScenario scenario, bool isSaved) =>
        Emit(State with { Scenario = scenario, IsSaved = isSaved });

    public override Task CloseAsync()
    {
        // Без await между ними: кубит закрыт сразу, а не после обработчиков отмены
        var cancelled = _run?.Cancellation.CancelAsync() ?? Task.CompletedTask;
        return Task.WhenAll(cancelled, base.CloseAsync());
    }

    private sealed class ActiveRun(LoadEngine engine, CancellationTokenSource cancellation)
    {
        public LoadEngine Engine { get; } = engine;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public TaskCompletionSource Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TestRunReport? Report { get; set; }

        public bool StoppedInBackground { get; set; }
    }
}
