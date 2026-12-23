using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Settings.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Bloc;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.Widgets;

namespace NetBench.Features.TestRun.Presentation.Mobile;

/// <summary>
/// Перед первым прогоном — вопрос, есть ли разрешение нагружать этот сервер. Нагрузочный инструмент легко принять
/// за средство DoS; ответ сохраняется в настройках, и дальше прогоны стартуют без вопросов.
/// </summary>
public static class RunConsent
{
    /// <returns><c>true</c>, если прогон можно начинать.</returns>
    public static async Task<bool> EnsureAsync(BuildContext context, LoadScenario scenario)
    {
        var store = RepositoryProvider<IAppSettingsStore>.ReadOf(context);
        if (store.Current.OwnTargetsConfirmed)
            return true;

        var strings = Translations<Strings>.ReadOf(context);
        var palette = NetBenchTheme.PaletteOf(context);

        // Спрашиваем про конкретный адрес и нагрузку: на общий вопрос отвечают не глядя.
        var confirmed = await AppDialog.ConfirmAsync(
            context,
            strings.Mobile.ConsentTitle,
            strings.Mobile.ConsentMessage,
            strings.Mobile.ConsentConfirm,
            strings.Common.Cancel,
            new Container(
                padding: EdgeInsets.All(12),
                decoration: new BoxDecoration(
                    Color: palette.IsDark ? palette.BgSelected : palette.BgPanel,
                    BorderRadius: BorderRadius.Circular(10)),
                child: new Column(
                    mainAxisSize: MainAxisSize.Min,
                    crossAxisAlignment: CrossAxisAlignment.Start,
                    spacing: 4,
                    children:
                    [
                        new Text(scenario.AddressLabel(), style: NetBenchText.Address(14, palette.Text)),
                        new Text(strings.LoadLabel(scenario.Load), style: NetBenchText.Ui(14, palette.TextMid)),
                    ])));

        if (confirmed)
            store.Save(store.Current with { OwnTargetsConfirmed = true });
        return confirmed;
    }
}
