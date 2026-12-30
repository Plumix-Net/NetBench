using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Mobile.Controls;

/// <summary>Пункт нижней шторки; <paramref name="IsDestructive"/> — красным: удаление.</summary>
public sealed record SheetAction<T>(string Label, IconData Icon, T Value, bool IsDestructive = false);

/// <summary>Нижние шторки: список действий и произвольное содержимое в одном оформлении.</summary>
public static class BottomSheets
{
    public static Task<T?> ShowAsync<T>(BuildContext context, WidgetBuilder builder)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        return MaterialBottomSheets.ShowModalBottomSheet<T>(
            context,
            // Шторка рисуется до низа экрана — последняя кнопка не должна лечь под жестовую панель.
            sheet => new SingleChildScrollView(
                padding: EdgeInsets.FromLTRB(20, 22, 20, 14 + MediaQuery.ViewPaddingOf(sheet).Bottom),
                child: builder(sheet)),
            backgroundColor: palette.IsDark ? palette.BgPanel : palette.BgBase,
            shape: new RoundedRectangleBorder(
                borderRadius: BorderRadius.Vertical(top: Radius.Circular(18))),
            isScrollControlled: true,
            useSafeArea: true);
    }

    public static Task<SheetAction<T>?> PickAsync<T>(
        BuildContext context, string title, IReadOnlyList<SheetAction<T>> actions) =>
        ShowAsync<SheetAction<T>>(context, sheet =>
        {
            var palette = NetBenchTheme.PaletteOf(sheet);

            return new Column(
                mainAxisSize: MainAxisSize.Min,
                crossAxisAlignment: CrossAxisAlignment.Stretch,
                children:
                [
                    Title(palette, title),
                    new SizedBox(height: 8),
                    .. actions.Select(Widget (action) =>
                    {
                        var color = action.IsDestructive ? palette.Error : palette.Text;
                        return new Semantics(button: true, child: new InkWell(
                            onTap: () => Navigator.Pop(sheet, action),
                            child: new Container(
                                constraints: new BoxConstraints(MinHeight: 52),
                                padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 8),
                                child: new Row(
                                    spacing: 14,
                                    children:
                                    [
                                        new Icon(action.Icon, size: 22, color: color),
                                        new Expanded(new Text(action.Label, style: NetBenchText.Ui(16, color))),
                                    ]))));
                    }),
                ]);
        });

    public static Semantics Title(NetBenchPalette palette, string text, bool isError = false) => new(
        header: true,
        headingLevel: 1,
        child: new Text(
            text,
            style: NetBenchText.Ui(20, isError ? palette.Error : palette.Text, FontWeight.Bold, 1.25)));
}
