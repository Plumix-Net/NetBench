using NetBench.Desktop.Services;
using NetBench.Features.Bench.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Scenarios.Presentation.Desktop;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Presentation.Desktop;
using Xunit;

namespace NetBench.Tests;

/// <summary>Черновик, идущий прогон и сам сценарий не пропадают без вопроса.</summary>
public sealed class LeavePageTests : IAsyncLifetime
{
    private DesktopApp _app = null!;
    private ScenarioViewModel _first = null!;
    private ScenarioViewModel _second = null!;

    public async Task InitializeAsync()
    {
        var first = DesktopApp.Scenario("First");
        var second = DesktopApp.Scenario("Second");
        _app = await DesktopApp.StartAsync(new InMemoryReportStore(), first, second);
        _first = _app.Row(first);
        _second = _app.Row(second);
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    // ---- Черновик ----

    /// <summary>Всё, чем пользователь уходит из редактора; второй аргумент — куда должен попасть.</summary>
    public static TheoryData<string> WaysOut => ["select", "add", "run", "close"];

    private async Task<bool> LeaveAsync(string way)
    {
        switch (way)
        {
            case "select":
                await _app.SelectAsync(_second);
                return _app.Sidebar.SelectedScenario == _second;
            case "add":
                await _app.Sidebar.AddScenarioCommand.ExecuteAsync(null);
                return _app.Sidebar.Scenarios.Count == 3;
            case "run":
                await _app.Sidebar.RunScenarioCommand.ExecuteAsync(_second);
                return _app.Runs.Any(r => r.Scenario == _second.Model);
            default:
                return await _app.Shell.PrepareToCloseAsync();
        }
    }

    [Theory]
    [MemberData(nameof(WaysOut))]
    public async Task CancelKeepsTheDraftOnScreen(string way)
    {
        var editor = _app.Editor;
        editor.ConcurrentUsers = 77;
        _app.Dialog.Answer = DialogChoice.Cancel;

        Assert.False(await LeaveAsync(way));

        Assert.Single(_app.Dialog.Questions);
        Assert.Same(editor, _app.Editor);
        Assert.Same(_first, _app.Sidebar.SelectedScenario);
        Assert.Equal(77, editor.ConcurrentUsers);
        Assert.Equal(2, _app.Sidebar.Scenarios.Count);
        Assert.Empty(_app.Runs);
    }

    [Theory]
    [MemberData(nameof(WaysOut))]
    public async Task SaveWritesTheDraftAndLeavesWithOneQuestion(string way)
    {
        _app.Editor.ConcurrentUsers = 77;
        _app.Dialog.Answer = DialogChoice.Primary;

        Assert.True(await LeaveAsync(way));

        Assert.Single(_app.Dialog.Questions);
        Assert.Equal(77, (await _app.Repository.LoadAsync(_first.Model.Id))!.Load.ConcurrentUsers);
    }

    [Theory]
    [MemberData(nameof(WaysOut))]
    public async Task DiscardLeavesTheScenarioAsItWas(string way)
    {
        _app.Editor.ConcurrentUsers = 77;
        _app.Dialog.Answer = DialogChoice.Alternative;

        Assert.True(await LeaveAsync(way));

        Assert.Single(_app.Dialog.Questions);
        Assert.Equal(2, _first.Model.Load.ConcurrentUsers);
        Assert.Equal(2, (await _app.Repository.LoadAsync(_first.Model.Id))!.Load.ConcurrentUsers);
    }

    [Theory]
    [MemberData(nameof(WaysOut))]
    public async Task UntouchedEditorDoesNotAsk(string way)
    {
        _app.Editor.ConcurrentUsers = 77;
        _app.Editor.ConcurrentUsers = 2; // вернули как было — правки нет

        Assert.True(await LeaveAsync(way));

        Assert.Empty(_app.Dialog.Questions);
    }

    [Fact]
    public async Task InvalidDraftIsNotOfferedToBeSaved()
    {
        _app.Editor.Target = "ftp://nope";
        _app.Dialog.Answer = DialogChoice.Primary;

        await _app.SelectAsync(_second);

        var question = Assert.Single(_app.Dialog.Questions);
        Assert.True(question.IsDestructive);
        Assert.Null(question.Alternative);
        Assert.Equal("http://127.0.0.1:1/", _first.Target);
        Assert.Same(_second, _app.Editor.Scenario);
    }

    [Fact]
    public void ChangedStepIsAnUnsavedEdit()
    {
        _first.Model.Requests.Add(new RequestStep { Path = "/a", Headers = { ["X"] = "1" } });
        _app.Editor.CancelCommand.Execute(null);
        Assert.False(_app.Editor.HasUnsavedWork);

        var notified = 0;
        _app.Editor.DraftChanged += () => notified++;
        _app.Editor.Requests[0].Path = "/b";
        Assert.Equal(1, notified);
        Assert.True(_app.Editor.HasUnsavedWork);

        _app.Editor.Requests[0].Path = "/a";
        Assert.False(_app.Editor.HasUnsavedWork);

        _app.Editor.Requests[0].Headers[0].Value = "2";
        Assert.True(_app.Editor.HasUnsavedWork);
        _app.Editor.Requests[0].Headers[0].Value = "1";
        _app.Editor.Requests[0].Body = "{}";
        Assert.True(_app.Editor.HasUnsavedWork);
        _app.Editor.Requests[0].Body = "";
        Assert.False(_app.Editor.HasUnsavedWork);

        _app.Editor.AddRequestCommand.Execute(null);
        Assert.True(_app.Editor.HasUnsavedWork);
    }

    // ---- Прогон ----

    private async Task<TestRunViewModel> StartRunAsync()
    {
        await _app.Sidebar.RunScenarioCommand.ExecuteAsync(_first);
        var run = Assert.IsType<TestRunViewModel>(_app.Bench.Result);
        Assert.True(run.IsRunning);
        return run;
    }

    [Theory]
    [InlineData("select")]
    [InlineData("add")]
    [InlineData("run")]
    public async Task StayingKeepsTheRunGoing(string way)
    {
        var run = await StartRunAsync();
        _app.Dialog.Answer = DialogChoice.Cancel;

        Assert.False(await LeaveAsync(way));

        Assert.Single(_app.Dialog.Questions);
        Assert.Same(run, _app.Bench.Run);
        Assert.Same(_first, _app.Sidebar.SelectedScenario);
        Assert.True(run.IsRunning);
    }

    [Theory]
    [InlineData("select")]
    [InlineData("add")]
    [InlineData("run")]
    public async Task LeavingStopsTheRunAfterOneQuestion(string way)
    {
        var run = await StartRunAsync();
        _app.Dialog.Answer = DialogChoice.Primary;

        Assert.True(await LeaveAsync(way));

        Assert.Single(_app.Dialog.Questions);
        Assert.NotSame(run, (_app.Shell.CurrentPage as BenchViewModel)?.Run);
        await run.StartCommand.ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(run.IsRunning);
    }

    // ---- Удаление ----

    [Fact]
    public async Task DeleteAsksAndCancelKeepsTheScenario()
    {
        _app.Dialog.Answer = DialogChoice.Cancel;

        await _app.Sidebar.DeleteScenarioCommand.ExecuteAsync(_first);

        var question = Assert.Single(_app.Dialog.Questions);
        Assert.Contains("First", question.Title);
        Assert.True(question.IsDestructive);
        Assert.Contains(_first, _app.Sidebar.Scenarios);
        Assert.NotNull(await _app.Repository.LoadAsync(_first.Model.Id));
    }

    [Fact]
    public async Task DeletingTheScenarioWithADraftAsksOnce()
    {
        _app.Editor.ConcurrentUsers = 77;
        _app.Dialog.Answer = DialogChoice.Primary;

        await _app.Sidebar.DeleteScenarioCommand.ExecuteAsync(_first);

        Assert.Single(_app.Dialog.Questions);
        Assert.Null(await _app.Repository.LoadAsync(_first.Model.Id));
        Assert.Same(_second, _app.Sidebar.SelectedScenario);
        Assert.Same(_second, _app.Editor.Scenario);
    }

    [Fact]
    public async Task DeletingTheRunningScenarioSaysSoAndStopsTheRun()
    {
        var run = await StartRunAsync();
        _app.Dialog.Answer = DialogChoice.Primary;

        await _app.Sidebar.DeleteScenarioCommand.ExecuteAsync(_first);

        Assert.Contains(Localization.Strings.Instance.Root.Scenarios.DeleteStopsRun, Assert.Single(_app.Dialog.Questions).Message);
        await run.StartCommand.ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(run.IsRunning);
    }

    [Fact]
    public async Task DeletingAnotherScenarioLeavesTheDraftAlone()
    {
        var editor = _app.Editor;
        editor.ConcurrentUsers = 77;
        _app.Dialog.Answer = DialogChoice.Primary;

        await _app.Sidebar.DeleteScenarioCommand.ExecuteAsync(_second);

        Assert.Single(_app.Dialog.Questions);
        Assert.Same(editor, _app.Editor);
        Assert.Equal(77, editor.ConcurrentUsers);
        Assert.Equal([_first], _app.Sidebar.Scenarios);
    }
}
