using CommunityToolkit.Mvvm.ComponentModel;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Bench.Presentation.Desktop;

/// <summary>Строка таблицы «Прогоны»: сохранённый отчёт или, первой строкой, идущий прогон.</summary>
public sealed partial class RunRow : ObservableObject
{
    [ObservableProperty] private string _when;
    [ObservableProperty] private string _rpsText;
    [ObservableProperty] private string _p95Text;
    [ObservableProperty] private string _errorsText;
    [ObservableProperty] private bool _isError;

    /// <summary>Эталон сценария: с ним сравниваются новые прогоны.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Note))]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    private bool _isBaseline;

    /// <summary>Линия этого прогона на графиках — цветная (открытый) или серая (второй); без сравнения — ни та ни другая.</summary>
    [ObservableProperty] private bool _isCompared;
    [ObservableProperty] private bool _isOther;

    /// <summary>Отчёт прогона; <c>null</c> — прогон ещё идёт.</summary>
    public TestRunReport? Report { get; }

    public bool IsLive => Report is null;

    /// <summary>
    /// Второй строкой под датой: «эталон» или «остановлен, 2 из 20 с» — такие числа с полными не сравнивают.
    /// </summary>
    public string? Note => IsBaseline ? Strings.Instance.Root.Bench.Baseline
        : Report is { StoppedEarly: true } report ? ReportFormatting.Outcome(report).Status
        : null;

    public bool HasNote => Note is not null;

    public RunRow(TestRunReport report, DateTime now)
    {
        Report = report;
        _when = ReportFormatting.When(report.StartedAt, now);
        var s = report.Summary;
        _rpsText = s.RequestsPerSecond.ToString("N0");
        _p95Text = ReportFormatting.Latency(s, s.LatencyP95Ms);
        _errorsText = ReportFormatting.Percent(s.ErrorRate);
        _isError = ReportFormatting.HasManyErrors(s);
    }

    public RunRow(LoadConfig load)
    {
        var (elapsed, duration) = ReportFormatting.Progress(TimeSpan.Zero, load.Duration);
        _when = Strings.Instance.Root.Bench.LiveRow(elapsed, duration);
        _rpsText = _p95Text = _errorsText = Strings.Instance.Root.TestRun.NoValue;
    }

    /// <summary>Свежий снапшот идущего прогона: средние с начала, как у остальных строк.</summary>
    public void Update(TestRunStats stats, LoadConfig load)
    {
        var (elapsed, duration) = ReportFormatting.Progress(stats.Elapsed, load.Duration);
        When = Strings.Instance.Root.Bench.LiveRow(elapsed, duration);
        RpsText = stats.RequestsPerSecond.ToString("N0");
        P95Text = ReportFormatting.Latency(stats, stats.LatencyP95Ms);
        ErrorsText = ReportFormatting.Percent(stats.ErrorRate);
        IsError = ReportFormatting.HasManyErrors(stats);
    }
}

/// <summary>Строка «Недавние запросы» в новом тесте: адрес и нагрузка, которые можно взять.</summary>
public sealed class RecentRequest(TestRunReport report, DateTime now)
{
    /// <summary>Сколько последних разных запросов предлагаем.</summary>
    private const int Limit = 8;

    public LoadScenario Scenario => report.Scenario;

    public string AddressText { get; } = Address(report.Scenario);
    public string When { get; } = ReportFormatting.When(report.StartedAt, now);
    public string LoadText { get; } = Strings.Instance.Root.Bench.LoadShort(
        report.Scenario.Load.ConcurrentUsers.ToString("N0"),
        report.Scenario.Load.Duration.TotalSeconds.ToString("0.#"));
    public string RpsText { get; } = report.Summary.RequestsPerSecond.ToString("N0");
    public string P95Text { get; } = ReportFormatting.Latency(report.Summary, report.Summary.LatencyP95Ms);
    public string ErrorsText { get; } = ReportFormatting.Percent(report.Summary.ErrorRate);
    public bool IsError { get; } = ReportFormatting.HasManyErrors(report.Summary);

    /// <summary>«POST https://…/orders»; у сценария из нескольких шагов — общий адрес и число шагов.</summary>
    public static string Address(LoadScenario scenario) => scenario.Requests switch
    {
        [] => $"GET {scenario.Target}",
        [var step] => $"{step.Method} {TargetUrl.Combine(scenario.Target, step.Path)}",
        var steps => $"{scenario.Target}, {Strings.Instance.Root.Bench.StepCount(steps.Count)}",
    };

    /// <summary>Последние прогоны с разными настройками, новые первыми.</summary>
    public static IReadOnlyList<RecentRequest> From(IReadOnlyList<TestRunReport> history, DateTime now)
    {
        var distinct = new List<TestRunReport>();
        foreach (var report in history)
        {
            if (distinct.Count == Limit)
                break;
            if (!distinct.Any(d => d.Scenario.HasSameSettings(report.Scenario)))
                distinct.Add(report);
        }

        return [.. distinct.Select(r => new RecentRequest(r, now))];
    }
}
