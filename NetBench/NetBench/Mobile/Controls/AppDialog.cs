using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.UI;
using Plumix.Widgets;
using Dialog = Plumix.Material.Dialog;

namespace NetBench.Mobile.Controls;

/// <summary>Вопрос поверх экрана: действия столбиком, чтобы длинные подписи не переносились.</summary>
public sealed class AppDialog(string title, string? text, IReadOnlyList<Widget> actions, Widget? content = null)
    : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        return new Dialog(
            backgroundColor: palette.IsDark ? palette.BgPanel : palette.BgBase,
            insetPadding: EdgeInsets.Symmetric(horizontal: 24, vertical: 24),
            shape: new RoundedRectangleBorder(borderRadius: BorderRadius.Circular(16)),
            constraints: new BoxConstraints(MaxWidth: 440),
            child: new SingleChildScrollView(
                padding: EdgeInsets.FromLTRB(20, 22, 20, 14),
                child: new Column(
                    mainAxisSize: MainAxisSize.Min,
                    crossAxisAlignment: CrossAxisAlignment.Stretch,
                    children:
                    [
                        new Semantics(
                            header: true,
                            headingLevel: 1,
                            child: new Text(title, style: NetBenchText.Ui(20, palette.Text, FontWeight.Bold, 1.25))),
                        .. text is null
                            ? Array.Empty<Widget>()
                            : [new SizedBox(height: 12), new Text(text, style: NetBenchText.Ui(15, palette.TextMid, height: 1.45))],
                        .. content is null ? Array.Empty<Widget>() : [new SizedBox(height: 16), content],
                        new SizedBox(height: 18),
                        new Column(
                            mainAxisSize: MainAxisSize.Min,
                            crossAxisAlignment: CrossAxisAlignment.Stretch,
                            spacing: 6,
                            children: actions),
                    ])));
    }

    /// <summary>Вопрос «сделать или отменить»; закрытие мимо кнопок — отказ.</summary>
    public static async Task<bool> ConfirmAsync(
        BuildContext context, string title, string? text, string confirm, string cancel, Widget? content = null) =>
        await MaterialDialogs.ShowDialog<bool>(context, dialog => new AppDialog(
            title,
            text,
            [
                new AppButton(confirm, () => Navigator.Pop(dialog, true)),
                new AppButton(cancel, () => Navigator.Pop(dialog, false), AppButtonKind.Plain),
            ],
            content));
}
