using NetBench.Desktop.Services;
using NetBench.Features.Bench.Presentation.Desktop;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Scenarios.Presentation.Desktop;
using NetBench.Features.Settings.Domain;
using NetBench.Features.Shell.Presentation.Desktop;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Features.TestRun.Presentation.Desktop;
using Xunit;

namespace NetBench.Tests;

/// <summary>Настоящие ViewModel десктопа без окна: сценарии во временном каталоге, ответы на вопросы — по сценарию теста.</summary>
internal sealed class DesktopApp : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "netbench-tests", Guid.NewGuid().ToString("N"));

    private DesktopApp(IReportStore reports)
    {
        Reports = reports;
        Repository = new JsonScenarioRepository(_directory);
        Baselines = new JsonBaselineStore(Path.Combine(_directory, "baselines", "baselines.json"));
    }

    public JsonScenarioRepository Repository { get; }
    public IReportStore Reports { get; }
    public JsonBaselineStore Baselines { get; }
    public FakeNavigation Navigation { get; } = new();
    public ScriptedDialog Dialog { get; } = new();
    public List<TestRunViewModel> Runs { get; } = [];
    public ScenarioListViewModel Sidebar { get; private set; } = null!;
    public ShellViewModel Shell { get; private set; } = null!;

    public BenchViewModel Bench => Assert.IsType<BenchViewModel>(Shell.CurrentPage);
    public ScenarioEditorViewModel Editor => Bench.Editor;

    public static async Task<DesktopApp> StartAsync(IReportStore reports, params LoadScenario[] scenarios)
    {
        var app = new DesktopApp(reports);
        foreach (var scenario in scenarios)
            await app.Repository.SaveAsync(scenario);

        app.Sidebar = new ScenarioListViewModel(app.Repository, app.Navigation, reports, app.Baselines, new FakeTheme(), app.CreateBench, app.Dialog);
        app.Shell = new ShellViewModel(app.Navigation, app.Sidebar);
        await app.Sidebar.LoadCommand.ExecutionTask!;
        if (scenarios.Length > 0)
            await app.SelectAsync(app.Row(scenarios[0]));
        return app;
    }

    public ScenarioViewModel Row(LoadScenario scenario) => Sidebar.Scenarios.Single(s => s.Model.Id == scenario.Id);

    /// <summary>Клик по строке: выбор меняется сразу, а уход со страницы может сохранять черновик на диск.</summary>
    public async Task SelectAsync(ScenarioViewModel row)
    {
        Sidebar.SelectedScenario = row;
        await Sidebar.PendingSelection;
    }

    private BenchViewModel CreateBench(ScenarioViewModel scenario) => new(
        scenario, Reports, Baselines, new RunConsent(new ConfirmedSettings(), Dialog),
        createEditor: s => new ScenarioEditorViewModel(s, Repository, Dialog),
        createTestRun: s =>
        {
            var run = new TestRunViewModel(s, Reports, Baselines, Dialog);
            Runs.Add(run);
            return run;
        },
        createReport: r => new ReportViewModel(r, new NoFiles(), Reports, Baselines));

    public async ValueTask DisposeAsync()
    {
        foreach (var run in Runs)
        {
            run.StopCommand.Execute(null);
            await (run.StartCommand.ExecutionTask ?? Task.CompletedTask);
        }

        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    /// <summary>
    /// Сценарий против закрытого порта: важны не цифры, а настройки. Пауза обязательна: шквал соединений
    /// без неё роняет соседний тест закрытого порта (macOS изредка отвечает на connect «Invalid argument»
    /// вместо «Connection refused»).
    /// </summary>
    public static LoadScenario Scenario(string name, string target = "http://127.0.0.1:1/") => new()
    {
        Name = name,
        Target = target,
        Load = new LoadConfig
        {
            ConcurrentUsers = 2,
            Duration = TimeSpan.FromSeconds(30),
            ThinkTime = TimeSpan.FromMilliseconds(50),
        },
    };

    /// <summary>Готовый отчёт для истории.</summary>
    public static TestRunReport Report(LoadScenario scenario, int minutesAgo = 0, double p95 = 50, long errors = 0,
        bool stoppedEarly = false, double elapsed = 30) => new()
    {
        Scenario = scenario.Snapshot(),
        StartedAt = DateTime.UtcNow.AddMinutes(-minutesAgo),
        FinishedAt = DateTime.UtcNow.AddMinutes(-minutesAgo),
        StoppedEarly = stoppedEarly,
        Summary = new TestRunStats
        {
            TotalRequests = 1000,
            RespondedRequests = 1000,
            ErrorCount = errors,
            Elapsed = TimeSpan.FromSeconds(elapsed),
            LatencyP95Ms = p95,
            LatencyMaxMs = p95 * 2,
        },
        StatusCodes = errors == 0
            ? [new StatusCodeBucket { StatusCode = 200, Count = 1000 }]
            : [new StatusCodeBucket { StatusCode = 200, Count = 1000 - errors }, new StatusCodeBucket { StatusCode = 503, Count = errors }],
    };

    private sealed class NoFiles : IFileSaveService
    {
        public Task SaveTextAsync(string suggestedFileName, string content, CancellationToken ct = default) =>
            throw new InvalidOperationException("Nothing is exported here");
    }

    private sealed class FakeTheme : IThemeService
    {
        public bool IsDark => true;
        public event Action? Changed { add { } remove { } }
        public void Toggle() { }
    }

    private sealed class ConfirmedSettings : IAppSettingsStore
    {
        public AppSettings Current { get; private set; } = new() { OwnTargetsConfirmed = true };
        public void Save(AppSettings settings) => Current = settings;
    }
}

/// <summary>Отвечает на вопросы заранее заданным ответом и помнит, о чём спрашивали.</summary>
internal sealed class ScriptedDialog : IConfirmationDialog
{
    public DialogChoice Answer { get; set; }

    public List<DialogQuestion> Questions { get; } = [];

    public Task<bool> ConfirmAsync(string title, string message, string confirm, string cancel) =>
        throw new InvalidOperationException("The consent is already given");

    public Task<DialogChoice> AskAsync(DialogQuestion question)
    {
        Questions.Add(question);
        return Task.FromResult(Answer);
    }
}
