using Avalonia.Headless.XUnit;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Settings.Domain;
using NetBench.Localization;
using NetBench.Mobile.Tests.Infrastructure;
using Plumix.Widgets;
using Plumix.UI;
using Xunit;

namespace NetBench.Mobile.Tests;

/// <summary>Экран сценария: прогон и результат на одном месте, эталон, прошлые прогоны.</summary>
public sealed class BenchScreenTests
{
    private static Strings En => Strings.Instance.Root;

    [AvaloniaFact]
    public async Task OpeningAScenario_NeverStartsLoad()
    {
        using var target = new LocalTarget();
        using var app = await OpenAsync(TestData.Scenario(target.Url));

        Assert.True(app.HasLabel(En.Bench.NeverRunTitle));
        Assert.False(app.HasLabel(En.Mobile.StopRun));
        Assert.Equal(0, target.Requests);
    }

    [AvaloniaFact]
    public async Task Run_HappensInPlace_AndCanBeRepeated()
    {
        using var target = new LocalTarget();
        using var app = await OpenAsync(TestData.Scenario(target.Url, users: 1));

        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        await app.StopRunAsync();
        app.Tap(En.Mobile.RunAgain);
        await app.WaitForRunAsync();
        await app.StopRunAsync();

        Assert.Equal(2, app.ReadHistory().Count);
        Assert.True(app.HasLabel(En.Bench.Runs));
    }

    [AvaloniaFact]
    public async Task Baseline_MakesTheVerdictAndTheDifference()
    {
        var scenario = TestData.Scenario();
        var before = TestData.Report(scenario, DateTime.UtcNow.AddDays(-2), p95: 40);
        var latest = TestData.Report(scenario, DateTime.UtcNow, p95: 90);
        using var app = await OpenAsync(scenario, [before, latest]);

        // Без эталона — просто итог; эталон предлагаем выбрать
        Assert.True(app.HasLabel(En.Bench.Outcome("90", En.Bench.NoErrors)));
        app.Tap(app.Nodes().First(node => node.Label.StartsWith(En.RowWhen(before), StringComparison.Ordinal)));
        app.Tap(En.Bench.MakeBaseline);
        Assert.NotNull(app.ReadBaseline(scenario.Id));

        app.Tap(app.Nodes().First(node => node.Label.StartsWith(En.RowWhen(latest), StringComparison.Ordinal)));
        Assert.True(app.Shows(En.Bench.LatencyUp(En.Common.P95, "50")));
        Assert.True(app.Shows("90, baseline 40, difference +50"));
    }

    [AvaloniaFact]
    public async Task ChangedSettings_AreExplained_AndCanBeRestored()
    {
        var scenario = TestData.Scenario(users: 50);
        var report = TestData.Report(scenario, DateTime.UtcNow);
        scenario.Load.ConcurrentUsers = 25;
        using var app = await OpenAsync(scenario, [report]);

        Assert.True(app.Shows(En.Mobile.SettingsChanged(En.Bench.DiffUsers("50"))));
        // «Ещё раз» было бы неправдой: настройки уже другие
        Assert.False(app.HasLabel(En.Mobile.RunAgain));

        app.Tap(En.Bench.Restore);
        await app.PumpUntilAsync(() => app.HasLabel(En.Mobile.RunAgain), "the settings are restored");
        Assert.Equal(50, Assert.Single(await app.ReadScenariosAsync()).Load.ConcurrentUsers);
    }

    [AvaloniaFact]
    public async Task StoppedInBackground_IsExplainedLater()
    {
        var scenario = TestData.Scenario();
        using var app = await OpenAsync(scenario, [TestData.Report(scenario, DateTime.UtcNow, stoppedInBackground: true)]);

        Assert.True(app.HasLabel(En.Mobile.StoppedAfterOf((3.5).ToString("0.#"), "30")));
        Assert.True(app.Shows(En.Mobile.StoppedInBackground));
        Assert.False(app.HasLabel(En.Bench.MakeBaseline));
    }

    [AvaloniaFact]
    public async Task LeavingTheApp_StopsTheRun_AndRecordsWhy()
    {
        using var target = new LocalTarget();
        using var app = await OpenAsync(TestData.Scenario(target.Url, users: 1));
        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();

        SetLifecycle(AppLifecycleState.Inactive, AppLifecycleState.Hidden);
        await app.WaitForResultAsync();
        SetLifecycle(AppLifecycleState.Inactive, AppLifecycleState.Resumed);

        Assert.True(Assert.Single(app.ReadHistory()).StoppedInBackground);
        Assert.True(app.Shows(En.Mobile.StoppedInBackground));
    }

    [AvaloniaFact]
    public async Task Back_DuringARun_AsksAndKeepsTheReport()
    {
        using var target = new LocalTarget();
        using var app = await OpenAsync(TestData.Scenario(target.Url, users: 1));
        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();

        app.Tap(En.Mobile.Back);
        app.Tap(En.TestRun.LeaveStay);
        Assert.True(app.HasLabel(En.Mobile.StopRun));

        app.Tap(En.Mobile.Back);
        app.Tap(En.TestRun.LeaveConfirm);
        await app.PumpUntilAsync(() => app.HasLabel(En.Scenarios.MobileTitle), "the list is shown");
        Assert.True(Assert.Single(app.ReadHistory()).StoppedEarly);
    }

    [AvaloniaFact]
    public async Task ServerErrors_AreShownWithTheirCode()
    {
        var scenario = TestData.Scenario();
        using var app = await OpenAsync(scenario, [TestData.Report(scenario, DateTime.UtcNow, errorShare: 0.2)]);

        Assert.True(app.Shows("503 Service Unavailable"));
        Assert.True(app.HasLabel(En.Mobile.Responses));
    }

    [AvaloniaFact]
    public async Task NoResponse_ShowsTheReason_InsteadOfZeroes()
    {
        string url;
        using (var closed = new LocalTarget())
            url = closed.Url;
        using var app = await OpenAsync(TestData.Scenario(url, users: 1));

        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        await app.PumpUntilAsync(() => app.Shows(En.Report.ErrorKind.ConnectionRefused), "the reason is known");
        await app.StopRunAsync();

        Assert.True(app.HasLabel(En.Mobile.NoAnswerTitle));
        Assert.True(app.HasLabel(En.Mobile.NoAnswerNote));
        Assert.False(app.HasLabel(En.TestRun.LatencyChart));
    }

    private static void SetLifecycle(params AppLifecycleState[] states)
    {
        foreach (var state in states)
            WidgetsBinding.Instance.HandleAppLifecycleStateChanged(state);
    }

    private static async Task<MobileHarness> OpenAsync(
        LoadScenario scenario, Features.TestRun.Domain.TestRunReport[]? history = null)
    {
        var app = new MobileHarness(
            new AppSettings { OwnTargetsConfirmed = true },
            await TestData.SeedAsync(scenario, history));
        await app.PumpUntilAsync(() => app.HasLabel(scenario.Name), "the scenario is listed");
        app.Tap(scenario.Name);
        return app;
    }
}
