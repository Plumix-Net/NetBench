using NetBench.Mobile.Theme;
using Plumix.Rendering;
using Plumix.Widgets;

namespace NetBench.Mobile.Controls;

/// <summary>Пояснение к результату: почему он неполный или с какими настройками получен.</summary>
public sealed class Notice(string text, string? actionLabel = null, Action? onAction = null, bool isError = false)
    : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        return new Container(
            padding: EdgeInsets.FromLTRB(14, 12, 14, actionLabel is null ? 12 : 2),
            decoration: new BoxDecoration(Color: palette.BgPanel, BorderRadius: BorderRadius.Circular(10)),
            child: new Column(
                crossAxisAlignment: CrossAxisAlignment.Start,
                children:
                [
                    new Text(text, style: NetBenchText.Ui(15, isError ? palette.Error : palette.Text, height: 1.4)),
                    .. actionLabel is not null && onAction is not null
                        ? new Widget[] { new TextAction(actionLabel, onAction, underlined: true) }
                        : [],
                ]));
    }
}

/// <summary>Заголовок раздела внутри экрана — обычным регистром.</summary>
public sealed class SectionTitle(string text) : StatelessWidget
{
    public override Widget Build(BuildContext context) => new Semantics(
        header: true,
        headingLevel: 2,
        child: new Text(
            text,
            style: NetBenchText.Ui(16, NetBenchTheme.PaletteOf(context).Text, Plumix.UI.FontWeight.W600)));
}
