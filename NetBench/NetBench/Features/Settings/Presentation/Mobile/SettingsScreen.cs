using System.Globalization;
using NetBench.Features.Settings.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Bloc;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Features.Settings.Presentation.Mobile;

/// <summary>
/// Настройки приложения: язык интерфейса и оформление.
/// Обе настройки применяются сразу — язык через <see cref="LocaleSettings{T}"/>
/// (перестраивает всех, кто читал строки из контекста), тема через <see cref="NetBenchTheme"/> —
/// и сохраняются в <see cref="IAppSettingsStore"/>, чтобы пережить перезапуск.
/// </summary>
public sealed class SettingsScreen : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        return new Scaffold(body: ScreenLayout.Body(
            new TopBar(strings.Settings.Title),
            ScreenLayout.Scroll(
            [
                new SectionTitle(strings.Settings.Language),
                BuildLanguageGroup(palette, strings),
                new SizedBox(height: 28),
                new SectionTitle(strings.Settings.Appearance),
                BuildThemeGroup(context, palette, strings),
                new SizedBox(height: 28),
                BuildNavigationRow(
                    palette,
                    strings.Settings.About,
                    () => _ = Navigator.Of(context).Push(new MaterialPageRoute(
                        static _ => new AboutScreen(),
                        new RouteSettings("about")))),
            ])));
    }

    /// <summary>
    /// StatefulBuilder: «как в системе» может разрешиться в ту же культуру, что уже активна, —
    /// тогда TranslationProvider ничего не перестроит, и галочку переставляем сами.
    /// </summary>
    private static StatefulBuilder BuildLanguageGroup(NetBenchPalette palette, Strings strings) =>
        new((context, setState) =>
        {
            var store = RepositoryProvider<IAppSettingsStore>.Of(context);
            var saved = store.Current.Culture;
            var current = Translations<Strings>.CultureOf(context);

            void Select(string? culture)
            {
                setState(() => store.Save(store.Current with { Culture = culture }));
                if (culture is null)
                    LocaleSettings<Strings>.UseDeviceLocale();
                else
                    LocaleSettings<Strings>.SetLocaleRaw(culture);
            }

            return BuildGroup(
                [
                    BuildOptionRow(
                        palette,
                        strings.Settings.LanguageSystem,
                        selected: saved is null,
                        onTap: saved is null ? null : () => Select(null)),
                    .. LocaleSettings<Strings>.SupportedCultures.Select(Widget (culture) =>
                    {
                        // Выбранной считаем только явно сохранённую культуру: «как в системе» тоже
                        // разрешается в одну из них, но это другой выбор.
                        var selected = saved is not null
                            && string.Equals(culture.Name, current.Name, StringComparison.OrdinalIgnoreCase);
                        return BuildOptionRow(
                            palette,
                            DisplayName(culture),
                            selected,
                            onTap: selected ? null : () => Select(culture.Name));
                    }),
                ]);
        });

    private static Column BuildThemeGroup(BuildContext context, NetBenchPalette palette, Strings strings)
    {
        var theme = NetBenchTheme.Of(context);

        // Повторный тап по выбранной строке ничего не делает.
        Widget Row(string label, ThemePreference preference) => BuildOptionRow(
            palette,
            label,
            selected: theme.Preference == preference,
            onTap: theme.Preference == preference ? null : () => theme.SetPreference(preference));

        return BuildGroup(
            [
                Row(strings.Settings.ThemeSystem, ThemePreference.System),
                Row(strings.Settings.ThemeDark, ThemePreference.Dark),
                Row(strings.Settings.ThemeLight, ThemePreference.Light),
            ]);
    }

    private static Column BuildGroup(IReadOnlyList<Widget> rows) =>
        new(crossAxisAlignment: CrossAxisAlignment.Stretch, children: rows);

    private static Semantics BuildOptionRow(NetBenchPalette palette, string label, bool selected, Action? onTap) => new(
        // Строки группы — взаимоисключающий выбор: TalkBack/VoiceOver объявляют «выбрано» у галочки.
        button: true,
        selected: selected,
        inMutuallyExclusiveGroup: true,
        child: new InkWell(
            onTap: onTap,
            child: BuildRow(
                palette,
                new Text(
                    label,
                    style: NetBenchText.Ui(16, palette.Text, selected ? FontWeight.W600 : FontWeight.Normal)),
                // Место под галочку занято всегда — иначе строки дёргаются при смене выбора.
                selected
                    ? new Icon(Icons.CheckRounded, size: 22, color: palette.Text)
                    : new SizedBox(width: 22, height: 22))));

    /// <summary>Строка-переход на другой экран (или внешняя ссылка — <paramref name="link"/>): подпись и стрелка.</summary>
    internal static Semantics BuildNavigationRow(NetBenchPalette palette, string label, Action onTap, bool link = false) =>
        new(
            button: !link,
            link: link,
            child: new InkWell(
                onTap: onTap,
                child: BuildRow(
                    palette,
                    new Text(label, style: NetBenchText.Ui(16, palette.Text)),
                    new Icon(
                        link ? Icons.OpenInNewRounded : Icons.ChevronRightRounded,
                        size: link ? 18 : 22,
                        color: palette.TextMid))));

    private static Container BuildRow(NetBenchPalette palette, Widget label, Widget trailing) => new(
        constraints: new BoxConstraints(MinHeight: 52),
        padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 10),
        decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
        child: new Row(spacing: 12, children: [new Expanded(label), trailing]));

    /// <summary>«ru-RU» → «Русский»: родное имя языка без страны, с заглавной буквы.</summary>
    private static string DisplayName(CultureInfo culture)
    {
        var native = culture.NativeName;
        var cut = native.IndexOf(" (", StringComparison.Ordinal);
        if (cut > 0)
            native = native[..cut];

        return native.Length == 0
            ? culture.Name
            : string.Concat(native[..1].ToUpper(culture), native[1..]);
    }
}
