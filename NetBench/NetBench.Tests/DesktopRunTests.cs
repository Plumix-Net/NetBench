using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using Xunit;

namespace NetBench.Tests;

/// <summary>Запуск на десктопе: любая кнопка берёт одни и те же настройки, отчёт их не теряет.</summary>
public sealed class DesktopRunTests : IAsyncLifetime
{
    private readonly string _history = Path.Combine(Path.GetTempPath(), "netbench-tests", Guid.NewGuid().ToString("N"), "history.json");
    private readonly LoadScenario _scenario = DesktopApp.Scenario("Checkout", "https://127.0.0.1:1/v1");
    private DesktopApp _app = null!;

    public async Task InitializeAsync() => _app = await DesktopApp.StartAsync(new JsonReportStore(_history), _scenario);

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        if (File.Exists(_history))
            Directory.Delete(Path.GetDirectoryName(_history)!, recursive: true);
    }

    private Task RunAsync(string from) => from switch
    {
        "sidebar" => _app.Sidebar.RunScenarioCommand.ExecuteAsync(_app.Row(_scenario)),
        "menu" => _app.Shell.RunCommand.ExecuteAsync(null),
        _ => _app.Bench.RunCommand.ExecuteAsync(null),
    };

    [Theory]
    [InlineData("sidebar")]
    [InlineData("menu")]
    [InlineData("button")]
    public async Task EveryRunButtonStartsWhatIsTyped(string from)
    {
        _app.Editor.Target = "127.0.0.1:1/v2";
        _app.Editor.ConcurrentUsers = 8;

        await RunAsync(from);

        var started = Assert.Single(_app.Runs).Scenario;
        Assert.Equal("https://127.0.0.1:1/v2", started.Target);
        Assert.Equal(8, started.Load.ConcurrentUsers);
        Assert.Equal(8, (await _app.Repository.LoadAsync(_scenario.Id))!.Load.ConcurrentUsers);
    }

    [Theory]
    [InlineData("sidebar")]
    [InlineData("menu")]
    [InlineData("button")]
    public async Task InvalidDraftDoesNotStartTheSavedScenario(string from)
    {
        _app.Editor.Target = "ftp://api.shop.dev";

        await RunAsync(from);

        Assert.Empty(_app.Runs);
        Assert.Equal("ftp://api.shop.dev", _app.Editor.Target);
        Assert.True(_app.Editor.ShowTargetError);
    }

    [Fact]
    public async Task InvalidHeaderOpensItsStepInsteadOfRunning()
    {
        _app.Editor.AddRequestCommand.Execute(null);
        _app.Editor.AddRequestCommand.Execute(null);
        var broken = _app.Editor.Requests[1];
        broken.AddHeaderCommand.Execute(null);
        broken.Headers[0].Name = "X Client";
        broken.Headers[0].Value = "netbench";

        await RunAsync("button");

        Assert.Empty(_app.Runs);
        Assert.True(_app.Bench.IsRequestPanelVisible);
        Assert.Same(broken, _app.Editor.SelectedStep);
    }

    [Fact]
    public async Task SecondRunDoesNotStartOverTheFirst()
    {
        await RunAsync("button");
        await RunAsync("sidebar");

        Assert.Single(_app.Runs);
        Assert.True(_app.Bench.Runs[0].IsLive);
        Assert.False(_app.Shell.RunCommand.CanExecute(null));
        Assert.True(_app.Shell.StopCommand.CanExecute(null));
    }

    [Fact]
    public async Task EditingTheScenarioDoesNotRewriteOldReports()
    {
        await RunToReportAsync();
        _app.Editor.Target = "https://127.0.0.1:1/v2";
        _app.Editor.ConcurrentUsers = 3;
        Assert.True(await _app.Editor.TrySaveAsync());
        await RunToReportAsync();

        // И в памяти, и в файле, который второй прогон переписал целиком.
        foreach (var history in new[] { _app.Reports.GetHistory(), new JsonReportStore(_history).GetHistory() })
        {
            Assert.Equal(["https://127.0.0.1:1/v2", "https://127.0.0.1:1/v1"], history.Select(r => r.Scenario.Target).ToArray());
            Assert.Equal([3, 2], history.Select(r => r.Scenario.Load.ConcurrentUsers).ToArray());
        }
    }

    private async Task RunToReportAsync()
    {
        var model = _app.Row(_scenario).Model;
        model.Load.Duration = TimeSpan.FromSeconds(0.2);
        await using var engine = new LoadEngine();
        engine.RunCompleted += _app.Reports.Save;
        await engine.RunAsync(model);
    }
}
