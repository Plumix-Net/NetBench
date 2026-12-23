using Avalonia.Headless.XUnit;
using NetBench.Localization;
using NetBench.Mobile.Tests.Infrastructure;
using Xunit;

namespace NetBench.Mobile.Tests;

/// <summary>Правка сценария с его экрана: «Изменить» → форма → «Готово» или отмена.</summary>
public sealed class ScenarioEditorTests
{
    private static Strings En => Strings.Instance.Root;

    [AvaloniaFact]
    public async Task Done_SavesTheScenario_AndShowsItAtOnce()
    {
        var scenario = TestData.Scenario();
        using var app = await OpenEditorAsync(scenario);

        app.Tap("POST");
        app.Tap("25");
        app.Tap(En.Mobile.Done);
        await app.PumpUntilAsync(() => app.HasLabel(En.Mobile.Change), "the scenario is shown again");

        Assert.True(app.Shows($"POST {scenario.Target}"));
        Assert.True(app.Shows(En.Mobile.UserCount(25)));
        var saved = Assert.Single(await app.ReadScenariosAsync());
        Assert.Equal(scenario.Id, saved.Id);
        Assert.Equal("POST", Assert.Single(saved.Requests).Method);
        Assert.Equal(25, saved.Load.ConcurrentUsers);
    }

    [AvaloniaFact]
    public async Task ValueFromDesktop_IsOfferedAsOneMorePreset()
    {
        using var app = await OpenEditorAsync(TestData.Scenario(seconds: 20));

        Assert.True(app.GetByLabel(En.DurationLabel(TimeSpan.FromSeconds(20))).IsSelected());
    }

    [AvaloniaFact]
    public async Task Cancel_WithEdits_AsksWhatToDo()
    {
        using var app = await OpenEditorAsync(TestData.Scenario());
        app.Tap("25");

        app.Tap(En.Common.Cancel);
        Assert.True(app.HasLabel(En.Scenarios.Editor.UnsavedTitle));
        Assert.True(app.Shows(En.Bench.DiffUsers("50")));
        app.Tap(En.Scenarios.Editor.KeepEditing);
        Assert.True(app.GetByLabel("25").IsSelected());

        app.Tap(En.Common.Cancel);
        app.Tap(En.Scenarios.Editor.Discard);
        Assert.True(app.HasLabel(En.Mobile.Change));
        Assert.Equal(50, Assert.Single(await app.ReadScenariosAsync()).Load.ConcurrentUsers);
    }

    [AvaloniaFact]
    public async Task Cancel_WithoutEdits_LeavesSilently()
    {
        using var app = await OpenEditorAsync(TestData.Scenario());

        app.Tap(En.Common.Cancel);

        Assert.False(app.HasLabel(En.Scenarios.Editor.UnsavedTitle));
        Assert.True(app.HasLabel(En.Mobile.Change));
    }

    private static async Task<MobileHarness> OpenEditorAsync(Features.Scenarios.Domain.LoadScenario scenario)
    {
        var app = new MobileHarness(dataDirectory: await TestData.SeedAsync(scenario));
        await app.PumpUntilAsync(() => app.HasLabel(scenario.Name), "the scenario is listed");
        app.Tap(scenario.Name);
        app.Tap(En.Mobile.Change);
        return app;
    }
}
