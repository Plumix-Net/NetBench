using Avalonia.Headless.XUnit;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Settings.Domain;
using NetBench.Localization;
using NetBench.Mobile.Tests.Infrastructure;
using Xunit;

namespace NetBench.Mobile.Tests;

/// <summary>Тест, который запустили, не сохраняя: живёт в истории, пока его не сохранят или не удалят.</summary>
public sealed class UnsavedTestTests
{
    private static LoadScenario QuickTest() => new()
    {
        Name = "Untitled test",
        Target = "https://api.example.com/health",
        IsQuickTest = true,
        Load = new LoadConfig { ConcurrentUsers = 10, Duration = TimeSpan.FromSeconds(15) },
    };

    [AvaloniaFact]
    public async Task List_ShowsItByAddress_AndTheTitleFollowsTheLanguage()
    {
        using var app = new MobileHarness(dataDirectory: await TestData.SeedAsync(
            history: [TestData.Report(QuickTest(), DateTime.UtcNow)]));
        var en = Strings.Instance.Root;
        Assert.True(app.HasLabel(en.Mobile.NotSaved));
        Assert.True(app.HasLabel("api.example.com/health"));

        // Язык меняют в настройках — как пользователь
        app.Tap(en.Settings.OpenSettings);
        app.Tap("Русский");
        Assert.Equal("ru-RU", app.ReadSettings().Culture);
        var ru = Strings.Instance.Root;
        app.Tap(ru.Mobile.Back);
        Assert.True(app.HasLabel(ru.Mobile.NotSaved));

        // В отчёте имя на языке запуска, а заголовок экрана — на текущем
        app.Tap("api.example.com/health");
        Assert.True(app.HasLabel(ru.Mobile.UntitledTest));
        Assert.False(app.HasLabel(en.Mobile.UntitledTest));
    }

    [AvaloniaFact]
    public async Task SaveAsScenario_KeepsItsRuns()
    {
        var test = QuickTest();
        using var app = new MobileHarness(dataDirectory: await TestData.SeedAsync(
            history: [TestData.Report(test, DateTime.UtcNow)]));
        var en = Strings.Instance.Root;

        app.Tap("api.example.com/health");
        app.Tap(en.Mobile.More);
        app.Tap(en.Bench.SaveAsScenario);
        // Имя уже подставлено из адреса
        app.Tap(en.Common.Save);
        await app.PumpUntilAsync(() => !app.HasLabel(en.Mobile.UntitledTest), "the test gets its name");

        var saved = Assert.Single(await app.ReadScenariosAsync());
        Assert.Equal(test.Id, saved.Id);
        Assert.Equal("api.example.com/health", saved.Name);
        Assert.False(saved.IsQuickTest);

        // Результат остался на месте, а в списке тест больше не «несохранённый»
        Assert.True(app.HasLabel(en.Mobile.ShareReport));
        app.Tap(en.Mobile.Back);
        Assert.False(app.HasLabel(en.Mobile.NotSaved));
        Assert.True(app.HasLabel("api.example.com/health"));
    }

    [AvaloniaFact]
    public async Task Delete_FromTheScreen_ReturnsToTheList()
    {
        using var app = new MobileHarness(dataDirectory: await TestData.SeedAsync(
            history: [TestData.Report(QuickTest(), DateTime.UtcNow)]));
        var en = Strings.Instance.Root;

        app.Tap("api.example.com/health");
        app.Tap(en.Mobile.More);
        app.Tap(en.Mobile.Delete);
        app.Tap(en.Mobile.Delete);

        // Больше показывать нечего — снова форма нового теста
        await app.PumpUntilAsync(() => app.HasLabel(en.Mobile.TestAddress), "the form replaces the empty list");
        Assert.Empty(app.ReadHistory());
    }

    [AvaloniaFact]
    public async Task Run_IsListedAfterwards()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });
        var en = Strings.Instance.Root;

        app.OpenNewTest(target.Url);
        app.Tap(en.Common.Run);
        await app.WaitForRunAsync();
        await app.StopRunAsync();
        app.Tap(en.Mobile.Back);

        Assert.True(app.HasLabel(en.Mobile.NotSaved));
        Assert.True(app.HasLabel(TargetUrl.ShortName(target.Url)));
    }
}
