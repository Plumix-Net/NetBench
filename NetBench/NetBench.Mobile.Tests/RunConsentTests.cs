using Avalonia.Headless.XUnit;
using NetBench.Localization;
using NetBench.Mobile.Tests.Infrastructure;
using Xunit;

namespace NetBench.Mobile.Tests;

public sealed class RunConsentTests
{
    private static Strings En => Strings.Instance.Root;

    [AvaloniaFact]
    public async Task FirstRun_AsksForPermission_Once()
    {
        using var target = new LocalTarget();
        using var app = new MobileHarness();
        Assert.False(app.ReadSettings().OwnTargetsConfirmed);

        app.OpenNewTest(target.Url);
        app.Tap(En.Common.Run);
        Assert.True(app.HasLabel(En.Mobile.ConsentTitle));

        // «Отмена» — прогона нет, согласие не запомнено
        app.Tap(En.Common.Cancel);
        Assert.False(app.HasLabel(En.Mobile.ConsentTitle));
        Assert.False(app.HasLabel(En.Mobile.StopRun));
        Assert.False(app.ReadSettings().OwnTargetsConfirmed);

        app.Tap(En.Common.Run);
        Assert.True(app.HasLabel(En.Mobile.ConsentTitle));
        app.Tap(En.Mobile.ConsentConfirm);
        await app.WaitForRunAsync();
        // Согласие на диске — переживёт перезапуск
        Assert.True(app.ReadSettings().OwnTargetsConfirmed);
        await app.StopRunAsync();

        // Второй прогон стартует сразу, без диалога
        app.Tap(En.Mobile.Back);
        app.OpenNewTest(target.Url);
        app.Tap(En.Common.Run);
        Assert.False(app.HasLabel(En.Mobile.ConsentTitle));
        await app.WaitForRunAsync();
        await app.StopRunAsync();
    }
}
