using NetBench.Desktop.Services;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using Xunit;

namespace NetBench.Tests;

/// <summary>«Стенд»: новый тест, прогоны справа, настройки прошлого прогона, шаги с заголовками и телом.</summary>
public sealed class BenchTests
{
    private readonly InMemoryReportStore _reports = new();
    private readonly LoadScenario _checkout = DesktopApp.Scenario("Checkout", "https://shop.dev/api/orders");
    private readonly LoadScenario _search = DesktopApp.Scenario("Search", "https://shop.dev/api/search");

    // ---- Новый тест ----

    [Fact]
    public async Task WithoutScenariosANewTestIsOpen()
    {
        await using var app = await DesktopApp.StartAsync(_reports);

        Assert.False(app.Bench.Scenario.IsSaved);
        Assert.False(app.Editor.ShowTargetError); // пустое поле ещё не ошибка
        Assert.True(app.Shell.CanCloseNow);

        await app.Bench.RunCommand.ExecuteAsync(null);
        Assert.Empty(app.Runs);
        Assert.True(app.Editor.ShowTargetError);
    }

    [Fact]
    public async Task UntouchedNewTestDisappearsWithoutAQuestion()
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);

        await app.Sidebar.AddScenarioCommand.ExecuteAsync(null);
        await app.Sidebar.AddScenarioCommand.ExecuteAsync(null); // второй такой же не нужен
        Assert.Equal(2, app.Sidebar.Scenarios.Count);

        await app.SelectAsync(app.Row(_checkout));

        Assert.Empty(app.Dialog.Questions);
        Assert.Equal([_checkout.Id], app.Sidebar.Scenarios.Select(s => s.Model.Id));
    }

    [Theory]
    [InlineData(DialogChoice.Primary, 2)]
    [InlineData(DialogChoice.Alternative, 1)]
    public async Task LeavingAFilledNewTestAsksWhetherToSaveIt(DialogChoice answer, int scenarios)
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        await app.Sidebar.AddScenarioCommand.ExecuteAsync(null);
        app.Editor.Target = "shop.dev/api/cart/";
        app.Dialog.Answer = answer;

        await app.SelectAsync(app.Row(_checkout));

        Assert.Single(app.Dialog.Questions);
        Assert.Equal(scenarios, app.Sidebar.Scenarios.Count);
        Assert.Equal(scenarios, (await app.Repository.LoadAllAsync()).Count);
        if (answer == DialogChoice.Primary)
            Assert.Contains(app.Sidebar.Scenarios, s => s is { Name: "shop.dev/api/cart", IsSaved: true });
    }

    [Fact]
    public async Task RunningANewTestDoesNotSaveItAsAScenario()
    {
        await using var app = await DesktopApp.StartAsync(_reports);
        app.Editor.Target = "http://127.0.0.1:1/health";
        app.Editor.ThinkTimeMs = 50;

        await app.Bench.RunCommand.ExecuteAsync(null);

        Assert.Equal("127.0.0.1:1/health", Assert.Single(app.Runs).Scenario.Name);
        Assert.Equal("", app.Editor.Name);
        Assert.Empty(await app.Repository.LoadAllAsync());
        Assert.False(app.Editor.HasUnsavedWork); // настройки уйдут в историю вместе с отчётом
    }

    [Fact]
    public async Task RecentRequestFillsAddressLoadAndSteps()
    {
        _checkout.Load.ConcurrentUsers = 50;
        _checkout.Requests.Add(new RequestStep { Method = "POST", Path = "/", Headers = { ["X-Client"] = "netbench" }, Body = "{}" });
        _reports.Save(DesktopApp.Report(_checkout));
        _reports.Save(DesktopApp.Report(_checkout)); // те же настройки — одна строка
        _reports.Save(DesktopApp.Report(_search));
        await using var app = await DesktopApp.StartAsync(_reports);

        Assert.Equal(["GET https://shop.dev/api/search", "POST https://shop.dev/api/orders"], app.Bench.RecentRequests.Select(r => r.AddressText));
        app.Bench.UseRecentCommand.Execute(app.Bench.RecentRequests[1]);

        Assert.True(app.Editor.ToDraft().HasSameSettings(_checkout));
        Assert.True(app.Editor.IsSingleRequest);
        Assert.Equal("POST", app.Editor.FirstStep.Method);
    }

    [Fact]
    public async Task DuplicateCopiesTheDraftIntoAnUnsavedTest()
    {
        _checkout.Requests.Add(new RequestStep { Method = "POST", Path = "/cart", Body = "{}" });
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);

        await app.Shell.DuplicateCommand.ExecuteAsync(null);

        Assert.False(app.Bench.Scenario.IsSaved);
        Assert.NotEqual(_checkout.Id, app.Bench.Scenario.Model.Id);
        Assert.Contains("Checkout", app.Editor.Name);
        Assert.True(app.Editor.ToDraft().HasSameSettings(_checkout));
        Assert.False(app.Shell.CanCloseNow);
    }

    // ---- Прогоны ----

    [Fact]
    public async Task RunsTableShowsOnlyThisScenarioNewestFirst()
    {
        var old = DesktopApp.Report(_checkout, minutesAgo: 60, p95: 40);
        var stopped = DesktopApp.Report(_checkout, minutesAgo: 5, p95: 71, stoppedEarly: true, elapsed: 2.4);
        _reports.Save(old);
        _reports.Save(DesktopApp.Report(_search, minutesAgo: 30));
        _reports.Save(stopped);
        await using var app = await DesktopApp.StartAsync(_reports, _checkout, _search);
        var bench = app.Bench;

        Assert.Equal([stopped, old], bench.Runs.Select(r => r.Report));
        Assert.True(bench.Runs[0].HasNote);
        Assert.False(bench.Runs[1].HasNote);
        Assert.Same(stopped, bench.Report!.Report);

        bench.SelectedRun = bench.Runs[1];
        Assert.Same(old, bench.Report!.Report);

        // Новый отчёт встаёт первым, но выбранный прогон не сбивает.
        var fresh = DesktopApp.Report(_checkout);
        _reports.Save(fresh);
        Assert.Equal([fresh, stopped, old], bench.Runs.Select(r => r.Report));
        Assert.Same(old, bench.Report!.Report);
    }

    [Fact]
    public async Task StoppedRunBecomesTheSelectedReport()
    {
        var scenario = DesktopApp.Scenario("Closed port");
        _reports.Save(DesktopApp.Report(scenario, minutesAgo: 60));
        await using var app = await DesktopApp.StartAsync(_reports, scenario);
        var bench = app.Bench;

        await bench.RunCommand.ExecuteAsync(null);
        Assert.Same(bench.Run, bench.Result);
        await bench.StopAndSaveAsync();

        Assert.False(bench.IsRunning);
        Assert.Equal(2, bench.Runs.Count);
        Assert.Same(bench.Runs[0], bench.SelectedRun);
        Assert.True(bench.Report!.Report.StoppedEarly);
        Assert.Same(_reports.GetHistory()[0], bench.Report.Report);
        Assert.Null(bench.Scenario.LiveStatus);
    }

    [Fact]
    public async Task RunWithOtherSettingsCanBeRestored()
    {
        _reports.Save(DesktopApp.Report(_checkout));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        var report = app.Bench.Report!;
        Assert.False(report.HasDifference);

        app.Editor.Target = "https://shop.dev/api/v2/orders";
        app.Editor.ConcurrentUsers = 80;
        app.Editor.FirstStep.Body = "{}";

        Assert.Contains("https://shop.dev/api/orders", report.SettingsDifference);
        Assert.Contains(Strings.Instance.Root.Bench.DiffUsers("2"), report.SettingsDifference);
        Assert.Contains(Strings.Instance.Root.Bench.DiffRequest, report.SettingsDifference);

        report.RestoreSettingsCommand.Execute(null);
        Assert.False(report.HasDifference);
        Assert.False(app.Editor.HasUnsavedWork);
    }

    [Fact]
    public async Task SidebarTellsHowTheLastRunEnded()
    {
        var idle = DesktopApp.Scenario("Idle");
        _reports.Save(DesktopApp.Report(_checkout, p95: 50));
        _reports.Save(DesktopApp.Report(_search, errors: 71));
        await using var app = await DesktopApp.StartAsync(_reports, _checkout, _search, idle);
        var strings = Strings.Instance.Root.Bench;

        Assert.Equal(strings.Outcome("50", strings.NoErrors), app.Row(_checkout).Status);
        Assert.Equal(strings.NeverRun, app.Row(idle).Status);
        Assert.True(app.Row(_search).IsStatusError);
        Assert.False(app.Row(_checkout).IsStatusError);

        _reports.Save(DesktopApp.Report(idle, stoppedEarly: true, elapsed: 2.9));
        Assert.Equal(strings.StoppedStatus("2", "30"), app.Row(idle).Status);
    }

    // ---- Поиск ----

    [Fact]
    public async Task SearchKeepsTheOpenScenarioInTheList()
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout, _search, DesktopApp.Scenario("Auth", "https://auth.dev"));

        app.Sidebar.SearchText = "sear";
        Assert.Equal(["Checkout", "Search"], app.Sidebar.VisibleScenarios.Select(s => s.Name).Order());

        app.Sidebar.SearchText = "AUTH.dev"; // ищем и по адресу
        Assert.Equal(["Auth", "Checkout"], app.Sidebar.VisibleScenarios.Select(s => s.Name).Order());

        app.Sidebar.SearchText = "";
        Assert.Equal(app.Sidebar.Scenarios, app.Sidebar.VisibleScenarios);
    }

    // ---- Шаги ----

    [Fact]
    public async Task HeadersAndBodyAreSavedWithTheScenario()
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        var step = app.Editor.FirstStep;
        step.Method = "POST";
        step.Body = "{\"id\": 1}";
        step.AddHeaderCommand.Execute(null);
        step.AddHeaderCommand.Execute(null); // пустая строка в запрос не идёт
        step.Headers[0].Name = " Authorization ";
        step.Headers[0].Value = "Bearer test";

        await app.Editor.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single((await app.Repository.LoadAsync(_checkout.Id))!.Requests);
        Assert.Equal("POST", saved.Method);
        Assert.Equal("{\"id\": 1}", saved.Body);
        Assert.Equal(new Dictionary<string, string> { ["Authorization"] = "Bearer test" }, saved.Headers);
        Assert.False(app.Editor.HasUnsavedWork);
    }

    [Theory]
    [InlineData("X Client", "X-Other")]
    [InlineData("", "X-Other")]
    [InlineData("Accept", "accept")]
    public async Task BrokenHeadersAreNotSaved(string first, string second)
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        var step = app.Editor.FirstStep;
        foreach (var name in new[] { first, second })
        {
            step.AddHeaderCommand.Execute(null);
            step.Headers[^1].Name = name;
            step.Headers[^1].Value = "1";
        }

        Assert.True(app.Editor.HasHeaderError);
        Assert.False(await app.Editor.TrySaveAsync());
        Assert.Empty((await app.Repository.LoadAsync(_checkout.Id))!.Requests);

        // Исправили — отметка об ошибке снимается и в списке шагов.
        var changed = new List<string?>();
        step.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        step.Headers[0].Name = "X-First";
        Assert.False(step.HasHeaderError);
        Assert.Contains(nameof(step.HasHeaderError), changed);
    }

    [Fact]
    public async Task MethodSitsNextToTheAddressUntilThereAreSeveralSteps()
    {
        await using var app = await DesktopApp.StartAsync(_reports, _checkout);
        var editor = app.Editor;
        Assert.True(editor.IsSingleRequest);
        Assert.False(editor.RemoveRequestCommand.CanExecute(editor.FirstStep));

        editor.AddRequestCommand.Execute(null);
        editor.SelectedStep!.Path = "items";

        Assert.False(editor.IsSingleRequest);
        Assert.Equal(["https://shop.dev/api/orders", "https://shop.dev/api/orders/items"], editor.Requests.Select(r => r.FullAddress));

        editor.RemoveRequestCommand.Execute(editor.SelectedStep);
        Assert.True(editor.IsSingleRequest);
        Assert.Same(editor.FirstStep, editor.SelectedStep);
        Assert.False(editor.HasUnsavedWork);
    }

    [Fact]
    public async Task CheckReportsTheStepThatGotNoAnswer()
    {
        var closed = DesktopApp.Scenario("Closed port");
        await using var app = await DesktopApp.StartAsync(_reports, closed);

        await app.Bench.CheckStepsCommand.ExecuteAsync(null);

        Assert.True(app.Bench.IsCheckError);
        Assert.Contains(Strings.Instance.Root.Report.ErrorKind.ConnectionRefused, app.Bench.CheckText);
        Assert.Empty(_reports.GetHistory()); // проверка — не прогон

        app.Editor.Target = "http://127.0.0.1:1/other";
        Assert.Null(app.Bench.CheckText);
    }

    // ---- Подписи ----

    [Theory]
    [InlineData(0, "0")]
    [InlineData(0.0004, "<")]
    [InlineData(0.9999, "99")]
    [InlineData(1, "100")]
    public void PercentNeverRoundsToAWrongExtreme(double share, string starts) =>
        Assert.StartsWith(starts, ReportFormatting.Percent(share));

    [Fact]
    public void StatusCodesAreNamedAndUnansweredGoLast()
    {
        var rows = ReportFormatting.StatusRows(
        [
            new StatusCodeBucket { StatusCode = 0, Count = 1 },
            new StatusCodeBucket { StatusCode = 200, Count = 2 },
            new StatusCodeBucket { StatusCode = 503, Count = 1 },
            new StatusCodeBucket { StatusCode = 599, Count = 1 },
        ]);

        Assert.Equal(["200 OK", "503 Service Unavailable", "599", Strings.Instance.Root.Bench.NoResponse], rows.Select(r => r.CodeLabel));
        Assert.Equal([false, true, true, true], rows.Select(r => r.IsError));
    }
}
