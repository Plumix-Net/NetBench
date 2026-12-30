using NetBench.Localization;
using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Mobile.Controls;

/// <summary>
/// Каркас экрана: шапка, прокручиваемое содержимое и прижатая к низу панель действий. На планшете колонка не
/// растягивается во всю ширину — строки таблиц иначе не прочесть.
/// </summary>
public static class ScreenLayout
{
    /// <summary>Отступ содержимого от краёв экрана.</summary>
    public const double Gutter = 20;

    private const double MaxWidth = 640;

    public static Widget Body(params Widget[] children) => new SafeArea(Constrain(new Column(
        crossAxisAlignment: CrossAxisAlignment.Stretch,
        children: children)));

    public static Widget Constrain(Widget child) => new Align(
        alignment: Alignment.TopCenter,
        heightFactor: 1,
        child: new ConstrainedBox(new BoxConstraints(MaxWidth: MaxWidth), child));

    /// <summary>Прокручиваемая часть: занимает всё место между шапкой и панелью действий.</summary>
    public static Expanded Scroll(IReadOnlyList<Widget> children, ScrollController? controller = null) => new(
        new SingleChildScrollView(
            controller: controller,
            padding: EdgeInsets.FromLTRB(Gutter, 16, Gutter, 24),
            child: new Column(crossAxisAlignment: CrossAxisAlignment.Stretch, children: children)));

    /// <summary>Крупный заголовок экрана, с которого начинают, — без «назад».</summary>
    public static Padding RootHeader(NetBenchPalette palette, string title, Widget action) => new(
        EdgeInsets.FromLTRB(Gutter, 8, 8, 4),
        new Row(
            spacing: 8,
            children:
            [
                new Expanded(new Semantics(
                    header: true,
                    headingLevel: 1,
                    child: new Text(
                        title,
                        style: NetBenchText.Ui(28, palette.Text, FontWeight.Bold),
                        maxLines: 2,
                        overflow: TextOverflow.Ellipsis))),
                action,
            ]));
}

/// <summary>Шапка вложенного экрана: «назад», заголовок и действия справа.</summary>
public sealed class TopBar(string title, IReadOnlyList<Widget>? actions = null, Action? onBack = null) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        return new Padding(
            EdgeInsets.FromLTRB(4, 2, 8, 2),
            new Row(
                children:
                [
                    new IconButton(
                        icon: new Icon(Icons.ArrowBackIosNewRounded, size: 20, color: palette.Text),
                        // MaybePop: экран с идущим прогоном или правками сначала спросит
                        onPressed: onBack ?? (() => _ = Navigator.Of(context).MaybePop()),
                        tooltip: Translations<Strings>.Of(context).Mobile.Back),
                    new Expanded(new Semantics(
                        header: true,
                        headingLevel: 1,
                        child: new Text(
                            title,
                            style: NetBenchText.Ui(18, palette.Text, FontWeight.W600),
                            maxLines: 1,
                            overflow: TextOverflow.Ellipsis))),
                    .. actions ?? [],
                ]));
    }
}

/// <summary>Панель действий внизу экрана, отделённая линией от прокрутки.</summary>
public sealed class BottomBar(params Widget[] children) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        return new Container(
            decoration: new BoxDecoration(
                Color: palette.BgBase,
                Border: new Border(top: new BorderSide(palette.Border))),
            child: new SafeArea(
                top: false,
                child: ScreenLayout.Constrain(new Padding(
                    EdgeInsets.FromLTRB(ScreenLayout.Gutter, 12, ScreenLayout.Gutter, 12),
                    new Column(
                        mainAxisSize: MainAxisSize.Min,
                        crossAxisAlignment: CrossAxisAlignment.Stretch,
                        spacing: 10,
                        children: children)))));
    }
}

/// <summary>Пара «Проверить» и «Запустить»: проверка уже, запуск — главное действие.</summary>
public sealed class RunActions(string runLabel, Action? onRun, Action? onCheck) : StatelessWidget
{
    public override Widget Build(BuildContext context) => new Row(
        spacing: 8,
        children:
        [
            new Expanded(
                new AppButton(Translations<Strings>.Of(context).Bench.CheckAction, onCheck, AppButtonKind.Secondary),
                flex: 9),
            new Expanded(new AppButton(runLabel, onRun), flex: 16),
        ]);
}
