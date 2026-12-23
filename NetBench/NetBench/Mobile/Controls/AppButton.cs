using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Mobile.Controls;

public enum AppButtonKind
{
    /// <summary>Главное действие экрана — одно.</summary>
    Primary,

    /// <summary>С рамкой, без заливки.</summary>
    Secondary,

    /// <summary>Только текст: отмена и действия внутри содержимого.</summary>
    Plain,
}

/// <summary>Кнопка во всю ширину места. Крупный шрифт ужимает подпись, а не обрезает её.</summary>
public sealed class AppButton(string label, Action? onPressed, AppButtonKind kind = AppButtonKind.Primary) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var text = new FittedBox(fit: BoxFit.ScaleDown, child: new Text(label, maxLines: 1));
        var style = NetBenchText.Ui(17, palette.Text, FontWeight.W600);
        var shape = new RoundedRectangleBorder(borderRadius: BorderRadius.Circular(12));
        var size = new Size(double.PositiveInfinity, 52);
        var padding = EdgeInsets.Symmetric(horizontal: 12, vertical: 8);

        return kind switch
        {
            AppButtonKind.Primary => new FilledButton(
                text,
                onPressed,
                style: FilledButton.StyleFrom(
                    foregroundColor: palette.OnPrimary,
                    backgroundColor: palette.Primary,
                    disabledForegroundColor: palette.TextDim,
                    disabledBackgroundColor: palette.BgSelected,
                    textStyle: style,
                    padding: padding,
                    minimumSize: size,
                    shape: shape)),
            AppButtonKind.Secondary => new OutlinedButton(
                text,
                onPressed,
                style: OutlinedButton.StyleFrom(
                    foregroundColor: palette.Text,
                    disabledForegroundColor: palette.TextDim,
                    textStyle: style,
                    padding: padding,
                    minimumSize: size,
                    side: new BorderSide(palette.BorderStrong),
                    shape: shape)),
            _ => new TextButton(
                text,
                onPressed,
                style: TextButton.StyleFrom(
                    foregroundColor: palette.Text,
                    disabledForegroundColor: palette.TextDim,
                    textStyle: style,
                    padding: padding,
                    minimumSize: new Size(double.PositiveInfinity, 48),
                    shape: shape)),
        };
    }
}

/// <summary>Действие строкой текста внутри содержимого: «Изменить», «Вернуть эти настройки».</summary>
public sealed class TextAction(string label, Action onPressed, bool underlined = false) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);

        return new TextButton(
            new Text(
                label,
                style: NetBenchText.Ui(15, palette.Text, FontWeight.W600)
                    .CopyWith(decoration: underlined ? TextDecoration.Underline : TextDecoration.None)),
            onPressed,
            style: TextButton.StyleFrom(
                foregroundColor: palette.Text,
                padding: EdgeInsets.Zero,
                minimumSize: new Size(44, 44),
                shape: new RoundedRectangleBorder(borderRadius: BorderRadius.Circular(6))));
    }
}
