using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Scenarios.Presentation.Mobile;
using NetBench.Features.TestRun.Domain;
using NetBench.Features.TestRun.Presentation.Mobile;
using NetBench.Localization;
using NetBench.Mobile;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Bloc;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>
/// Экран сценария — «Стенд» на телефоне: что проверяем, результат открытого прогона и все остальные. Прогон идёт
/// здесь же, и его результат встаёт на то же место.
/// </summary>
public sealed class BenchScreen(LoadScenario scenario, bool isSaved, bool autoRun = false) : StatelessWidget
{
    public override Widget Build(BuildContext context) => new BlocProvider<BenchCubit>(
        create: providerContext =>
        {
            var cubit = new BenchCubit(
                scenario,
                isSaved,
                RepositoryProvider<IReportStore>.Of(providerContext),
                RepositoryProvider<IBaselineStore>.Of(providerContext));
            if (autoRun)
                cubit.Start();
            return cubit;
        },
        child: new BenchBody());
}

internal sealed class BenchBody : StatefulWidget
{
    public override State CreateState() => new BenchBodyState();
}

internal sealed class BenchBodyState : State<BenchBody>, IDisposable
{
    private readonly ScrollController _scroll = new();

    public override void Dispose()
    {
        _scroll.Dispose();
        base.Dispose();
    }

    public override Widget Build(BuildContext context) => new BlocBuilder<BenchCubit, BenchState>(builder: BuildState);

    /// <summary>PopScope: идущий прогон нельзя бросить молча — сначала спрашиваем, потом останавливаем и сохраняем.</summary>
    private PopScope<object> BuildState(BuildContext context, BenchState state)
    {
        var strings = Translations<Strings>.Of(context);

        return new PopScope<object>(
            canPop: !state.IsRunning,
            onPopInvokedWithResult: (didPop, _) =>
            {
                if (!didPop)
                    _ = ConfirmLeaveAsync(context);
            },
            child: new Scaffold(
                body: ScreenLayout.Body(
                    new TopBar(strings.DisplayNameOf(state.Scenario), state.IsRunning ? [] : BuildActions(context, state, strings)),
                    ScreenLayout.Scroll(
                        [
                            BuildRequest(context, state, strings),
                            state.Live is { } live ? new LiveRunView(live) : BuildResult(context, state, strings),
                        ],
                        _scroll)),
                bottomNavigationBar: state.IsRunning
                    ? new RunSessionGuard(new BottomBar(
                        new Text(
                            strings.Mobile.KeepOpenHint,
                            style: NetBenchText.Ui(14, NetBenchTheme.PaletteOf(context).TextMid),
                            textAlign: TextAlign.Center),
                        new AppButton(strings.Mobile.StopRun, context.Read<BenchCubit>().Stop, AppButtonKind.Secondary)))
                    : new BottomBar(new RunActions(
                        state.Selected is null || state.SettingsDifference is not null
                            ? strings.Common.Run
                            : strings.Mobile.RunAgain,
                        () => _ = RunAsync(context),
                        () => _ = CheckAsync(context)))));
    }

    private IReadOnlyList<Widget> BuildActions(BuildContext context, BenchState state, Strings strings)
    {
        var color = NetBenchTheme.PaletteOf(context).Text;
        var more = new IconButton(
            icon: new Icon(Icons.MoreHorizRounded, size: 24, color: color),
            tooltip: strings.Mobile.More,
            onPressed: () => _ = ShowMenuAsync(context));

        return state.Selected is { } report
            ?
            [
                new IconButton(
                    icon: new Icon(Icons.IosShareRounded, size: 22, color: color),
                    tooltip: strings.Mobile.ShareReport,
                    onPressed: () => _ = ReportShare.ShowAsync(context, report)),
                more,
            ]
            : [more];
    }

    /// <summary>Что и какой нагрузкой проверяем. Пока идёт прогон, менять настройки поздно.</summary>
    private Container BuildRequest(BuildContext context, BenchState state, Strings strings)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var load = new Text(strings.LoadLabel(state.Scenario.Load), style: NetBenchText.Ui(15, palette.TextMid));

        return new Container(
            padding: EdgeInsets.FromLTRB(0, 0, 0, state.IsRunning ? 12 : 2),
            decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
            child: new Column(
                crossAxisAlignment: CrossAxisAlignment.Stretch,
                children:
                [
                    new Text(
                        state.Scenario.AddressLabel(),
                        style: NetBenchText.Address(14, palette.Text),
                        maxLines: 3,
                        overflow: TextOverflow.Ellipsis),
                    state.IsRunning
                        ? new Padding(EdgeInsets.Only(top: 4), load)
                        : new Row(
                            spacing: 12,
                            children:
                            [
                                new Expanded(load),
                                new TextAction(strings.Mobile.Change, () => _ = EditAsync(context)),
                            ]),
                ]));
    }

    private Widget BuildResult(BuildContext context, BenchState state, Strings strings)
    {
        if (state.Selected is null)
        {
            var palette = NetBenchTheme.PaletteOf(context);
            return new Padding(
                EdgeInsets.Only(top: 18),
                new Column(
                    crossAxisAlignment: CrossAxisAlignment.Stretch,
                    spacing: 8,
                    children:
                    [
                        new Semantics(
                            header: true,
                            headingLevel: 2,
                            child: new Text(
                                strings.Bench.NeverRunTitle,
                                style: NetBenchText.Ui(22, palette.Text, FontWeight.Bold))),
                        new Text(strings.Mobile.NeverRunHint, style: NetBenchText.Ui(15, palette.TextMid, height: 1.45)),
                    ]));
        }

        var cubit = context.Read<BenchCubit>();
        return new ResultView(
            state,
            onRestore: () => _ = RestoreAsync(context),
            onSave: () => _ = SaveAsync(context),
            onToggleBaseline: cubit.ToggleBaseline,
            onSelect: report =>
            {
                cubit.Select(report);
                ScrollToTop();
            });
    }

    private void ScrollToTop()
    {
        if (_scroll.HasClients)
            _scroll.JumpTo(0);
    }

    // ---- Запуск и проверка ----

    private async Task RunAsync(BuildContext context)
    {
        var cubit = context.Read<BenchCubit>();
        if (await RunConsent.EnsureAsync(context, cubit.State.Scenario) && Mounted)
            Start(cubit);
    }

    private void Start(BenchCubit cubit)
    {
        cubit.Start();
        ScrollToTop();
    }

    private async Task CheckAsync(BuildContext context)
    {
        if (await CheckSheet.ShowAsync(context, context.Read<BenchCubit>().State.Scenario) && Mounted)
            await RunAsync(context);
    }

    private async Task ConfirmLeaveAsync(BuildContext context)
    {
        var navigator = Navigator.Of(context);
        var cubit = context.Read<BenchCubit>();
        if (cubit.State.Live is not { } live)
            return;

        var strings = Translations<Strings>.ReadOf(context).TestRun;
        var (elapsed, duration) = ReportFormatting.Progress(live.Stats?.Elapsed ?? TimeSpan.Zero, live.Scenario.Load.Duration);
        if (!await AppDialog.ConfirmAsync(
                context, strings.LeaveTitle, strings.LeaveMessage(elapsed, duration), strings.LeaveConfirm, strings.LeaveStay))
            return;

        // Список за экраном должен показать уже новый итог, поэтому сначала отчёт в истории, потом уход.
        await cubit.StopAndSaveAsync();
        if (Mounted)
            navigator.Pop();
    }

    // ---- Правка сценария ----

    private async Task EditAsync(BuildContext context)
    {
        var cubit = context.Read<BenchCubit>();
        var result = await Navigator.Of(context).Push(new MaterialPageRoute(
            _ => RequestFormScreen.Edit(cubit.State.Scenario, cubit.State.IsSaved),
            new RouteSettings("request")));
        if (result is not RequestFormResult edited || !Mounted)
            return;

        cubit.Update(edited.Scenario, edited.IsSaved);
        // Разрешение на тест уже спросила форма.
        if (edited.Run)
            Start(cubit);
    }

    /// <summary>Вернуть сценарию настройки, с которыми шёл открытый прогон.</summary>
    private async Task RestoreAsync(BuildContext context)
    {
        var state = context.Read<BenchCubit>().State;
        if (state.Selected is not { } report)
            return;

        var scenario = report.Scenario.Snapshot();
        scenario.Name = state.Scenario.Name;
        scenario.IsQuickTest = state.Scenario.IsQuickTest;
        await ApplyAsync(context, MobileLoadLimits.Apply(scenario), state.IsSaved);
    }

    private async Task SaveAsync(BuildContext context)
    {
        var scenario = context.Read<BenchCubit>().State.Scenario;
        var name = await SaveScenarioDialog.ShowAsync(context, TargetUrl.ShortName(scenario.Target));
        if (name is null || !Mounted)
            return;

        var named = scenario.Snapshot();
        named.Name = name;
        named.IsQuickTest = false;
        if (await ApplyAsync(context, named, isSaved: true) && Mounted)
        {
            ScaffoldMessenger.Of(context).ShowSnackBar(new SnackBar(
                content: new Text(Translations<Strings>.ReadOf(context).Mobile.Saved(name))));
        }
    }

    /// <summary>Показать новые настройки; сохранённому сценарию — сначала записать. Не записалось — всё как было.</summary>
    private async Task<bool> ApplyAsync(BuildContext context, LoadScenario scenario, bool isSaved)
    {
        var cubit = context.Read<BenchCubit>();
        var messenger = ScaffoldMessenger.Of(context);
        var strings = Translations<Strings>.ReadOf(context);

        if (isSaved && !await context.Read<ScenarioListCubit>().SaveScenarioAsync(scenario))
        {
            messenger.ShowSnackBar(new SnackBar(content: new Text(strings.Mobile.SaveFailed)));
            return false;
        }

        if (Mounted)
            cubit.Update(scenario, isSaved);
        return true;
    }

    // ---- Меню ----

    private enum MenuAction
    {
        ToggleBaseline,
        Save,
        Delete,
    }

    private async Task ShowMenuAsync(BuildContext context)
    {
        var strings = Translations<Strings>.ReadOf(context);
        var cubit = context.Read<BenchCubit>();
        var state = cubit.State;
        var name = state.IsSaved ? strings.DisplayNameOf(state.Scenario) : TargetUrl.ShortName(state.Scenario.Target);

        var actions = new List<SheetAction<MenuAction>>();
        // Остановленный или безответный прогон эталоном не бывает.
        if (state.Selected is { } report && (state.IsBaseline(report) || RunComparison.CanBeBaseline(report)))
        {
            actions.Add(new SheetAction<MenuAction>(
                state.IsBaseline(report) ? strings.Bench.RemoveBaseline : strings.Bench.MakeBaseline,
                Icons.FlagOutlined,
                MenuAction.ToggleBaseline));
        }

        if (!state.IsSaved)
            actions.Add(new SheetAction<MenuAction>(strings.Bench.SaveAsScenario, Icons.BookmarkAddOutlined, MenuAction.Save));
        actions.Add(new SheetAction<MenuAction>(
            strings.Mobile.Delete, Icons.DeleteOutlineRounded, MenuAction.Delete, IsDestructive: true));

        var choice = await BottomSheets.PickAsync(context, name, actions);
        if (choice is null || !Mounted)
            return;

        switch (choice.Value)
        {
            case MenuAction.ToggleBaseline:
                cubit.ToggleBaseline();
                break;
            case MenuAction.Save:
                await SaveAsync(context);
                break;
            case MenuAction.Delete:
                await DeleteAsync(context, state.Scenario.Id, name);
                break;
        }
    }

    private async Task DeleteAsync(BuildContext context, Guid id, string name)
    {
        var navigator = Navigator.Of(context);
        if (!await ScenarioDeletion.ConfirmAsync(context, name) || !Mounted)
            return;

        // Уходим сразу: экран удалённого сценария показывать незачем, а исход сообщит снекбар списка.
        var deletion = ScenarioDeletion.DeleteAsync(context, id, name);
        navigator.Pop();
        await deletion;
    }
}

/// <summary>Имя для теста, который решили сохранить; предлагаем адрес.</summary>
internal sealed class SaveScenarioDialog(string suggestion) : StatefulWidget
{
    public string Suggestion { get; } = suggestion;

    public static Task<string?> ShowAsync(BuildContext context, string suggestion) =>
        MaterialDialogs.ShowDialog<string>(context, _ => new SaveScenarioDialog(suggestion));

    public override State CreateState() => new SaveScenarioDialogState();
}

internal sealed class SaveScenarioDialogState : State<SaveScenarioDialog>, IDisposable
{
    private readonly TextEditingController _name = new();

    public override void InitState()
    {
        base.InitState();
        _name.Text = Widget.Suggestion;
        _name.AddListener(OnChanged);
    }

    public override void Dispose()
    {
        _name.RemoveListener(OnChanged);
        _name.Dispose();
        base.Dispose();
    }

    private void OnChanged() => SetState(static () => { });

    public override Widget Build(BuildContext context)
    {
        var strings = Translations<Strings>.Of(context);
        var name = _name.Text.Trim();

        void Save() => Navigator.Pop(context, name);

        return new AppDialog(
            strings.Bench.SaveAsScenario,
            text: null,
            [
                new AppButton(strings.Common.Save, name.Length == 0 ? null : Save),
                new AppButton(strings.Common.Cancel, () => Navigator.Pop(context), AppButtonKind.Plain),
            ],
            new LabeledField(
                strings.Scenarios.Editor.Name,
                AutomationIds.ScenarioName,
                _name,
                action: TextInputAction.Done));
    }
}
