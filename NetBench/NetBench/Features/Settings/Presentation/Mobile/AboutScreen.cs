using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Licenses;
using NetBench.Mobile.Platform;
using NetBench.Mobile.Theme;
using Plumix.Bloc;
using Plumix.UI;
using Plumix.Material;
using Plumix.Slang;
using Plumix.Widgets;

namespace NetBench.Features.Settings.Presentation.Mobile;

/// <summary>
/// «О приложении»: версия и build (то же, что в сторах), ссылки на политику, условия,
/// обратную связь и исходники, лицензии открытого ПО (LicensePage из Plumix.Material).
/// </summary>
public sealed class AboutScreen : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);
        var version = strings.About.Version(AppInfo.Version, AppInfo.BuildNumber);

        return new Scaffold(body: ScreenLayout.Body(
            new TopBar(strings.About.Title),
            ScreenLayout.Scroll(
            [
                new Text(strings.App.Title, style: NetBenchText.Ui(22, palette.Text, FontWeight.Bold)),
                new SizedBox(height: 4),
                new Text(version, style: NetBenchText.Number(15, palette.TextMid)),
                new SizedBox(height: 14),
                new Text(strings.About.Description, style: NetBenchText.Ui(16, palette.Text, height: 1.45)),
                new SizedBox(height: 10),
                new Text(strings.About.PoweredBy, style: NetBenchText.Ui(15, palette.TextMid)),
                new SizedBox(height: 20),
                Link(context, palette, strings.About.Privacy, AppInfo.PrivacyPolicy),
                Link(context, palette, strings.About.Terms, AppInfo.Terms),
                Link(context, palette, strings.About.Feedback, AppInfo.Issues),
                Link(context, palette, strings.About.SourceCode, AppInfo.SourceCode),
                SettingsScreen.BuildNavigationRow(
                    palette,
                    strings.About.Licenses,
                    () => ShowLicenses(context, strings, version)),
            ])));
    }

    private static Semantics Link(BuildContext context, NetBenchPalette palette, string label, Uri uri) =>
        SettingsScreen.BuildNavigationRow(palette, label, () => _ = OpenAsync(context, uri), link: true);

    private static async Task OpenAsync(BuildContext context, Uri uri)
    {
        var platform = RepositoryProvider<IPlatformServices>.ReadOf(context);
        var messenger = ScaffoldMessenger.Of(context);
        var strings = Translations<Strings>.ReadOf(context);

        if (!await platform.OpenUrlAsync(uri))
            messenger.ShowSnackBar(new SnackBar(content: new Text(strings.About.OpenFailed)));
    }

    private static void ShowLicenses(BuildContext context, Strings strings, string version)
    {
        OssLicenses.Register();
        AboutDialogs.ShowLicensePage(
            context,
            applicationName: strings.App.Title,
            applicationVersion: version,
            applicationLegalese: strings.About.PoweredBy);
    }
}
