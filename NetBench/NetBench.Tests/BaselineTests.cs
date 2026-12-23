using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using Xunit;

namespace NetBench.Tests;

/// <summary>Эталон и сравнение на «Стенде»: что с чем сравнивается само и что — по просьбе.</summary>
public sealed class BaselineTests
{
    private readonly InMemoryReportStore _reports = new();
    private readonly LoadScenario _checkout = DesktopApp.Scenario("Checkout", "http://127.0.0.1:1/api/orders");
    private readonly LoadScenario _search = DesktopApp.Scenario("Search", "http://127.0.0.1:1/api/search");

    [Fact]
    public async Task NewRunsAreComparedWithTheBaseline()
    {
        var baseline = DesktopApp.Report(_checkout, minutesAgo: 60, p95: 44);
        _reports.Save(baseline);
        _reports.Save(DesktopApp.Report(_checkout, p95: 50));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        var bench = app.Bench;
        Assert.Null(bench.Report!.ComparedReport);

        bench.SelectedRun = bench.Runs[1];
        bench.ToggleBaselineCommand.Execute(null);
        Assert.Null(bench.Report!.ComparedReport); // сам с собой эталон не сравнивается
        Assert.True(bench.Runs[1].IsBaseline);

        bench.SelectedRun = bench.Runs[0];
        Assert.Same(baseline, bench.Report!.ComparedReport);
        Assert.Equal("+6", bench.Report.Metrics.Difference!.P95.Text);
        Assert.True(bench.Report.Metrics.Difference.P95.IsBad);
        Assert.False(bench.Report.HasConditions);
        Assert.True(bench.Runs[0].IsCompared);
        Assert.True(bench.Runs[1].IsOther);
    }

    [Fact]
    public async Task ClearingTheBaselineStopsTheComparison()
    {
        _reports.Save(DesktopApp.Report(_checkout));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        var bench = app.Bench;

        bench.ToggleBaselineCommand.Execute(null);
        Assert.Equal(Strings.Instance.Root.Bench.RemoveBaseline, bench.BaselineAction);
        Assert.NotNull(app.Baselines.Get(_checkout.Id));

        bench.ToggleBaselineCommand.Execute(null);
        Assert.Equal(Strings.Instance.Root.Bench.MakeBaseline, bench.BaselineAction);
        Assert.Null(app.Baselines.Get(_checkout.Id));
        Assert.False(bench.Runs[0].IsBaseline);
        Assert.Null(bench.Runs[0].Note);
    }

    [Fact]
    public async Task BaselineOutlivesTheHistoryAndLeavesTheTableWhenCleared()
    {
        var baseline = DesktopApp.Report(_checkout, minutesAgo: 600);
        _reports.Save(DesktopApp.Report(_checkout));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        app.Baselines.Set(baseline);
        var bench = app.Bench;
        bench.RefreshRuns();

        Assert.Equal(2, bench.Runs.Count);
        Assert.Same(baseline, bench.Runs[1].Report);

        // Новый прогон встаёт сверху, а строка эталона — та же самая: выбор на ней устоял бы.
        var row = bench.Runs[1];
        _reports.Save(DesktopApp.Report(_checkout));
        bench.RefreshRuns();
        Assert.Same(row, bench.Runs[2]);

        bench.SelectedRun = row;
        bench.ToggleBaselineCommand.Execute(null);
        Assert.Equal(2, bench.Runs.Count);
        Assert.Same(bench.Runs[0], bench.SelectedRun);
    }

    [Fact]
    public async Task AfterRestartTheBaselineKeepsItsCharts()
    {
        // Из истории на диске прогон возвращается без хроники, из эталонов — с ней: в таблице он один.
        var saved = DesktopApp.Report(_checkout);
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        app.Baselines.Set(saved.WithTimeline([new TestRunStats { Elapsed = TimeSpan.FromSeconds(1), CurrentRequestsPerSecond = 10 }]));
        _reports.Save(saved.WithTimeline([]));
        app.Bench.RefreshRuns();

        var row = Assert.Single(app.Bench.Runs);
        Assert.True(row.IsBaseline);
        Assert.Single(row.Report!.Timeline);
    }

    [Fact]
    public async Task StoppedRunIsNotComparedByItselfAndCannotBecomeTheBaseline()
    {
        var baseline = DesktopApp.Report(_checkout, minutesAgo: 60);
        _reports.Save(baseline);
        _reports.Save(DesktopApp.Report(_checkout, stoppedEarly: true, elapsed: 2));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        app.Baselines.Set(baseline);
        var bench = app.Bench;
        bench.Report!.ResetComparison();

        Assert.False(bench.CanToggleBaseline);
        Assert.Null(bench.Report.ComparedReport);
        Assert.Contains(Strings.Instance.Root.Bench.StoppedNotCompared, bench.Report.SummaryText);

        // Попросили — покажем, но без оценки и с объяснением.
        bench.Report.SelectedCompare = bench.Report.CompareOptions.Single(o => o.IsBaseline);
        Assert.Equal(Strings.Instance.Root.Bench.Elapsed, Assert.Single(bench.Report.Conditions).Label);
        Assert.Equal(Strings.Instance.Root.Bench.StoppedTitle("2", "30"), bench.Report.Title);
    }

    [Fact]
    public async Task AnyTwoRunsCanBeComparedIncludingOtherScenarios()
    {
        var old = DesktopApp.Report(_checkout, minutesAgo: 60);
        var other = DesktopApp.Report(_search, minutesAgo: 30, p95: 500);
        _reports.Save(old);
        _reports.Save(other);
        _reports.Save(DesktopApp.Report(_checkout));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout, _search);
        var report = app.Bench.Report!;

        Assert.Equal([null, old, other], report.CompareOptions.Select(o => o.Report));

        report.SelectedCompare = report.CompareOptions[2];
        Assert.Equal(Strings.Instance.Root.Bench.ConditionsDiffer, report.Title);
        Assert.Equal("Search", report.OtherLabel);
        var address = Assert.Single(report.Conditions);
        Assert.Equal(("GET /api/orders", "GET /api/search"), (address.Value, address.OtherValue));
        Assert.False(report.Metrics.Difference!.P95.IsBad);

        report.SelectedCompare = report.CompareOptions[0];
        Assert.False(report.HasConditions);
        Assert.False(report.Metrics.HasOther);
    }

    [Fact]
    public async Task LiveRunIsShownAgainstTheBaselineWithTheSameConditions()
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout, _search);
        var baseline = DesktopApp.Report(_checkout, minutesAgo: 60);
        app.Baselines.Set(baseline);
        app.Bench.RefreshRuns();

        await app.Bench.RunCommand.ExecuteAsync(null);
        Assert.Same(baseline, app.Bench.Run!.Baseline);
        Assert.True(app.Bench.Run.Metrics.HasOther);
        Assert.False(app.Bench.Run.Metrics.HasDifference);
        Assert.True(app.Bench.Runs[1].IsOther);
        await app.Bench.StopAndSaveAsync();

        app.Editor.ConcurrentUsers = 7;
        await app.Bench.RunCommand.ExecuteAsync(null);
        Assert.Null(app.Bench.Run!.Baseline);
        Assert.False(app.Bench.Run.Metrics.HasOther);
        await app.Bench.StopAndSaveAsync();
    }

    [Fact]
    public async Task DeletedScenarioLosesItsBaseline()
    {
        _reports.Save(DesktopApp.Report(_checkout));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        app.Bench.ToggleBaselineCommand.Execute(null);
        app.Dialog.Answer = Desktop.Services.DialogChoice.Primary;

        await app.Sidebar.DeleteScenarioCommand.ExecuteAsync(app.Row(_checkout));

        Assert.Null(app.Baselines.Get(_checkout.Id));
    }
}
