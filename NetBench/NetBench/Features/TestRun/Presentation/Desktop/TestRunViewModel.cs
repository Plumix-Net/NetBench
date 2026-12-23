using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Desktop.Controls;
using NetBench.Features.TestRun.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Desktop.Services;
using NetBench.Localization;

namespace NetBench.Features.TestRun.Presentation.Desktop;

/// <summary>Идущий прогон внутри «Стенда»; начинается сразу при создании.</summary>
public partial class TestRunViewModel : ObservableObject, IGuardedPage, IAsyncDisposable
{
    private readonly LoadEngine _engine;
    private readonly IReportStore _reports;
    private readonly IConfirmationDialog _dialog;
    private CancellationTokenSource? _cts;
    private TestRunReport? _report;
    private bool _leaveConfirmed;

    public LoadScenario Scenario { get; }

    [ObservableProperty] private TestRunStats? _currentStats;
    [ObservableProperty] private bool _isRunning;

    [ObservableProperty] private MetricsTable _metrics;
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private IReadOnlyList<StatusRow> _statusRows = [];

    /// <summary>Самая частая причина запросов без ответа — чтобы 100% ошибок не оставались загадкой.</summary>
    [ObservableProperty] private string? _topErrorText;

    /// <summary>Заголовок экрана: прогон идёт, сколько осталось.</summary>
    [ObservableProperty] private string _statusText;

    public ObservableCollection<ChartPoint> RpsPoints { get; } = [];
    public ObservableCollection<ChartPoint> P95Points { get; } = [];

    /// <summary>
    /// Эталон, если прогон идёт с теми же условиями, — серой линией под живой. Разницу до конца прогона
    /// не считаем: цифры ещё меняются.
    /// </summary>
    public TestRunReport? Baseline { get; }

    public ObservableCollection<ChartPoint>? BaselineRpsPoints { get; }
    public ObservableCollection<ChartPoint>? BaselineP95Points { get; }
    public bool HasBaselineTimeline => BaselineRpsPoints is { Count: > 0 };

    /// <summary>Прогон закончился или остановлен, отчёт уже в истории; <c>null</c> — прогон так и не начался.</summary>
    public event Action<TestRunReport?>? Completed;

    public double DurationSeconds => Scenario.Load.Duration.TotalSeconds;

    public TestRunViewModel(
        LoadScenario scenario,
        IReportStore reports,
        IBaselineStore baselines,
        IConfirmationDialog dialog)
    {
        Scenario = scenario;
        _reports = reports;
        _dialog = dialog;
        _statusText = RunStatus(TimeSpan.Zero, scenario.Load.Duration);

        if (baselines.Get(scenario.Id) is { } baseline &&
            RunComparison.Difference(scenario, baseline.Scenario) == ConditionDifference.None)
        {
            Baseline = baseline;
            BaselineRpsPoints = ReportFormatting.RpsTimeline(baseline);
            BaselineP95Points = ReportFormatting.LatencyTimeline(baseline);
        }

        _metrics = Table(new TestRunStats());
        _summaryText = Summary(0, 0);

        _engine = new LoadEngine();
        _engine.StatsUpdated += stats => Dispatcher.UIThread.Post(() => ApplyStats(stats));
        _engine.RunCompleted += report => _report = report;

        StartCommand.Execute(null);
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        IsRunning = true;
        _cts = new CancellationTokenSource();
        try
        {
            await _engine.RunAsync(Scenario, _cts.Token);
        }
        catch (OperationCanceledException)
        {
            // «Стоп» или движок сам остановил прогон (битый запрос) — отчёт уже пришёл
            // через RunCompleted (finally движка)
        }
        catch (ArgumentException)
        {
            // Невалидный Target: прогон не начался. Сюда не попадаем — адрес проверяется до запуска.
        }
        finally
        {
            // Сначала история, потом «закончился»: экран сразу переходит с живой строки на отчёт.
            if (_report is not null)
                _reports.Save(_report);
            IsRunning = false;
            Completed?.Invoke(_report);
            // Движок одноразовый: освобождаем HttpClient и его пул соединений сразу после прогона.
            await DisposeAsync();
        }
    }

    [RelayCommand]
    private void Stop()
    {
        if (!_disposed)
            _cts?.Cancel();
    }

    public bool HasUnsavedWork => IsRunning;

    public async Task<bool> CanLeaveAsync()
    {
        if (!IsRunning || _leaveConfirmed || _cts is { IsCancellationRequested: true })
            return true;

        var strings = Strings.Instance.Root.TestRun;
        var elapsed = CurrentStats?.Elapsed ?? TimeSpan.Zero;
        var choice = await _dialog.AskAsync(new DialogQuestion(
            strings.LeaveTitle,
            strings.LeaveMessage(elapsed.TotalSeconds.ToString("F0"), Scenario.Load.Duration.TotalSeconds.ToString("0.#")),
            strings.LeaveConfirm,
            strings.LeaveStay,
            IsDestructive: true));

        // Останавливает прогон сам уход со страницы (ShellViewModel): до него нагрузка ещё идёт.
        return _leaveConfirmed = choice == DialogChoice.Primary;
    }

    /// <summary>Остановить прогон и дождаться, пока отчёт попадёт в историю, — перед закрытием окна.</summary>
    public Task StopAndSaveAsync()
    {
        Stop();
        return StartCommand.ExecutionTask ?? Task.CompletedTask;
    }

    private void ApplyStats(TestRunStats stats)
    {
        CurrentStats = stats;

        Metrics = Table(stats);
        SummaryText = Summary(stats.ActiveUsers, stats.TotalRequests);
        StatusRows = ReportFormatting.StatusRows(_engine.CurrentStatusCodes());
        TopErrorText = stats.TopError is { } error
            ? Strings.Instance.Root.TestRun.TopError(ErrorText.Label(error.Kind), ErrorText.Hint(error.Kind))
            : null;

        StatusText = RunStatus(stats.Elapsed, Scenario.Load.Duration);

        RpsPoints.Add(new ChartPoint(stats.Elapsed.TotalSeconds, stats.CurrentRequestsPerSecond));
        P95Points.Add(ReportFormatting.LatencyPoint(stats));
    }

    private MetricsTable Table(TestRunStats stats) => new(
        MetricsRow.Live(stats),
        Baseline is null ? null : MetricsRow.Of(Strings.Instance.Root.Bench.BaselineRow, Baseline.Summary));

    private string Summary(int activeUsers, long requests)
    {
        var strings = Strings.Instance.Root.Bench;
        var text = strings.LiveSummary(
            activeUsers.ToString("N0"), Scenario.Load.ConcurrentUsers.ToString("N0"), requests.ToString("N0"));
        return HasBaselineTimeline
            ? $"{text} {strings.BaselineLine(ReportFormatting.When(Baseline!.StartedAt, DateTime.Now))}"
            : text;
    }

    /// <summary>«Идёт прогон, осталось 11 секунд»; последние запросы дорабатывают уже после срока.</summary>
    public static string RunStatus(TimeSpan elapsed, TimeSpan duration)
    {
        var strings = Strings.Instance.Root.TestRun;
        var left = (int)Math.Ceiling((duration - elapsed).TotalSeconds);
        return left switch
        {
            <= 0 => strings.Finishing,
            <= 120 => strings.Running(left),
            _ => strings.RunningTime($"{left / 60}:{left % 60:00}"),
        };
    }

    private bool _disposed;

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_cts is not null)
            await _cts.CancelAsync();
        await _engine.DisposeAsync();
        _cts?.Dispose();
    }
}
