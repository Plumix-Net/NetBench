using Avalonia.Headless.XUnit;
using NetBench.Features.Settings.Domain;
using NetBench.Localization;
using NetBench.Mobile.Tests.Infrastructure;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.UI;
using Plumix.Widgets;
using Xunit;

namespace NetBench.Mobile.Tests;

/// <summary>
/// То, что слышит TalkBack/VoiceOver: у всего нажимаемого есть имя и роль, выбор объявляется,
/// жест «свайп — удалить» продублирован действием. И крупный шрифт не уводит главные кнопки за экран.
/// </summary>
public sealed class AccessibilityTests
{
    private static Strings En => Strings.Instance.Root;

    [AvaloniaFact]
    public async Task EveryScreen_TappableNodesHaveNameAndRole()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });

        app.OpenNewTest(target.Url);
        AssertTappablesNamed(app, "new test");
        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        AssertTappablesNamed(app, "run");
        await app.StopRunAsync();
        AssertTappablesNamed(app, "result");
        app.Tap(En.Mobile.More);
        AssertTappablesNamed(app, "menu");
        app.Tap(En.Bench.SaveAsScenario);
        AssertTappablesNamed(app, "save dialog");
        app.Tap(En.Common.Cancel);

        app.Tap(En.Mobile.Change);
        AssertTappablesNamed(app, "editor");
        app.Tap(app.Nodes().First(node => node.Label.Contains(En.Bench.HeadersAndBody, StringComparison.Ordinal)));
        app.Tap(En.Bench.AddHeader);
        AssertTappablesNamed(app, "headers");
        app.Tap(En.Common.Cancel);
        app.Tap(En.Common.Cancel);
        app.Tap(En.Mobile.Back);
        AssertTappablesNamed(app, "home");

        app.Tap(En.Settings.OpenSettings);
        AssertTappablesNamed(app, "settings");
        app.Tap(En.Settings.About);
        AssertTappablesNamed(app, "about");
    }

    [AvaloniaFact]
    public void ScreenTitlesAndSections_AreHeadings()
    {
        using var app = new MobileHarness();
        AssertHeading(app.GetByLabel(En.Bench.NewTest), 1);

        app.Tap(En.Settings.OpenSettings);
        AssertHeading(app.GetByLabel(En.Settings.Title), 1);
        AssertHeading(app.GetByLabel(En.Settings.Language), 2);
    }

    /// <summary>VoiceOver узнаёт заголовок только по уровню: одного IsHeader ему мало.</summary>
    [AvaloniaFact]
    public async Task EveryHeader_HasHeadingLevel()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });

        app.OpenNewTest(target.Url);
        AssertHeadersHaveLevel(app, "new test");
        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        AssertHeadersHaveLevel(app, "run");
        await app.StopRunAsync();
        AssertHeadersHaveLevel(app, "result");
        app.Tap(En.Mobile.More);
        AssertHeadersHaveLevel(app, "menu");
        app.Tap(En.Bench.SaveAsScenario);
        AssertHeadersHaveLevel(app, "save dialog");
        app.Tap(En.Common.Cancel);
        app.Tap(En.Mobile.Change);
        AssertHeadersHaveLevel(app, "editor");
        app.Tap(En.Common.Cancel);
        app.Tap(En.Mobile.Back);
        AssertHeadersHaveLevel(app, "home");
    }

    /// <summary>С ролью ProgressBar TalkBack ждёт число и читает время прогона как «0.0».</summary>
    [AvaloniaFact]
    public async Task RunProgress_IsReadAsText()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });
        app.OpenNewTest(target.Url);
        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();

        var progress = app.GetByLabel(En.Mobile.Progress);

        Assert.NotEmpty(progress.Value);
        Assert.DoesNotContain(app.Nodes(), static node => node.Role == SemanticsRole.ProgressBar);
        await app.StopRunAsync();
    }

    /// <summary>enableSuggestions: false на Android превращает клавиатуру в парольную — без «/».</summary>
    [AvaloniaFact]
    public void UrlField_KeepsUrlKeyboard()
    {
        using var app = new MobileHarness();

        var url = app.Widgets<TextField>().Single(static field => Equals(field.KeyboardType, TextInputType.Url));

        Assert.True(url.EnableSuggestions);
        Assert.False(url.Autocorrect);
        Assert.False(url.EnableIMEPersonalizedLearning);
    }

    [AvaloniaFact]
    public void SettingsOptions_AnnounceSelectedState()
    {
        using var app = new MobileHarness();
        app.Tap(En.Settings.OpenSettings);

        // «Как в системе» есть и в языке, и в теме — берём первую группу (язык)
        var system = app.Nodes().First(node => node.Label == En.Settings.LanguageSystem);
        Assert.True(system.Flags.HasFlag(SemanticsFlags.IsSelected));
        Assert.True(system.Flags.HasFlag(SemanticsFlags.IsInMutuallyExclusiveGroup));
        Assert.False(app.GetByLabel("English").Flags.HasFlag(SemanticsFlags.IsSelected));

        app.Tap("English");

        Assert.True(app.GetByLabel("English").Flags.HasFlag(SemanticsFlags.IsSelected));
        Assert.False(app.Nodes().First(node => node.Label == En.Settings.LanguageSystem)
            .Flags.HasFlag(SemanticsFlags.IsSelected));
    }

    [AvaloniaFact]
    public async Task ScenarioRow_DeleteIsAvailableWithoutSwipe()
    {
        var scenario = TestData.Scenario();
        var report = TestData.Report(scenario, DateTime.UtcNow);
        using var app = new MobileHarness(dataDirectory: await TestData.SeedAsync(scenario, [report], report));
        await app.PumpUntilAsync(() => app.HasLabel(scenario.Name), "the seeded row appears");

        app.PerformCustomAction(app.GetByLabel(scenario.Name), En.Mobile.Delete);
        Assert.True(app.HasLabel(En.Mobile.DeleteTitle(scenario.Name)));
        app.Tap(En.Mobile.Delete);

        await app.PumpUntilAsync(() => !app.HasLabel(scenario.Name), "the row disappears");
        // Вместе со сценарием — его прогоны и эталон, как и обещает вопрос
        await app.PumpUntilAsync(() => app.ReadHistory().Count == 0, "the runs are removed");
        Assert.Empty(await app.ReadScenariosAsync());
        Assert.Null(app.ReadBaseline(scenario.Id));
    }

    [AvaloniaFact]
    public async Task LargeFont_KeepsPrimaryActionsOnScreen()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true }, textScale: 2.0);

        AssertOnScreen(app, En.Settings.OpenSettings, En.Bench.CheckAction, En.Common.Run, "DELETE");

        app.OpenNewTest(target.Url);
        AssertOnScreen(app, En.Bench.CheckAction, En.Common.Run);

        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        AssertOnScreen(app, En.Mobile.StopRun);
        await app.StopRunAsync();
        AssertOnScreen(app, En.Mobile.Back, En.Mobile.ShareReport, En.Mobile.More, En.Bench.CheckAction, En.Mobile.RunAgain);

        app.Tap(En.Mobile.Change);
        AssertOnScreen(app, En.Common.Cancel, En.Mobile.Done, En.Common.Run);
        app.Tap(En.Common.Cancel);
        app.Tap(En.Mobile.Back);
        AssertOnScreen(app, En.Bench.NewTest, En.Settings.OpenSettings);
    }

    private static void AssertHeading(SemanticsNode node, int level)
    {
        Assert.True(node.Flags.HasFlag(SemanticsFlags.IsHeader), $"“{node.Label}” is not a header");
        Assert.Equal(level, node.HeadingLevel);
    }

    private static void AssertHeadersHaveLevel(MobileHarness app, string screen)
    {
        var headers = app.Nodes().Where(static node => node.Flags.HasFlag(SemanticsFlags.IsHeader)).ToList();
        Assert.NotEmpty(headers);
        Assert.All(headers, node => Assert.True(node.HeadingLevel > 0, $"{screen}: “{node.Label}” has no heading level"));
    }

    private static void AssertOnScreen(MobileHarness app, params string[] labels)
    {
        foreach (var label in labels)
            Assert.True(app.IsOnScreen(app.GetByLabel(label)), $"“{label}” is not fully on screen");
    }

    /// <summary>
    /// Нажимаемый узел без имени TalkBack читает как «кнопка без подписи», без роли — как текст,
    /// который непонятно что делает. Подложка поля ввода (узел над IsTextField) роль берёт от поля.
    /// </summary>
    private static void AssertTappablesNamed(MobileHarness app, string screen)
    {
        foreach (var node in app.Nodes().Where(static node => node.Actions.HasFlag(SemanticsActions.Tap) && !node.IsHidden))
        {
            // Затемнение под шторкой и диалогом — своё у Material, как во Flutter: имя есть, роли нет
            if (node.Label is "Scrim" or "Dismiss")
                continue;

            var where = $"{screen}: node {node.Id} at {node.GlobalRect}";
            Assert.False(node.Label.Length == 0 && node.Tooltip.Length == 0, $"{where} has no label");
            Assert.True(
                node.Flags.HasFlag(SemanticsFlags.IsButton)
                || node.Flags.HasFlag(SemanticsFlags.IsLink)
                || node.Flags.HasFlag(SemanticsFlags.IsTextField)
                || HasTextFieldChild(node),
                $"{where} “{node.Label}” has no role");
        }
    }

    private static bool HasTextFieldChild(SemanticsNode node)
    {
        var found = false;
        node.VisitChildren(child =>
        {
            found |= child.Flags.HasFlag(SemanticsFlags.IsTextField);
            return !found;
        });
        return found;
    }
}
