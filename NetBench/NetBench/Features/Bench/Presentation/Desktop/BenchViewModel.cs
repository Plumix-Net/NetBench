using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Desktop.Services;
using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.Scenarios.Presentation.Desktop;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Features.TestRun.Presentation.Desktop;
using NetBench.Localization;

namespace NetBench.Features.Bench.Presentation.Desktop;

/// <summary>
/// «Стенд» — единственный экран сценария: сверху адрес, нагрузка и запрос (<see cref="Editor"/>), под ними
/// результат выбранного прогона, справа все прогоны. Идущий прогон — такая же строка, только живая.
/// </summary>
public sealed partial class BenchViewModel : ObservableObject, IGuardedPage
{
    private readonly IReportStore _reports;
    private readonly IBaselineStore _baselines;
    private readonly RunConsent _consent;
    private readonly Func<LoadScenario, TestRunViewModel> _createTestRun;
    private readonly Func<TestRunReport, ReportViewModel> _createReport;
    private RunRow? _liveRow;

    public ScenarioViewModel Scenario { get; }
    public ScenarioEditorViewModel Editor { get; }

    /// <summary>Прогоны сценария, новые первыми; пока идёт прогон — он первый.</summary>
    public ObservableCollection<RunRow> Runs { get; } = [];

    public IReadOnlyList<RecentRequest> RecentRequests { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRuns))]
    [NotifyPropertyChangedFor(nameof(BaselineAction))]
    [NotifyPropertyChangedFor(nameof(CanToggleBaseline))]
    [NotifyCanExecuteChangedFor(nameof(ToggleBaselineCommand))]
    private RunRow? _selectedRun;

    /// <summary>Что показано под настройками: <see cref="TestRunViewModel"/> или <see cref="ReportViewModel"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Report))]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    private ObservableObject? _result;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning))]
    [NotifyPropertyChangedFor(nameof(IsRequestPanelVisible))]
    [NotifyPropertyChangedFor(nameof(IsResultVisible))]
    [NotifyPropertyChangedFor(nameof(IsEmptyVisible))]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private TestRunViewModel? _run;

    /// <summary>Раскрыты шаги, заголовки и тело.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRequestPanelVisible))]
    [NotifyPropertyChangedFor(nameof(IsResultVisible))]
    [NotifyPropertyChangedFor(nameof(IsEmptyVisible))]
    private bool _isRequestPanelOpen;

    [ObservableProperty] private string? _checkText;
    [ObservableProperty] private bool _isCheckError;

    public BenchViewModel(
        ScenarioViewModel scenario,
        IReportStore reports,
        IBaselineStore baselines,
        RunConsent consent,
        Func<ScenarioViewModel, ScenarioEditorViewModel> createEditor,
        Func<LoadScenario, TestRunViewModel> createTestRun,
        Func<TestRunReport, ReportViewModel> createReport)
    {
        Scenario = scenario;
        _reports = reports;
        _baselines = baselines;
        _consent = consent;
        _createTestRun = createTestRun;
        _createReport = createReport;
        Editor = createEditor(scenario);
        Editor.DraftChanged += OnDraftChanged;
        RecentRequests = scenario.IsSaved ? [] : RecentRequest.From(reports.GetHistory(), DateTime.Now);

        RefreshRuns();
        SelectedRun = Runs.FirstOrDefault();
    }

    public bool IsRunning => Run is not null;
    public ReportViewModel? Report => Result as ReportViewModel;
    public bool HasReport => Report is not null;
    public bool HasRuns => Runs.Count > 0;

    // Под шапкой всегда одно из трёх: запрос, результат или подсказка с недавними запросами.
    public bool IsRequestPanelVisible => IsRequestPanelOpen && !IsRunning;
    public bool IsResultVisible => HasRuns && !IsRequestPanelVisible;
    public bool IsEmptyVisible => !HasRuns && !IsRequestPanelVisible;

    public bool HasRecentRequests => RecentRequests.Count > 0;

    public string EmptyTitle => Scenario.IsSaved
        ? Strings.Instance.Root.Bench.NeverRunTitle
        : HasRecentRequests ? Strings.Instance.Root.Bench.Recent : Strings.Instance.Root.Bench.FirstTitle;

    public string EmptyHint => Scenario.IsSaved
        ? Strings.Instance.Root.Bench.NeverRunHint
        : HasRecentRequests ? Strings.Instance.Root.Bench.RecentHint : Strings.Instance.Root.Bench.FirstHint;

    /// <summary>Шапка на время прогона: что и какой нагрузкой проверяем. Менять настройки уже поздно.</summary>
    public string RunningAddress => RecentRequest.Address(Editor.ToDraft());

    public string RunningLoad => Strings.Instance.Root.Bench.LoadShort(
        Editor.ConcurrentUsers.ToString("N0"), Editor.DurationSeconds.ToString("N0"));

    /// <summary>Итог выбранного прогона одной строкой — под раскрытым запросом.</summary>
    public string? LastRunText => Runs.FirstOrDefault(r => !r.IsLive)?.Report is { } report
        ? Strings.Instance.Root.Bench.LastRun(ReportFormatting.Outcome(report).Status)
        : null;

    // ---- Запуск ----

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        if (!await Editor.TryPrepareRunAsync())
        {
            // Ошибку в адресе видно всегда, а в заголовках — только в раскрытом запросе.
            if (Editor.HasHeaderError)
            {
                Editor.SelectedStep = Editor.Requests.First(step => step.HasHeaderError);
                IsRequestPanelOpen = true;
            }

            return;
        }

        // Первый прогон — только после «тестирую свои серверы».
        if (!await _consent.EnsureAsync() || IsRunning)
            return;

        var run = _createTestRun(RunScenario());
        run.Completed += report => OnRunCompleted(run, report);
        run.PropertyChanged += OnRunPropertyChanged;

        _liveRow = new RunRow(run.Scenario.Load);
        Runs.Insert(0, _liveRow);
        Run = run;
        OnPropertyChanged(nameof(RunningAddress));
        OnPropertyChanged(nameof(RunningLoad));
        UpdateLiveStatus(TimeSpan.Zero);
        SelectedRun = _liveRow;
    }

    private bool CanRun() => !IsRunning;

    /// <summary>Новому тесту без имени в отчёте нужно хоть какое-то: берём из адреса, в черновик не пишем.</summary>
    private LoadScenario RunScenario()
    {
        var model = Scenario.Model;
        if (!string.IsNullOrWhiteSpace(model.Name))
            return model;

        var named = model.Snapshot();
        named.Name = ScenarioEditorViewModel.SuggestName(model.Target);
        return named;
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop() => Run?.StopCommand.Execute(null);

    public Task StopAndSaveAsync() => Run?.StopAndSaveAsync() ?? Task.CompletedTask;

    private void OnRunPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TestRunViewModel.CurrentStats) || Run?.CurrentStats is not { } stats)
            return;

        _liveRow?.Update(stats, Run.Scenario.Load);
        UpdateLiveStatus(stats.Elapsed);
    }

    private void OnRunCompleted(TestRunViewModel run, TestRunReport? report)
    {
        run.PropertyChanged -= OnRunPropertyChanged;
        if (run != Run || _liveRow is not { } row)
            return;

        // Отчёт встаёт под живой строкой, выбор переходит на него и только потом она исчезает.
        RefreshRuns();
        if (SelectedRun == row)
            SelectedRun = Runs.FirstOrDefault(r => report is null ? r != row : r.Report == report);
        _liveRow = null;
        Runs.Remove(row);

        Scenario.LiveStatus = null;
        Run = null;
        NotifyRunsChanged();
    }

    private void UpdateLiveStatus(TimeSpan elapsed)
    {
        var (passed, duration) = ReportFormatting.Progress(elapsed, Run!.Scenario.Load.Duration);
        Scenario.LiveStatus = Strings.Instance.Root.Bench.LiveStatus(passed, duration);
    }

    // ---- Прогоны ----

    /// <summary>Подтянуть таблицу к истории. Строки не пересоздаём: выбор в списке должен устоять.</summary>
    public void RefreshRuns()
    {
        var history = RunHistory.For(Scenario.Model.Id, _reports, _baselines);
        for (var i = Runs.Count - 1; i >= 0; i--)
        {
            if (Runs[i].Report is { } report && !history.Contains(report))
                Runs.RemoveAt(i);
        }

        var first = _liveRow is null ? 0 : 1;
        for (var i = 0; i < history.Count; i++)
        {
            if (first + i >= Runs.Count || Runs[first + i].Report != history[i])
                Runs.Insert(first + i, new RunRow(history[i], DateTime.Now));
        }

        MarkRuns();
        NotifyRunsChanged();
    }

    /// <summary>Отметить в таблице эталон и прогоны, чьи линии сейчас на графиках.</summary>
    private void MarkRuns()
    {
        var baseline = _baselines.Get(Scenario.Model.Id);
        var other = Report is { } shown ? shown.ComparedReport : (Result as TestRunViewModel)?.Baseline;
        foreach (var row in Runs)
        {
            row.IsBaseline = row.Report is not null && row.Report == baseline;
            row.IsOther = row.Report is not null && row.Report == other;
            row.IsCompared = row == SelectedRun && other is not null;
        }

        OnPropertyChanged(nameof(BaselineAction));
    }

    // ---- Эталон ----

    public string BaselineAction => SelectedRun is { IsBaseline: true }
        ? Strings.Instance.Root.Bench.RemoveBaseline
        : Strings.Instance.Root.Bench.MakeBaseline;

    /// <summary>Сделать выбранный прогон эталоном сценария; если он уже эталон — снять.</summary>
    [RelayCommand(CanExecute = nameof(CanToggleBaseline))]
    private void ToggleBaseline()
    {
        if (SelectedRun is not { Report: { } report } row)
            return;

        if (row.IsBaseline)
            _baselines.Clear(report.Scenario.Id);
        else
            _baselines.Set(report);

        // Снятый эталон старше истории исчезает из таблицы вместе с выбором.
        RefreshRuns();
        if (SelectedRun is null || !Runs.Contains(SelectedRun))
            SelectedRun = Runs.FirstOrDefault();
        else
            Report?.ResetComparison();
        MarkRuns();
    }

    /// <summary>Остановленный или безответный прогон эталоном не бывает — кнопки у него нет.</summary>
    public bool CanToggleBaseline =>
        SelectedRun is { Report: { } report } && RunComparison.CanBeBaseline(report);

    private void NotifyRunsChanged()
    {
        OnPropertyChanged(nameof(HasRuns));
        OnPropertyChanged(nameof(IsResultVisible));
        OnPropertyChanged(nameof(IsEmptyVisible));
        OnPropertyChanged(nameof(LastRunText));
    }

    partial void OnSelectedRunChanged(RunRow? value)
    {
        ShowResult(value);
        MarkRuns();
    }

    private void ShowResult(RunRow? value)
    {
        if (value is null)
        {
            Result = null;
            return;
        }

        if (value.Report is not { } report)
        {
            Result = Run;
            return;
        }

        var vm = _createReport(report);
        vm.RestoreRequested += () => Editor.TakeSettings(report.Scenario);
        vm.SettingsDifference = Difference(report.Scenario);
        vm.PropertyChanged += OnReportPropertyChanged;
        Result = vm;
    }

    private void OnReportPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReportViewModel.ComparedReport) && sender == Report)
            MarkRuns();
    }

    // ---- Настройки прогона и черновика ----

    private void OnDraftChanged()
    {
        if (Report is { } report)
            report.SettingsDifference = Difference(report.Report.Scenario);

        // Результат проверки относится к запросам, которые проверяли.
        CheckText = null;
        IsCheckError = false;
    }

    /// <summary>С какими настройками шёл прогон — только те, что отличаются от набранных сейчас.</summary>
    private string? Difference(LoadScenario then)
    {
        var now = Editor.ToDraft();
        if (then.HasSameSettings(now))
            return null;

        var strings = Strings.Instance.Root.Bench;
        var parts = new List<string>();
        if (then.Target != now.Target)
            parts.Add(then.Target);
        if (!then.HasSameRequests(now.Requests))
            parts.Add(strings.DiffRequest);
        if (then.Load.ConcurrentUsers != now.Load.ConcurrentUsers)
            parts.Add(strings.DiffUsers(then.Load.ConcurrentUsers.ToString("N0")));
        if (then.Load.Duration != now.Load.Duration)
            parts.Add(strings.DiffDuration(then.Load.Duration.TotalSeconds.ToString("0.#")));
        if (then.Load.RampUp != now.Load.RampUp)
            parts.Add(strings.DiffRampUp(then.Load.RampUp.TotalSeconds.ToString("0.#")));
        if (then.Load.ThinkTime != now.Load.ThinkTime)
            parts.Add(strings.DiffPause(then.Load.ThinkTime.TotalMilliseconds.ToString("0.#")));
        return string.Join(", ", parts);
    }

    [RelayCommand]
    private void UseRecent(RecentRequest request) => Editor.TakeSettings(request.Scenario);

    [RelayCommand]
    private void ToggleRequestPanel() => IsRequestPanelOpen = !IsRequestPanelOpen;

    // ---- Проверка шагов ----

    /// <summary>Отправить каждый шаг один раз: видно коды и опечатки до того, как пойдёт нагрузка.</summary>
    [RelayCommand]
    private async Task CheckStepsAsync(CancellationToken ct)
    {
        var strings = Strings.Instance.Root.Bench;
        if (Editor.HasTargetError || Editor.HasHeaderError)
        {
            Editor.TargetRequested = true;
            return;
        }

        CheckText = strings.CheckRunning;
        IsCheckError = false;

        var draft = Editor.ToDraft();
        IReadOnlyList<RequestResult> results;
        await using (var engine = new LoadEngine())
            results = await engine.CheckStepsAsync(draft, ct);

        // Пока ждали ответа, запрос поправили — старый ответ уже ни о чём.
        if (!draft.HasSameSettings(Editor.ToDraft()))
            return;

        IsCheckError = results.Any(r => r.IsError);
        for (var i = 0; i < results.Count; i++)
        {
            if (results[i].HasResponse)
                continue;

            CheckText = strings.CheckFailed(
                (i + 1).ToString(), ErrorText.Label(results[i].ErrorKind), ErrorText.Hint(results[i].ErrorKind));
            return;
        }

        CheckText = strings.CheckAnswered(
            string.Join(", ", results.Select(r => r.StatusCode)),
            ReportFormatting.Ms(results[^1].LatencyMs));
    }

    // ---- Уход со страницы ----

    public bool HasUnsavedWork => IsRunning || (Editor.HasUnsavedWork && !Editor.IsUntouchedNewTest);

    public Task<bool> CanLeaveAsync() => Run is { } run ? run.CanLeaveAsync() : Editor.CanLeaveAsync();
}
