using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Desktop.Services;
using NetBench.Features.Bench.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Scenarios.Presentation.Desktop;

/// <summary>Сайдбар: сценарии с итогом последнего прогона, поиск, новый тест.</summary>
public partial class ScenarioListViewModel : ObservableObject
{
    private readonly IScenarioRepository _repository;
    private readonly INavigationService _navigation;
    private readonly IReportStore _reports;
    private readonly IBaselineStore _baselines;
    private readonly IThemeService _theme;
    private readonly Func<ScenarioViewModel, BenchViewModel> _createBench;
    private readonly IConfirmationDialog _dialog;
    private bool _restoringSelection;

    [ObservableProperty]
    private ScenarioViewModel? _selectedScenario;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public ScenarioListViewModel(
        IScenarioRepository repository,
        INavigationService navigation,
        IReportStore reports,
        IBaselineStore baselines,
        IThemeService theme,
        Func<ScenarioViewModel, BenchViewModel> createBench,
        IConfirmationDialog dialog)
    {
        _repository = repository;
        _navigation = navigation;
        _reports = reports;
        _baselines = baselines;
        _theme = theme;
        _createBench = createBench;
        _dialog = dialog;
        _theme.Changed += () => OnPropertyChanged(nameof(IsDark));
        _reports.Changed += OnReportsChanged;
        Scenarios.CollectionChanged += OnScenariosChanged;
    }

    public ObservableCollection<ScenarioViewModel> Scenarios { get; } = [];

    /// <summary>
    /// Строки, подходящие под поиск. Выбранный сценарий остаётся в списке всегда: он открыт, и ListBox,
    /// потеряв выбранную строку, закрыл бы его.
    /// </summary>
    public ObservableCollection<ScenarioViewModel> VisibleScenarios { get; } = [];

    public bool IsDark => _theme.IsDark;

    private BenchViewModel? Bench => _navigation.Current as BenchViewModel;

    [RelayCommand]
    private void ToggleTheme() => _theme.Toggle();

    [RelayCommand]
    private async Task LoadAsync(CancellationToken ct)
    {
        foreach (var scenario in await _repository.LoadAllAsync(ct))
            Scenarios.Add(new ScenarioViewModel(scenario));

        SelectFirst();
    }

    /// <summary>Пустого экрана нет: без сценариев открыт новый тест.</summary>
    private void SelectFirst()
    {
        if (Scenarios.Count == 0)
            Scenarios.Add(CreateNewTest());
        Select(Scenarios[0]);
    }

    private static ScenarioViewModel CreateNewTest() => new(new LoadScenario()) { IsSaved = false };

    private void Select(ScenarioViewModel scenario)
    {
        if (!VisibleScenarios.Contains(scenario))
            SearchText = string.Empty;
        SelectedScenario = scenario;
    }

    /// <summary>Переход, начатый последним кликом: пока открыт вопрос или пишется черновик, он не закончен.</summary>
    public Task PendingSelection { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Клик по строке. Выделение список уже сменил — если пользователь решил остаться на открытой
    /// странице, возвращаем его назад. Когда спрашивать не о чем, страница открывается сразу.
    /// </summary>
    partial void OnSelectedScenarioChanged(ScenarioViewModel? oldValue, ScenarioViewModel? newValue)
    {
        if (!_restoringSelection)
            PendingSelection = LeaveAndOpenAsync(oldValue, newValue);
    }

    private async Task LeaveAndOpenAsync(ScenarioViewModel? previous, ScenarioViewModel? next)
    {
        var canLeave = false;
        try
        {
            canLeave = await _navigation.CanLeaveAsync();
        }
        finally
        {
            // Сюда же попадаем, если черновик не записался на диск: правки остаются на экране.
            if (!canLeave)
            {
                _restoringSelection = true;
                SelectedScenario = previous;
                _restoringSelection = false;
            }
        }

        if (!canLeave)
            return;

        Open(next);

        // Несохранённый тест живёт, пока открыт: о правках уже спросили, а его прогоны — в истории
        // и в «Недавних запросах» следующего нового теста.
        if (previous is not { IsSaved: false })
            return;

        // Строку убираем, когда клик уже обработан: внутри него ListBox ещё не закончил менять выбор,
        // и удаление прежней строки сбросило бы его в пустоту.
        await Task.Yield();
        if (SelectedScenario != previous)
            Forget(previous);
    }

    /// <summary>Сценария больше нет: прогоны остаются в истории, а сравнивать с эталоном уже нечего.</summary>
    private void Forget(ScenarioViewModel scenario)
    {
        Scenarios.Remove(scenario);
        _baselines.Clear(scenario.Model.Id);
    }

    private void Open(ScenarioViewModel? scenario) =>
        _navigation.NavigateTo(scenario is null ? null : _createBench(scenario));

    [RelayCommand]
    private async Task AddScenarioAsync() => await AddNewTestAsync();

    private async Task<BenchViewModel?> AddNewTestAsync()
    {
        // Пустой новый тест уже открыт — второй такой же ни к чему.
        if (Bench is { IsRunning: false, HasRuns: false, Editor.IsUntouchedNewTest: true } bench)
            return bench;

        if (!await _navigation.CanLeaveAsync())
            return null;

        var scenario = CreateNewTest();
        Scenarios.Insert(0, scenario);
        Select(scenario);
        return Bench;
    }

    /// <summary>Копия открытого сценария со всеми шагами; попадёт в список, когда её сохранят.</summary>
    [RelayCommand]
    private async Task DuplicateScenarioAsync()
    {
        if (Bench is not { IsRunning: false } source || source.Editor.HasTargetError || source.Editor.HasHeaderError)
            return;

        var draft = source.Editor.ToDraft();
        var name = Strings.Instance.Root.Bench.CopyName(source.Editor.HeaderText);
        if (await AddNewTestAsync() is { } copy)
            copy.Editor.TakeSettings(draft, name);
    }

    /// <summary>Единственный путь запуска: сюда приходят и строка списка, и кнопка «Стенда», и меню.</summary>
    [RelayCommand]
    private async Task RunScenarioAsync(ScenarioViewModel scenario)
    {
        // Открытый сценарий запускаем с тем, что набрано. С чужой страницы — сначала спрашиваем,
        // можно ли её закрыть.
        if (Bench?.Scenario != scenario)
        {
            if (!await _navigation.CanLeaveAsync())
                return;

            Select(scenario);
        }

        if (Bench is { } bench && bench.RunCommand.CanExecute(null))
            await bench.RunCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task DeleteScenarioAsync(ScenarioViewModel scenario, CancellationToken ct)
    {
        var strings = Strings.Instance.Root.Scenarios;
        var message = strings.DeleteMessage;
        if (_reports.GetLatest(scenario.Model.Id) is not null)
            message += " " + strings.DeleteKeepsReport;
        if (Bench is { IsRunning: true } bench && bench.Scenario == scenario)
            message += " " + strings.DeleteStopsRun;

        // Нетронутый новый тест закрывается без вопросов: удалять в нём нечего.
        if (scenario.IsSaved || _navigation.Current is IGuardedPage { HasUnsavedWork: true })
        {
            var choice = await _dialog.AskAsync(new DialogQuestion(
                strings.DeleteTitle(scenario.DisplayName),
                message,
                strings.Delete,
                Strings.Instance.Root.Common.Cancel,
                IsDestructive: true));
            if (choice != DialogChoice.Primary)
                return;
        }

        if (scenario.IsSaved)
            await _repository.DeleteAsync(scenario.Model.Id, ct);

        // Страницу удалённого сценария закрываем без её вопроса: удаление уже подтвердили.
        var wasSelected = SelectedScenario == scenario;
        if (wasSelected)
            _navigation.NavigateTo(null);
        Forget(scenario);

        if (wasSelected)
            SelectFirst();
    }

    // ---- Поиск и подписи строк ----

    partial void OnSearchTextChanged(string value) => RefreshVisible();

    private void OnScenariosChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var added in e.NewItems?.OfType<ScenarioViewModel>() ?? [])
            added.ShowLastRun(_reports.GetLatest(added.Model.Id));
        RefreshVisible();
    }

    private void RefreshVisible()
    {
        var query = SearchText.Trim();
        List<ScenarioViewModel> visible = [.. Scenarios.Where(s => s == SelectedScenario || Matches(s, query))];

        for (var i = VisibleScenarios.Count - 1; i >= 0; i--)
        {
            if (!visible.Contains(VisibleScenarios[i]))
                VisibleScenarios.RemoveAt(i);
        }

        for (var i = 0; i < visible.Count; i++)
        {
            if (i >= VisibleScenarios.Count || VisibleScenarios[i] != visible[i])
                VisibleScenarios.Insert(i, visible[i]);
        }
    }

    private static bool Matches(ScenarioViewModel scenario, string query) =>
        query.Length == 0 ||
        scenario.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
        scenario.Target.Contains(query, StringComparison.OrdinalIgnoreCase);

    private void OnReportsChanged()
    {
        foreach (var scenario in Scenarios)
            scenario.ShowLastRun(_reports.GetLatest(scenario.Model.Id));
        Bench?.RefreshRuns();
    }
}
