using NetBench.Features.Scenarios.Domain;
using NetBench.Localization;
using NetBench.Mobile;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.Widgets;

namespace NetBench.Features.Scenarios.Presentation.Mobile;

/// <summary>Заголовки и тело запроса. «Готово» возвращает изменённую копию шага, отмена — <c>null</c>.</summary>
public sealed class PayloadScreen(RequestStep step) : StatefulWidget
{
    public RequestStep Step { get; } = step;

    public override State CreateState() => new PayloadScreenState();
}

internal sealed class PayloadScreenState : State<PayloadScreen>, IDisposable
{
    private readonly List<HeaderFields> _headers = [];
    private readonly TextEditingController _body = new();
    private bool _showErrors;

    public override void InitState()
    {
        base.InitState();
        foreach (var (name, value) in Widget.Step.Headers)
            _headers.Add(new HeaderFields(name, value));
        _body.Text = Widget.Step.Body ?? string.Empty;
    }

    public override void Dispose()
    {
        foreach (var header in _headers)
            header.Dispose();
        _body.Dispose();
        base.Dispose();
    }

    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        return new PopScope<object>(
            canPop: false,
            onPopInvokedWithResult: (didPop, _) =>
            {
                if (!didPop)
                    _ = CancelAsync(context);
            },
            child: new Scaffold(body: ScreenLayout.Body(
                new FormHeader(strings.Bench.HeadersAndBody, () => _ = CancelAsync(context), () => Apply(context)),
                ScreenLayout.Scroll(
                [
                    new SectionTitle(strings.Bench.Headers),
                    .. _headers.Select((header, index) => BuildHeader(palette, strings, header, index)),
                    new Align(
                        alignment: Alignment.CenterLeft,
                        child: new TextAction(
                            strings.Bench.AddHeader,
                            () => SetState(() => _headers.Add(new HeaderFields("", ""))),
                            underlined: true)),
                    new SizedBox(height: 18),
                    new LabeledField(
                        strings.Bench.Body,
                        AutomationIds.RequestBody,
                        _body,
                        placeholder: "{\"id\": 1}",
                        helper: strings.Bench.BodyHint,
                        code: true,
                        minLines: 5,
                        maxLines: 14),
                ]))));
    }

    private Padding BuildHeader(NetBenchPalette palette, Strings strings, HeaderFields header, int index) => new(
        EdgeInsets.FromLTRB(0, 12, 0, 6),
        new Row(
            crossAxisAlignment: CrossAxisAlignment.Start,
            children:
            [
                new Expanded(new Column(
                    crossAxisAlignment: CrossAxisAlignment.Stretch,
                    spacing: 10,
                    children:
                    [
                        new LabeledField(
                            strings.Bench.HeaderName,
                            AutomationIds.HeaderName(index),
                            header.Name,
                            placeholder: "Authorization",
                            error: _showErrors ? ErrorOf(strings, index) : null,
                            code: true),
                        new LabeledField(
                            strings.Bench.HeaderValue,
                            AutomationIds.HeaderValue(index),
                            header.Value,
                            code: true),
                    ])),
                new Padding(
                    EdgeInsets.FromLTRB(4, 24, 0, 0),
                    new IconButton(
                        icon: new Icon(Icons.Close, size: 22, color: palette.TextMid),
                        tooltip: strings.Bench.RemoveHeader,
                        onPressed: () => SetState(() =>
                        {
                            _headers.RemoveAt(index);
                            header.Dispose();
                        }))),
            ]));

    /// <summary>Пустая строка — не ошибка: её просто не будет в запросе.</summary>
    private string? ErrorOf(Strings strings, int index)
    {
        var name = _headers[index].Name.Text.Trim();
        if (_headers[index].IsEmpty)
            return null;
        if (!HttpHeaderName.IsValid(name))
            return strings.Bench.HeaderInvalid;

        // Имена заголовков не различают регистр.
        return _headers.Take(index).Any(h => h.Name.Text.Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            ? strings.Bench.HeaderDuplicate
            : null;
    }

    private RequestStep Draft()
    {
        var step = new RequestStep
        {
            Method = Widget.Step.Method,
            Path = Widget.Step.Path,
            Body = string.IsNullOrWhiteSpace(_body.Text) ? null : _body.Text,
        };
        foreach (var header in _headers.Where(static header => !header.IsEmpty))
            step.Headers[header.Name.Text.Trim()] = header.Value.Text.Trim();
        return step;
    }

    private bool HasErrors(Strings strings) => Enumerable.Range(0, _headers.Count).Any(i => ErrorOf(strings, i) is not null);

    private void Apply(BuildContext context)
    {
        if (HasErrors(Translations<Strings>.ReadOf(context)))
            SetState(() => _showErrors = true);
        else
            Navigator.Of(context).Pop(Draft());
    }

    private async Task CancelAsync(BuildContext context)
    {
        var navigator = Navigator.Of(context);
        var strings = Translations<Strings>.ReadOf(context);
        var canSave = !HasErrors(strings);
        if (canSave && Widget.Step.HasSamePayload(Draft()))
        {
            navigator.Pop();
            return;
        }

        var message = canSave ? strings.Mobile.UnsavedPayload : strings.Mobile.DiscardPayload;
        switch (await UnsavedDialog.ShowAsync(context, message, canSave))
        {
            case UnsavedChoice.Save when Mounted:
                Apply(context);
                break;
            case UnsavedChoice.Discard:
                navigator.Pop();
                break;
        }
    }

    private sealed class HeaderFields : IDisposable
    {
        public HeaderFields(string name, string value)
        {
            Name.Text = name;
            Value.Text = value;
        }

        public TextEditingController Name { get; } = new();

        public TextEditingController Value { get; } = new();

        public bool IsEmpty => Name.Text.Trim().Length == 0 && Value.Text.Trim().Length == 0;

        public void Dispose()
        {
            Name.Dispose();
            Value.Dispose();
        }
    }
}
