using NetBench.Features.Bench.Presentation.Mobile;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Settings.Presentation.Mobile;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using NetBench.Mobile.Controls;
using NetBench.Mobile.Theme;
using Plumix.Bloc;
using Plumix.Foundation;
using Plumix.Material;
using Plumix.Rendering;
using Plumix.Slang;
using Plumix.UI;
using Plumix.Widgets;
using DismissDirection = Plumix.Widgets.DismissDirection;

namespace NetBench.Features.Scenarios.Presentation.Mobile;

/// <summary>
/// Домашний экран: сценарии с итогом последнего прогона и несохранённые тесты. Строка открывает сценарий и никогда
/// не запускает нагрузку. Пока показывать нечего, вместо списка сразу форма нового теста.
/// </summary>
public sealed class ScenarioListScreen : StatelessWidget
{
    public override Widget Build(BuildContext context) =>
        new BlocBuilder<ScenarioListCubit, ScenarioListState>(builder: BuildState);

    private static Widget BuildState(BuildContext context, ScenarioListState state)
    {
        if (state.IsEmpty)
            return RequestFormScreen.Home();

        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        return new Scaffold(
            body: ScreenLayout.Body(
                ScreenLayout.RootHeader(palette, strings.Scenarios.MobileTitle, new SettingsButton()),
                new Expanded(BuildBody(context, state, palette, strings))),
            bottomNavigationBar: new BottomBar(new AppButton(
                strings.Bench.NewTest,
                () => _ = Navigator.Of(context).Push(new MaterialPageRoute(static _ => RequestFormScreen.New())))));
    }

    private static Widget BuildBody(BuildContext context, ScenarioListState state, NetBenchPalette palette, Strings strings)
    {
        if (state.Status == ScenarioListStatus.Loading)
            return new Center(child: new CircularProgressIndicator(color: palette.TextDim));

        var cubit = context.Read<ScenarioListCubit>();
        var children = new List<Widget>();

        if (state.Status == ScenarioListStatus.Failure)
        {
            children.Add(new Notice(
                strings.Scenarios.LoadFailed(state.Error ?? string.Empty),
                strings.Mobile.Retry,
                () => _ = cubit.LoadAsync(),
                isError: true));
        }

        children.AddRange(state.Ordered.Select(scenario => BuildRow(
            context,
            scenario,
            state.LastRunOf(scenario.Id),
            isSaved: true)));

        if (state.Unsaved.Count > 0)
        {
            children.Add(new Padding(
                EdgeInsets.FromLTRB(0, state.Scenarios.Count > 0 ? 22 : 6, 0, 4),
                new Semantics(
                    header: true,
                    headingLevel: 2,
                    child: new Text(
                        strings.Mobile.NotSaved,
                        style: NetBenchText.Ui(15, palette.TextMid, FontWeight.W600)))));
            children.AddRange(state.Unsaved.Select(report => BuildRow(context, report.Scenario, report, isSaved: false)));
        }

        // Bouncing-физика оставляет overscroll, даже когда список короче экрана, —
        // иначе RefreshIndicator не за что зацепиться.
        return new RefreshIndicator(
            onRefresh: () => cubit.RefreshAsync(),
            color: palette.Text,
            backgroundColor: palette.BgPanel,
            child: new ListView(
                padding: EdgeInsets.FromLTRB(ScreenLayout.Gutter, 0, ScreenLayout.Gutter, 24),
                physics: new BouncingScrollPhysics(),
                children: children));
    }

    /// <summary>
    /// Строка со свайпом влево — удалением. Key обязателен: Dismissible опознаёт по нему элемент при перестроении.
    /// </summary>
    private static Dismissible BuildRow(BuildContext context, LoadScenario scenario, TestRunReport? lastRun, bool isSaved)
    {
        var palette = NetBenchTheme.PaletteOf(context);
        var strings = Translations<Strings>.Of(context);

        // У несохранённых тестов имени нет — различает их адрес.
        var title = isSaved ? strings.DisplayNameOf(scenario) : TargetUrl.ShortName(scenario.Target);
        var (outcome, isError) = lastRun is null ? (Capitalized(strings.Bench.NeverRun), false) : strings.RunLine(lastRun);

        return new Dismissible(
            key: new ValueKey<Guid>(scenario.Id),
            direction: DismissDirection.EndToStart,
            background: new Container(
                padding: EdgeInsets.Symmetric(horizontal: 20, vertical: 0),
                alignment: Alignment.CenterRight,
                color: palette.Error,
                child: new Text(strings.Mobile.Delete, style: NetBenchText.Ui(16, palette.BgBase, FontWeight.W600))),
            confirmDismiss: async _ => await ScenarioDeletion.ConfirmAsync(context, title),
            onDismissed: direction => _ = ScenarioDeletion.DeleteAsync(context, scenario.Id, title),
            child: new Semantics(
                button: true,
                // Свайп недоступен с TalkBack/VoiceOver — удаление дублируется действием в меню скринридера
                customSemanticsActions: new Dictionary<CustomSemanticsAction, Action>
                {
                    [new CustomSemanticsAction(strings.Mobile.Delete)] = () =>
                        _ = ScenarioDeletion.ConfirmAndDeleteAsync(context, scenario.Id, title),
                },
                child: new InkWell(
                    onTap: () => _ = Navigator.Of(context).Push(
                        new MaterialPageRoute(_ => new BenchScreen(scenario, isSaved), new RouteSettings("scenario"))),
                    child: new Container(
                        padding: EdgeInsets.Symmetric(horizontal: 0, vertical: 11),
                        decoration: new BoxDecoration(Border: new Border(bottom: new BorderSide(palette.Border))),
                        child: new Column(
                            crossAxisAlignment: CrossAxisAlignment.Stretch,
                            spacing: 2,
                            children:
                            [
                                new Row(
                                    crossAxisAlignment: CrossAxisAlignment.Baseline,
                                    textBaseline: TextBaseline.Alphabetic,
                                    spacing: 10,
                                    children:
                                    [
                                        new Expanded(new Text(
                                            title,
                                            style: isSaved
                                                ? NetBenchText.Ui(17, palette.Text, FontWeight.W600)
                                                : NetBenchText.Address(15, palette.Text, FontWeight.W600),
                                            maxLines: 1,
                                            overflow: TextOverflow.Ellipsis)),
                                        .. lastRun is null
                                            ? Array.Empty<Widget>()
                                            : [new Text(strings.ShortWhen(lastRun), style: NetBenchText.Number(14, palette.TextDim))],
                                    ]),
                                new Text(outcome, style: NetBenchText.Ui(15, isError ? palette.Error : palette.TextMid)),
                                new Text(strings.RequestLabel(scenario), style: NetBenchText.Ui(14, palette.TextDim)),
                            ])))));
    }

    private static string Capitalized(string text) =>
        string.Concat(text[..1].ToUpper(DisplayCulture.Current), text[1..]);
}

/// <summary>Вход в настройки — в шапке обоих домашних экранов.</summary>
public sealed class SettingsButton : StatelessWidget
{
    public override Widget Build(BuildContext context) => new IconButton(
        icon: new Icon(Icons.TuneRounded, size: 24, color: NetBenchTheme.PaletteOf(context).Text),
        onPressed: () => _ = Navigator.Of(context).Push(
            new MaterialPageRoute(static _ => new SettingsScreen(), new RouteSettings("settings"))),
        tooltip: Translations<Strings>.Of(context).Settings.OpenSettings);
}

/// <summary>Удаление сценария с вопросом и сообщением об исходе — из списка и с экрана сценария.</summary>
public static class ScenarioDeletion
{
    public static Task<bool> ConfirmAsync(BuildContext context, string name)
    {
        var strings = Translations<Strings>.ReadOf(context);
        return AppDialog.ConfirmAsync(
            context,
            strings.Mobile.DeleteTitle(name),
            strings.Mobile.DeleteMessage,
            strings.Mobile.Delete,
            strings.Common.Cancel);
    }

    public static async Task ConfirmAndDeleteAsync(BuildContext context, Guid scenarioId, string name)
    {
        if (await ConfirmAsync(context, name))
            await DeleteAsync(context, scenarioId, name);
    }

    /// <summary>
    /// Кубит убирает строку синхронно, а снекбар ждёт записи на диск: «удалено» говорим, только если файл
    /// действительно удалён, иначе строка вернулась — сообщаем об ошибке.
    /// </summary>
    public static async Task DeleteAsync(BuildContext context, Guid scenarioId, string name)
    {
        // Всё из контекста берём до await — после него элемент списка уже размонтирован.
        var messenger = ScaffoldMessenger.Of(context);
        var strings = Translations<Strings>.ReadOf(context);
        var deleted = await context.Read<ScenarioListCubit>().DeleteAsync(scenarioId);

        messenger.ShowSnackBar(new SnackBar(content: new Text(deleted
            ? strings.Mobile.Deleted(name)
            : strings.Mobile.DeleteFailed(name))));
    }
}
