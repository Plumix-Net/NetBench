using NetBench.Features.Bench.Presentation.Mobile;
using NetBench.Features.Report.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Presentation.Mobile;
using NetBench.Localization;
using NetBench.Mobile;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Features.Scenarios.Presentation.Mobile;

/// <summary>Чем закончилась правка запроса; <paramref name="Run"/> — сразу запустить прогон.</summary>
public sealed record RequestFormResult(LoadScenario Scenario, bool IsSaved, bool Run);

/// <summary>
/// Форма запроса и нагрузки. Одна на три случая: новый тест, он же вместо пустого списка при первом запуске, и
/// правка открытого сценария. Нагрузка — только в пределах <see cref="MobileLoadLimits"/>.
/// </summary>
public sealed class RequestFormScreen : StatefulWidget
{
    private RequestFormScreen(LoadScenario? source, bool isSaved, bool isHome)
    {
        Source = source;
        IsSaved = isSaved;
        IsHome = isHome;
    }

    /// <summary>Что правим; <c>null</c> — новый тест.</summary>
    public LoadScenario? Source { get; }

    /// <summary>Сценарий лежит в репозитории: правки в него и сохраняются.</summary>
    public bool IsSaved { get; }

    /// <summary>Форма заменяет пустой список — возвращаться некуда, зато нужен вход в настройки.</summary>
    public bool IsHome { get; }

    public static RequestFormScreen New() => new(source: null, isSaved: false, isHome: false);

    public static RequestFormScreen Home() => new(source: null, isSaved: false, isHome: true);

    /// <summary>Возвращает <see cref="RequestFormResult"/> или <c>null</c>, если правку отменили.</summary>
    public static RequestFormScreen Edit(LoadScenario source, bool isSaved) => new(source, isSaved, isHome: false);

    public override State CreateState() => new RequestFormScreenState();
}

internal sealed class RequestFormScreenState : State<RequestFormScreen>, IDisposable
{
    // Мобильная форма предлагает самые нужные методы; HEAD или PATCH из desktop остаётся доступным вариантом.
    private static readonly string[] _methods = ["GET", "POST", "PUT", "DELETE"];

    private readonly TextEditingController _url = new();
    private readonly TextEditingController _name = new();
    private readonly FocusNode _urlFocus = new();

    private LoadScenario _source = null!;
    private RequestStep _step = null!;
    private int _users;
    private TimeSpan _duration;
    private IReadOnlyList<string> _methodOptions = [];
    private IReadOnlyList<int> _userOptions = [];
    private IReadOnlyList<TimeSpan> _durationOptions = [];
    private string _initialUrl = string.Empty;
    private string _initialName = string.Empty;
    private bool _showUrlError;
    private bool _saving;

    private bool IsEdit => Widget.Source is not null;

    private bool HasSeveralSteps => _source.Requests.Count > 1;

    public override void InitState()
    {
        base.InitState();

        _source = Widget.Source is { } source ? MobileLoadLimits.Apply(source).Snapshot() : new LoadScenario { IsQuickTest = true };
        _step = _source.EffectiveSteps[0].Copy();
        _users = _source.Load.ConcurrentUsers;
        _duration = _source.Load.Duration;
        _initialUrl = _source.Target;
        // Служебное имя несохранённого теста пользователь не вводил — в поле ему не место.
        _initialName = Widget.IsSaved ? _source.Name : string.Empty;
        _url.Text = _initialUrl;
        _name.Text = _initialName;

        // Своё значение (20 с из desktop) — такой же вариант, как готовые: иначе не видно, что выбрано.
        _methodOptions = _methods.Contains(_step.Method) ? _methods : [.. _methods, _step.Method];
        _userOptions = [.. MobileLoadLimits.UserPresets.Append(_users).Distinct().Order()];
        _durationOptions = [.. MobileLoadLimits.DurationPresets.Append(_duration).Distinct().Order()];

        _url.AddListener(OnUrlChanged);
        _urlFocus.AddListener(OnUrlFocusChanged);
    }

    public override void Dispose()
    {
        _url.RemoveListener(OnUrlChanged);
        _urlFocus.RemoveListener(OnUrlFocusChanged);
        _url.Dispose();
        _name.Dispose();
        _urlFocus.Dispose();
        base.Dispose();
    }

    private void OnUrlChanged() => SetState(() =>
    {
        // Адрес исправили — следующую ошибку снова покажем не раньше, чем поле покинут.
        if (TargetUrl.FindProblem(_url.Text) == TargetProblem.None)
            _showUrlError = false;
    });

    // Недописанный адрес — не ошибка: ругаемся, только когда из поля ушли.
    private void OnUrlFocusChanged()
    {
        if (!_urlFocus.HasFocus && _url.Text.Trim().Length > 0 && Mounted)
            SetState(() => _showUrlError = TargetUrl.FindProblem(_url.Text) != TargetProblem.None);
    }

    // ---- Вид ----

    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        List<Widget> form =
        [
            BuildUrlField(strings),
            .. HasSeveralSteps
                ? new Widget[]
                {
                    new Text(
                        strings.Mobile.MultiStepHint(_source.Requests.Count.ToString(DisplayCulture.Current)),
                        style: NetBenchText.Ui(15, palette.TextMid, height: 1.4)),
                }
                :
                [
                    new PresetPicker<string>(
                        strings.Bench.Method,
                        _methodOptions,
                        _step.Method,
                        static method => method,
                        method => SetState(() => _step.Method = method)),
                    BuildPayloadRow(context, palette, strings),
                ],
            new PresetPicker<int>(
                strings.Bench.Users,
                _userOptions,
                _users,
                static users => users.ToString(DisplayCulture.Current),
                users => SetState(() => _users = users)),
            new PresetPicker<TimeSpan>(
                strings.Bench.Duration,
                _durationOptions,
                _duration,
                strings.DurationLabel,
                duration => SetState(() => _duration = duration)),
            IsEdit
                ? new LabeledField(
                    Widget.IsSaved ? strings.Scenarios.Editor.Name : strings.Mobile.NameToSave,
                    AutomationIds.ScenarioName,
                    _name,
                    placeholder: strings.Scenarios.Editor.NamePlaceholder,
                    action: TextInputAction.Done)
                : new Text(strings.Mobile.NewTestHint, style: NetBenchText.Ui(15, palette.TextMid, height: 1.45)),
            new Text(
                strings.Mobile.LimitsHint(
                    MobileLoadLimits.MaxUsers.ToString(DisplayCulture.Current),
                    MobileLoadLimits.MaxDuration.TotalMinutes.ToString(DisplayCulture.Current)),
                style: NetBenchText.Ui(14, palette.TextDim, height: 1.4)),
        ];

        // Панель действий — в теле, а не в слоте навигации: над открытой клавиатурой она остаётся видна.
        var scaffold = new Scaffold(body: ScreenLayout.Body(
            BuildHeader(context, palette, strings),
            ScreenLayout.Scroll([new Column(
                crossAxisAlignment: CrossAxisAlignment.Stretch,
                spacing: 18,
                children: form)]),
            new BottomBar(new RunActions(
                strings.Common.Run,
                _saving ? null : () => _ = RunAsync(context),
                _saving ? null : () => _ = CheckAsync(context)))));

        return IsEdit
            ? new PopScope<object>(
                canPop: false,
                onPopInvokedWithResult: (didPop, _) =>
                {
                    if (!didPop)
                        _ = CancelAsync(context);
                },
                child: scaffold)
            : scaffold;
    }

    private Widget BuildHeader(BuildContext context, NetBenchPalette palette, Strings strings)
    {
        if (Widget.IsHome)
            return ScreenLayout.RootHeader(palette, strings.Bench.NewTest, new SettingsButton());

        return IsEdit
            ? new FormHeader(
                strings.Mobile.RequestTitle,
                onCancel: () => _ = CancelAsync(context),
                onDone: _saving ? null : () => _ = ApplyAsync(context, run: false))
            : new TopBar(strings.Bench.NewTest);
    }

    private LabeledField BuildUrlField(Strings strings)
    {
        var problem = TargetUrl.FindProblem(_url.Text);
        // Схему дописали за пользователя — покажем, куда пойдут запросы: «10.0.2.2:8080» без подсказки
        // молча уходил в https и давал 100 % ошибок на http-стенде.
        var helper = TargetUrl.TryNormalize(_url.Text, out var url) && url != _url.Text.Trim()
            ? strings.Mobile.WillRequest(url)
            : problem == TargetProblem.None ? null : strings.Mobile.SchemeHint;

        return new LabeledField(
            HasSeveralSteps ? strings.Bench.SharedAddress : strings.Mobile.TestAddress,
            AutomationIds.RequestUrl,
            _url,
            placeholder: strings.Mobile.AddressPlaceholder,
            helper: helper,
            error: _showUrlError ? UrlError(strings, problem) : null,
            code: true,
            isUrl: true,
            // На первом экране клавиатура закрыла бы половину формы, которую человек ещё не видел.
            autofocus: !IsEdit && !Widget.IsHome,
            focusNode: _urlFocus,
            action: TextInputAction.Done);
    }

    private string? UrlError(Strings strings, TargetProblem problem) => problem switch
    {
        TargetProblem.None => null,
        TargetProblem.Empty => strings.Mobile.UrlEmpty,
        TargetProblem.NoHost => strings.Mobile.UrlNoHost(_url.Text.Trim().TrimEnd('/') + "//"),
        TargetProblem.UnsupportedScheme => strings.Mobile.UrlScheme,
        _ => strings.Mobile.UrlInvalid,
    };

    private Semantics BuildPayloadRow(BuildContext context, NetBenchPalette palette, Strings strings) => new(
        button: true,
        child: new InkWell(
            onTap: () => _ = EditPayloadAsync(context),
            child: new Container(
                constraints: new BoxConstraints(MinHeight: 56),
                padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 8),
                decoration: new BoxDecoration(Border: new Border(
                    top: new BorderSide(palette.Border),
                    bottom: new BorderSide(palette.Border))),
                child: new Row(
                    spacing: 8,
                    children:
                    [
                        new Expanded(new Column(
                            mainAxisSize: MainAxisSize.Min,
                            crossAxisAlignment: CrossAxisAlignment.Start,
                            spacing: 2,
                            children:
                            [
                                new Text(strings.Bench.HeadersAndBody, style: NetBenchText.Ui(16, palette.Text)),
                                new Text(strings.PayloadLabel(_step), style: NetBenchText.Ui(14, palette.TextMid)),
                            ])),
                        new Icon(Icons.ChevronRightRounded, size: 22, color: palette.TextMid),
                    ]))));

    // ---- Действия ----

    private async Task EditPayloadAsync(BuildContext context)
    {
        // Клавиатура адреса не должна всплыть снова, когда вернёмся
        _urlFocus.Unfocus();
        var result = await Navigator.Of(context).Push(new MaterialPageRoute(_ => new PayloadScreen(_step)));
        if (result is RequestStep edited && Mounted)
            SetState(() => _step = edited);
    }

    private async Task CheckAsync(BuildContext context)
    {
        if (TryBuild(context) is { } scenario && await CheckSheet.ShowAsync(context, scenario) && Mounted)
            await RunAsync(context);
    }

    private async Task RunAsync(BuildContext context)
    {
        if (TryBuild(context) is not { } scenario)
            return;

        _urlFocus.Unfocus();
        if (!await RunConsent.EnsureAsync(context, scenario) || !Mounted)
            return;

        if (IsEdit)
        {
            await ApplyAsync(context, run: true);
            return;
        }

        var route = new MaterialPageRoute(
            _ => new BenchScreen(scenario, isSaved: false, autoRun: true),
            new RouteSettings("scenario"));
        _ = Widget.IsHome ? Navigator.Of(context).Push(route) : Navigator.Of(context).PushReplacement(route);
    }

    /// <summary>
    /// «Готово» и «Запустить» при правке: сценарий записывается, несохранённый тест — только если ему дали имя.
    /// Не записалось — остаёмся в форме, правки целы.
    /// </summary>
    private async Task ApplyAsync(BuildContext context, bool run)
    {
        if (TryBuild(context) is not { } scenario)
            return;

        var navigator = Navigator.Of(context);
        var isSaved = !scenario.IsQuickTest;
        if (isSaved && (IsDirty(scenario) || !Widget.IsSaved))
        {
            var messenger = ScaffoldMessenger.Of(context);
            var strings = Translations<Strings>.ReadOf(context);

            SetState(() => _saving = true);
            var saved = await context.Read<ScenarioListCubit>().SaveScenarioAsync(scenario);
            if (!Mounted)
                return;

            if (!saved)
            {
                SetState(() => _saving = false);
                messenger.ShowSnackBar(new SnackBar(content: new Text(strings.Mobile.SaveFailed)));
                return;
            }
        }

        navigator.Pop(new RequestFormResult(scenario, isSaved, run));
    }

    private async Task CancelAsync(BuildContext context)
    {
        var navigator = Navigator.Of(context);
        var strings = Translations<Strings>.ReadOf(context);
        var draft = Draft(TargetUrl.TryNormalize(_url.Text, out var url) ? url : null);
        if (!IsDirty(draft))
        {
            navigator.Pop();
            return;
        }

        var canSave = draft is not null;
        var name = strings.DisplayNameOf(_source);
        var message = draft is null
            ? strings.Scenarios.Editor.DiscardMessage(name)
            : SettingsText.Difference(_source, draft) is { } difference
                ? strings.Mobile.UnsavedWas(difference)
                : strings.Scenarios.Editor.UnsavedMessage(name);

        switch (await UnsavedDialog.ShowAsync(context, message, canSave))
        {
            case UnsavedChoice.Save when Mounted:
                await ApplyAsync(context, run: false);
                break;
            case UnsavedChoice.Discard:
                navigator.Pop();
                break;
        }
    }

    // ---- Сценарий из формы ----

    /// <summary>Сценарий из формы; с негодным адресом — <c>null</c>, а ошибка появляется под полем.</summary>
    private LoadScenario? TryBuild(BuildContext context)
    {
        if (TargetUrl.TryNormalize(_url.Text, out var url))
            return Draft(url, Translations<Strings>.ReadOf(context).Mobile.UntitledTest);

        SetState(() => _showUrlError = true);
        _urlFocus.RequestFocus();
        return null;
    }

    /// <summary>
    /// Новый объект, а не правка исходного: до успешной записи список и экран сценария показывают старую версию.
    /// </summary>
    private LoadScenario? Draft(string? url, string? untitled = null)
    {
        if (url is null)
            return null;

        var name = _name.Text.Trim();
        var isQuickTest = !Widget.IsSaved && name.Length == 0;
        var scenario = new LoadScenario
        {
            Id = _source.Id,
            // Имя несохранённого теста видно только в экспорте: на экране он подписан адресом.
            Name = isQuickTest ? untitled ?? _source.Name : name,
            Target = url,
            IsQuickTest = isQuickTest,
            Load = new LoadConfig
            {
                ConcurrentUsers = _users,
                Duration = _duration,
                RampUp = _source.Load.RampUp > _duration ? _duration : _source.Load.RampUp,
                ThinkTime = _source.Load.ThinkTime,
            },
        };

        if (HasSeveralSteps)
            scenario.Requests.AddRange(_source.Requests.Select(static step => step.Copy()));
        else if (!RequestStep.IsPlainGet([_step]))
            scenario.Requests.Add(_step.Copy());
        return scenario;
    }

    private bool IsDirty(LoadScenario? draft) =>
        _name.Text.Trim() != _initialName.Trim()
        || (draft is null ? _url.Text.Trim() != _initialUrl.Trim() : !_source.HasSameSettings(draft));
}

/// <summary>Шапка формы правки: «Отмена», заголовок и «Готово».</summary>
public sealed class FormHeader(string title, Action onCancel, Action? onDone) : StatelessWidget
{
    public override Widget Build(BuildContext context)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        Widget Action(string label, Action? onPressed, FontWeight weight) => new TextButton(
            new Text(label, maxLines: 1),
            onPressed,
            style: TextButton.StyleFrom(
                foregroundColor: palette.Text,
                disabledForegroundColor: palette.TextDim,
                textStyle: NetBenchText.Ui(16, palette.Text, weight),
                padding: EdgeInsets.Symmetric(horizontal: 12, vertical: 8),
                minimumSize: new Size(44, 44)));

        return new Padding(
            EdgeInsets.FromLTRB(8, 2, 8, 2),
            new Row(
                children:
                [
                    Action(strings.Common.Cancel, onCancel, FontWeight.Normal),
                    // Место делит заголовок: крупный шрифт ужимает его, а не действия
                    new Expanded(new Semantics(
                        header: true,
                        headingLevel: 1,
                        child: new FittedBox(
                            fit: BoxFit.ScaleDown,
                            child: new Text(title, style: NetBenchText.Ui(17, palette.Text, FontWeight.W600), maxLines: 1)))),
                    Action(strings.Mobile.Done, onDone, FontWeight.W600),
                ]));
    }
}

public enum UnsavedChoice
{
    KeepEditing,
    Save,
    Discard,
}

/// <summary>Уход из формы с правками: сохранить, бросить или остаться.</summary>
public static class UnsavedDialog
{
    /// <param name="context">Экран с формой.</param>
    /// <param name="message">Что именно пропадёт.</param>
    /// <param name="canSave"><c>false</c> — в форме ошибка, сохранять нечего: предлагаем только бросить.</param>
    public static async Task<UnsavedChoice> ShowAsync(BuildContext context, string message, bool canSave)
    {
        var strings = Translations<Strings>.ReadOf(context).Scenarios.Editor;
        var save = Translations<Strings>.ReadOf(context).Common.Save;

        return await MaterialDialogs.ShowDialog<UnsavedChoice>(context, dialog =>
        {
            void Choose(UnsavedChoice choice) => Navigator.Pop(dialog, choice);

            var discard = new AppButton(strings.Discard, () => Choose(UnsavedChoice.Discard), AppButtonKind.Secondary);
            return new AppDialog(
                canSave ? strings.UnsavedTitle : strings.DiscardTitle,
                message,
                canSave
                    ?
                    [
                        new AppButton(save, () => Choose(UnsavedChoice.Save)),
                        discard,
                        new AppButton(strings.KeepEditing, () => Choose(UnsavedChoice.KeepEditing), AppButtonKind.Plain),
                    ]
                    :
                    [
                        new AppButton(strings.KeepEditing, () => Choose(UnsavedChoice.KeepEditing)),
                        discard,
                    ]);
        });
    }
}
