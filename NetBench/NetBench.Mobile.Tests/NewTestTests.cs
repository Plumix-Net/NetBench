using Avalonia.Headless.XUnit;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Settings.Domain;
using NetBench.Localization;
using NetBench.Mobile.Tests.Infrastructure;
using Xunit;

namespace NetBench.Mobile.Tests;

public sealed class NewTestTests
{
    private static Strings En => Strings.Instance.Root;

    private static IEnumerable<string> UserLabels =>
        MobileLoadLimits.UserPresets.Select(users => users.ToString(DisplayCulture.Current));

    private static IEnumerable<string> DurationLabels => MobileLoadLimits.DurationPresets.Select(En.DurationLabel);

    [AvaloniaFact]
    public void Presets_OfferOnlyLoadWithinMobileLimits()
    {
        using var app = new MobileHarness();

        app.OpenNewTest("127.0.0.1");

        // Ровно пресеты из MobileLoadLimits — свободного ввода больше лимита нет
        var users = app.Presets(UserLabels);
        var durations = app.Presets(DurationLabels);
        Assert.All(MobileLoadLimits.UserPresets, value => Assert.InRange(value, 1, MobileLoadLimits.MaxUsers));
        Assert.All(MobileLoadLimits.DurationPresets, value => Assert.True(value <= MobileLoadLimits.MaxDuration));

        // Значения по умолчанию — из LoadConfig, выбран ровно один пресет в каждом ряду
        var defaults = new LoadConfig();
        Assert.Single(users, node => node.IsSelected());
        Assert.True(users[IndexOf(MobileLoadLimits.UserPresets, defaults.ConcurrentUsers)].IsSelected());
        Assert.Single(durations, node => node.IsSelected());
        Assert.True(durations[IndexOf(MobileLoadLimits.DurationPresets, defaults.Duration)].IsSelected());
    }

    [AvaloniaFact]
    public void Preset_Tap_MovesSelectionWithinTheRow()
    {
        using var app = new MobileHarness();
        app.OpenNewTest("127.0.0.1");

        app.Tap(app.Presets(UserLabels)[^1]);
        app.Tap(app.Presets(DurationLabels)[^1]);

        var users = app.Presets(UserLabels);
        var durations = app.Presets(DurationLabels);
        Assert.Single(users, node => node.IsSelected());
        Assert.True(users[^1].IsSelected());
        Assert.Single(durations, node => node.IsSelected());
        Assert.True(durations[^1].IsSelected());
    }

    [AvaloniaFact]
    public async Task Run_WithLargestPresets_StartsWithinMobileLimits()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });
        app.OpenNewTest(target.Url);

        app.Tap(app.Presets(UserLabels)[^1]);
        app.Tap(app.Presets(DurationLabels)[^1]);
        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        await app.StopRunAsync();

        var report = Assert.Single(app.ReadHistory());
        Assert.True(report.Scenario.IsQuickTest);
        Assert.Equal(target.Url, report.Scenario.Target);
        Assert.Equal(MobileLoadLimits.MaxUsers, report.Scenario.Load.ConcurrentUsers);
        Assert.Equal(MobileLoadLimits.MaxDuration, report.Scenario.Load.Duration);
    }

    [AvaloniaFact]
    public void FirstLaunch_OpensTheForm_InsteadOfAnEmptyList()
    {
        using var app = new MobileHarness();

        Assert.True(app.HasLabel(En.Bench.NewTest));
        Assert.True(app.HasLabel(En.Settings.OpenSettings));
        Assert.False(app.HasLabel(En.Scenarios.MobileTitle));
        // Возвращаться некуда
        Assert.False(app.HasLabel(En.Mobile.Back));
    }

    [AvaloniaFact]
    public void BadAddress_IsReportedOnRun_AndDoesNotStart()
    {
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });
        app.OpenNewTest("http://");

        // Пока адрес набирают, ошибки нет
        Assert.False(app.Shows(En.Mobile.UrlNoHost("http://")));

        app.Tap(En.Common.Run);

        Assert.True(app.Shows(En.Mobile.UrlNoHost("http://")));
        Assert.False(app.HasLabel(En.Mobile.StopRun));
    }

    [AvaloniaFact]
    public async Task Check_SendsOneRequest_AndLeavesNoHistory()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness();
        app.OpenNewTest(target.Url);

        app.Tap(En.Bench.CheckAction);
        await app.PumpUntilAsync(() => app.HasLabel(En.Mobile.CheckAnswered("200 OK")), "the check is answered");

        Assert.Equal(1, target.Requests);
        app.Tap(En.Common.Close);
        Assert.False(app.HasLabel(En.Mobile.CheckAnswered("200 OK")));
        Assert.Empty(app.ReadHistory());
    }

    [AvaloniaFact]
    public async Task HeadersAndBody_GoIntoTheRun()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness(new AppSettings { OwnTargetsConfirmed = true });
        app.OpenNewTest(target.Url);
        app.Tap("POST");

        app.Tap(app.Nodes().First(node => node.Label.Contains(En.Bench.HeadersAndBody, StringComparison.Ordinal)));
        app.Tap(En.Bench.AddHeader);
        app.Tap(En.Bench.HeaderName);
        app.Type("bad name");
        app.Tap(En.Mobile.Done);
        Assert.True(app.Shows(En.Bench.HeaderInvalid));

        app.Tap(En.Bench.RemoveHeader);
        app.Tap(En.Bench.AddHeader);
        app.Tap(En.Bench.HeaderName);
        app.Type("X-Env");
        app.Tap(En.Bench.HeaderValue);
        app.Type("staging");
        app.Tap(En.Bench.Body);
        app.Type("{}");
        app.Tap(En.Mobile.Done);
        Assert.True(app.Shows($"{En.Bench.HeaderCount(1)}, {En.Bench.WithBody}"));

        app.Tap(En.Common.Run);
        await app.WaitForRunAsync();
        await app.StopRunAsync();

        var step = Assert.Single(Assert.Single(app.ReadHistory()).Scenario.Requests);
        Assert.Equal("POST", step.Method);
        Assert.Equal("staging", step.Headers["X-Env"]);
        Assert.Equal("{}", step.Body);
    }

    private static int IndexOf<T>(IReadOnlyList<T> values, T value)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(values[i], value))
                return i;
        }

        throw new InvalidOperationException($"{value} is not a preset");
    }
}
