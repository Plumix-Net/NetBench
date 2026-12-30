using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Mobile.Controls;

/// <summary>Поле ввода с подписью сверху и подсказкой или ошибкой снизу — целиком, в сколько угодно строк.</summary>
public sealed class LabeledField(
    string label,
    string identifier,
    TextEditingController controller,
    string? placeholder = null,
    string? helper = null,
    string? error = null,
    bool code = false,
    bool isUrl = false,
    bool autofocus = false,
    int minLines = 1,
    int maxLines = 1,
    FocusNode? focusNode = null,
    Action<string>? onSubmitted = null,
    TextInputAction action = TextInputAction.Next) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var style = code ? NetBenchText.Address(15, palette.Text) : NetBenchText.Ui(16, palette.Text);

        OutlineInputBorder Outline(Color color, double width = 1) => new(
            borderRadius: BorderRadius.Circular(10),
            borderSide: new BorderSide(color, width: width));

        return new Column(
            crossAxisAlignment: CrossAxisAlignment.Stretch,
            spacing: 6,
            children:
            [
                // Подпись — для глаз, скринридеру её отдаёт само поле
                new ExcludeSemantics(new FieldLabel(label)),
                new Semantics(
                    label: label,
                    identifier: identifier,
                    child: new TextField(
                        controller: controller,
                        focusNode: focusNode,
                        autofocus: autofocus,
                        minLines: minLines,
                        maxLines: maxLines,
                        keyboardType: isUrl ? TextInputType.Url : maxLines > 1 ? TextInputType.Multiline : TextInputType.Text,
                        textInputAction: maxLines > 1 ? TextInputAction.Newline : action,
                        autocorrect: !code,
                        // Не enableSuggestions: false — на Android он включает клавиатуру для паролей, без «/».
                        // Токены и адреса при этом не должны оседать в словаре клавиатуры
                        enableIMEPersonalizedLearning: !code,
                        onSubmitted: onSubmitted,
                        cursorColor: palette.Text,
                        style: style,
                        decoration: new InputDecoration(
                            hintText: placeholder,
                            hintStyle: style.CopyWith(color: palette.TextDim),
                            hintMaxLines: 1,
                            helperText: helper,
                            helperStyle: NetBenchText.Ui(14, palette.TextMid, height: 1.35),
                            helperMaxLines: 4,
                            errorText: error,
                            errorStyle: NetBenchText.Ui(14, palette.Error, height: 1.35),
                            errorMaxLines: 4,
                            filled: true,
                            fillColor: palette.BgField,
                            isDense: true,
                            contentPadding: EdgeInsets.Symmetric(horizontal: 14, vertical: 14),
                            border: Outline(palette.BorderStrong),
                            enabledBorder: Outline(palette.BorderStrong),
                            focusedBorder: Outline(palette.Text, 2),
                            errorBorder: Outline(palette.Error, 2),
                            focusedErrorBorder: Outline(palette.Error, 2)))),
            ]);
    }
}

public sealed class FieldLabel(string text) : StatelessWidget
{
    public override Widget Build(BuildContext context) =>
        new Text(text, style: NetBenchText.Ui(14, NetBenchTheme.PaletteOf(context).TextMid));
}
