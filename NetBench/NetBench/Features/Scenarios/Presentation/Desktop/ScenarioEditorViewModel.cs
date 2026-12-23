using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Desktop.Controls;
using NetBench.Desktop.Services;
using NetBench.Features.Scenarios.Domain;
using NetBench.Localization;

namespace NetBench.Features.Scenarios.Presentation.Desktop;

/// <summary>
/// Черновик сценария на экране «Стенд»: адрес, нагрузка и шаги с заголовками и телом. Модель меняется
/// только при сохранении или запуске.
/// </summary>
public partial class ScenarioEditorViewModel : ObservableObject, IGuardedPage
{
    public static IReadOnlyList<string> HttpMethods { get; } = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"];

    private readonly IScenarioRepository _repository;
    private readonly IConfirmationDialog _dialog;

    // Пока поля заполняются разом, промежуточные состояния никому не показываем.
    private bool _loading;

    public ScenarioViewModel Scenario { get; }

    /// <summary>Шаги; хотя бы один есть всегда — без своих шагов сценарий шлёт простой GET.</summary>
    public ObservableCollection<RequestStepViewModel> Requests { get; } = [];

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _target = string.Empty;
    [ObservableProperty] private int _concurrentUsers;
    [ObservableProperty] private int _durationSeconds;
    [ObservableProperty] private int _rampUpSeconds;
    [ObservableProperty] private int _thinkTimeMs;

    [ObservableProperty] private RequestStepViewModel? _selectedStep;

    /// <summary>Попытались запустить или сохранить с пустым адресом — теперь о нём пора сказать.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTargetError))]
    private bool _targetRequested;

    /// <summary>Как нагрузка нарастает — для графика рядом с шагами.</summary>
    [ObservableProperty] private ObservableCollection<ChartPoint> _loadPoints = [];

    public ScenarioEditorViewModel(ScenarioViewModel scenario, IScenarioRepository repository, IConfirmationDialog dialog)
    {
        Scenario = scenario;
        _repository = repository;
        _dialog = dialog;
        ResetFromModel();
    }

    /// <summary>Черновик изменился — в том числе внутри шага.</summary>
    public event Action? DraftChanged;

    // ---- Что набрано ----

    public string HeaderText => string.IsNullOrWhiteSpace(Name) ? NamePlaceholder : Name;

    public string NamePlaceholder => Scenario.IsSaved
        ? Strings.Instance.Root.Scenarios.Unnamed
        : Strings.Instance.Root.Bench.NewTest;

    /// <summary>Один запрос на сам адрес: метод показываем прямо у адреса, без списка шагов.</summary>
    public bool IsSingleRequest => Requests is [{ TargetsRoot: true }];

    public bool HasSeveralSteps => !IsSingleRequest;

    public RequestStepViewModel FirstStep => Requests[0];

    /// <summary>Подпись раскрывающейся панели запроса.</summary>
    public string RequestPanelLabel => IsSingleRequest
        ? Strings.Instance.Root.Bench.HeadersAndBody
        : Strings.Instance.Root.Bench.StepCount(Requests.Count);

    public string LoadText
    {
        get
        {
            var strings = Strings.Instance.Root.Bench;
            var ramp = RampUpSeconds == 0 || ConcurrentUsers == 1
                ? strings.LoadFlat(ConcurrentUsers.ToString("N0"))
                : RampUpSeconds <= DurationSeconds
                    ? strings.LoadRamp(ConcurrentUsers.ToString("N0"), RampUpSeconds.ToString("N0"))
                    : strings.LoadRampCut(DurationSeconds.ToString("N0"), UsersAtEnd.ToString("N0"), ConcurrentUsers.ToString("N0"));
            var pause = ThinkTimeMs > 0 ? strings.LoadPause(ThinkTimeMs.ToString("N0")) : strings.LoadNoPause;
            return $"{ramp} {pause}";
        }
    }

    private int UsersAtEnd => RampUpSeconds <= DurationSeconds
        ? ConcurrentUsers
        : (int)((long)ConcurrentUsers * DurationSeconds / RampUpSeconds);

    // ---- Ошибки ----

    /// <summary>
    /// Адрес можно запросить: схему разрешено не писать (подставим https://), но мусор
    /// вроде «google» или «ftp://…» не пропускаем — с ним прогон состоял бы из одних ошибок.
    /// </summary>
    public bool HasTargetError => !TargetUrl.TryNormalize(Target, out _);

    /// <summary>Пустое поле нового теста — ещё не ошибка.</summary>
    public bool ShowTargetError => HasTargetError && (TargetRequested || !string.IsNullOrWhiteSpace(Target));

    public string TargetError => string.IsNullOrWhiteSpace(Target)
        ? Strings.Instance.Root.Scenarios.Editor.TargetRequired
        : Strings.Instance.Root.Scenarios.Editor.TargetInvalid;

    public bool HasHeaderError => Requests.Any(step => step.HasHeaderError);

    private bool IsValid => !HasTargetError && !HasHeaderError;

    // ---- Сохранение ----

    /// <summary>
    /// Черновик отличается от сохранённого. Сравниваем значения, а не ведём флаг: правка,
    /// возвращённая назад, — уже не правка. Нетронутый новый тест терять не жалко.
    /// </summary>
    public bool HasUnsavedWork
    {
        get
        {
            var model = Scenario.Model;
            return Name != model.Name ||
                   Target != model.Target ||
                   ConcurrentUsers != model.Load.ConcurrentUsers ||
                   DurationSeconds != (int)model.Load.Duration.TotalSeconds ||
                   RampUpSeconds != (int)model.Load.RampUp.TotalSeconds ||
                   ThinkTimeMs != (int)model.Load.ThinkTime.TotalMilliseconds ||
                   HasHeaderError ||
                   !model.HasSameRequests(StepsToModel());
        }
    }

    public bool HasSavedEdits => Scenario.IsSaved && HasUnsavedWork;

    /// <summary>Сохранить черновик; <c>false</c> — в адресе или заголовках ошибка, ничего не записано.</summary>
    public async Task<bool> TrySaveAsync(CancellationToken ct = default)
    {
        if (!TryApply(requireName: true))
            return false;

        await _repository.SaveAsync(Scenario.Model, ct);
        Scenario.IsSaved = true;
        NotifyDraftChanged();
        return true;
    }

    /// <summary>
    /// Перед запуском: у сохранённого сценария черновик сохраняется, новый тест остаётся несохранённым —
    /// его настройки попадут в историю вместе с прогоном.
    /// </summary>
    public async Task<bool> TryPrepareRunAsync(CancellationToken ct = default)
    {
        if (!Scenario.IsSaved)
            return TryApply(requireName: false);

        // Сценарии, сохранённые до проверки адреса, могли остаться с «google.com» без схемы: допишем и сохраним.
        return (!HasUnsavedWork && TargetUrl.IsValid(Target)) || await TrySaveAsync(ct);
    }

    private bool TryApply(bool requireName)
    {
        TargetRequested = true;
        if (HasHeaderError || !TargetUrl.TryNormalize(Target, out var target))
            return false;

        _loading = true;
        try
        {
            Name = Name.Trim();
            if (requireName && Name.Length == 0)
                Name = SuggestName(target);
            Target = target;
        }
        finally
        {
            _loading = false;
        }

        Scenario.Name = Name;
        Scenario.Target = target;

        var model = Scenario.Model;
        model.Load.ConcurrentUsers = ConcurrentUsers;
        model.Load.Duration = TimeSpan.FromSeconds(DurationSeconds);
        model.Load.RampUp = TimeSpan.FromSeconds(RampUpSeconds);
        model.Load.ThinkTime = TimeSpan.FromMilliseconds(ThinkTimeMs);

        model.Requests.Clear();
        model.Requests.AddRange(StepsToModel());
        NotifyDraftChanged();
        return true;
    }

    /// <summary>Имя для теста, который не назвали: адрес без схемы и параметров.</summary>
    public static string SuggestName(string target) =>
        Uri.TryCreate(target, UriKind.Absolute, out var uri)
            ? uri.Authority + uri.AbsolutePath.TrimEnd('/')
            : Strings.Instance.Root.Scenarios.Unnamed;

    /// <summary>Настройки черновика — сравнить с прогоном или проверить шаги. Модель не меняется.</summary>
    public LoadScenario ToDraft()
    {
        var draft = new LoadScenario
        {
            Id = Scenario.Model.Id,
            Name = Name,
            Target = TargetUrl.TryNormalize(Target, out var target) ? target : Target,
            Load = new LoadConfig
            {
                ConcurrentUsers = ConcurrentUsers,
                Duration = TimeSpan.FromSeconds(DurationSeconds),
                RampUp = TimeSpan.FromSeconds(RampUpSeconds),
                ThinkTime = TimeSpan.FromMilliseconds(ThinkTimeMs),
            },
        };
        draft.Requests.AddRange(StepsToModel());
        return draft;
    }

    /// <summary>Взять в черновик адрес, запросы и нагрузку другого сценария или прошлого прогона.</summary>
    public void TakeSettings(LoadScenario source, string? name = null) => Fill(source, name ?? Name);

    public async Task<bool> CanLeaveAsync()
    {
        if (!HasUnsavedWork || IsUntouchedNewTest)
            return true;

        var strings = Strings.Instance.Root;
        var editor = strings.Scenarios.Editor;

        // С битым адресом или заголовком сохранить нельзя — и не предлагаем.
        if (!IsValid)
        {
            var leave = await _dialog.AskAsync(new DialogQuestion(
                editor.DiscardTitle,
                editor.DiscardMessage(HeaderText),
                editor.Discard,
                editor.KeepEditing,
                IsDestructive: true));
            if (leave != DialogChoice.Primary)
                return false;

            ResetFromModel();
            return true;
        }

        switch (await _dialog.AskAsync(new DialogQuestion(
                    editor.UnsavedTitle,
                    editor.UnsavedMessage(HeaderText),
                    strings.Common.Save,
                    strings.Common.Cancel,
                    Alternative: editor.Discard)))
        {
            case DialogChoice.Primary:
                return await TrySaveAsync();
            case DialogChoice.Alternative:
                ResetFromModel();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Новый тест, в котором ещё нет ни имени, ни адреса, ни запроса: подвинутое число — не работа.</summary>
    public bool IsUntouchedNewTest =>
        !Scenario.IsSaved &&
        string.IsNullOrWhiteSpace(Name) &&
        string.IsNullOrWhiteSpace(Target) &&
        !HasHeaderError &&
        RequestStep.IsPlainGet([.. Requests.Select(step => step.ToModel())]);

    [RelayCommand]
    private async Task SaveAsync(CancellationToken ct) => await TrySaveAsync(ct);

    /// <summary>Откат черновика к сохранённому состоянию сценария.</summary>
    [RelayCommand]
    private void Cancel() => ResetFromModel();

    [RelayCommand]
    private void AddRequest()
    {
        var step = Attach(new RequestStep { Path = "" });
        SelectedStep = step;
        OnStepsChanged();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveRequest))]
    private void RemoveRequest(RequestStepViewModel step)
    {
        var index = Requests.IndexOf(step);
        if (index < 0)
            return;

        step.ContentChanged -= OnStepsChanged;
        // Сначала выбираем соседа: список, потеряв выбранную строку, сбросил бы выбор в пустоту.
        if (SelectedStep == step)
            SelectedStep = Requests[index == 0 ? 1 : index - 1];
        Requests.RemoveAt(index);
        OnStepsChanged();
    }

    private bool CanRemoveRequest(RequestStepViewModel? step) => Requests.Count > 1;

    // ---- Заполнение ----

    private void ResetFromModel() => Fill(Scenario.Model, Scenario.Model.Name);

    private void Fill(LoadScenario source, string name)
    {
        _loading = true;
        try
        {
            Name = name;
            Target = source.Target;
            ConcurrentUsers = source.Load.ConcurrentUsers;
            DurationSeconds = (int)source.Load.Duration.TotalSeconds;
            RampUpSeconds = (int)source.Load.RampUp.TotalSeconds;
            ThinkTimeMs = (int)source.Load.ThinkTime.TotalMilliseconds;

            foreach (var old in Requests)
                old.ContentChanged -= OnStepsChanged;
            Requests.Clear();
            foreach (var step in source.Requests)
                Attach(step);
            if (Requests.Count == 0)
                Attach(new RequestStep { Path = "" });
            SelectedStep = Requests[0];
            TargetRequested = false;
        }
        finally
        {
            _loading = false;
        }

        OnStepsChanged();
    }

    private RequestStepViewModel Attach(RequestStep step)
    {
        var vm = new RequestStepViewModel(step);
        vm.ContentChanged += OnStepsChanged;
        Requests.Add(vm);
        return vm;
    }

    private List<RequestStep> StepsToModel()
    {
        List<RequestStep> steps = [.. Requests.Select(step => step.ToModel())];
        return RequestStep.IsPlainGet(steps) ? [] : steps;
    }

    // ---- Уведомления ----

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_loading)
            return;

        switch (e.PropertyName)
        {
            case nameof(Target):
                RefreshAddresses();
                NotifyDraftChanged();
                break;
            case nameof(Name) or nameof(ConcurrentUsers) or nameof(DurationSeconds) or nameof(RampUpSeconds) or nameof(ThinkTimeMs):
                NotifyDraftChanged();
                break;
        }
    }

    private void OnStepsChanged()
    {
        if (_loading)
            return;

        for (var i = 0; i < Requests.Count; i++)
            Requests[i].Number = i + 1;
        RefreshAddresses();
        OnPropertyChanged(nameof(IsSingleRequest));
        OnPropertyChanged(nameof(HasSeveralSteps));
        OnPropertyChanged(nameof(FirstStep));
        OnPropertyChanged(nameof(RequestPanelLabel));
        RemoveRequestCommand.NotifyCanExecuteChanged();
        NotifyDraftChanged();
    }

    private void RefreshAddresses()
    {
        var target = TargetUrl.TryNormalize(Target, out var url) ? url : Target.Trim();
        foreach (var step in Requests)
            step.FullAddress = TargetUrl.Combine(target, step.Path.Trim());
    }

    private void NotifyDraftChanged()
    {
        LoadPoints = RampUpSeconds == 0
            ? [new ChartPoint(0, ConcurrentUsers), new ChartPoint(DurationSeconds, ConcurrentUsers)]
            : RampUpSeconds < DurationSeconds
                ? [new ChartPoint(0, 0), new ChartPoint(RampUpSeconds, ConcurrentUsers), new ChartPoint(DurationSeconds, ConcurrentUsers)]
                : [new ChartPoint(0, 0), new ChartPoint(DurationSeconds, UsersAtEnd)];

        OnPropertyChanged(nameof(HeaderText));
        OnPropertyChanged(nameof(NamePlaceholder));
        OnPropertyChanged(nameof(HasTargetError));
        OnPropertyChanged(nameof(ShowTargetError));
        OnPropertyChanged(nameof(TargetError));
        OnPropertyChanged(nameof(HasHeaderError));
        OnPropertyChanged(nameof(LoadText));
        OnPropertyChanged(nameof(HasUnsavedWork));
        OnPropertyChanged(nameof(HasSavedEdits));
        DraftChanged?.Invoke();
    }
}
