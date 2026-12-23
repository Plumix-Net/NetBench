using CommunityToolkit.Mvvm.ComponentModel;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Scenarios.Presentation.Desktop;

/// <summary>Строка сайдбара: сценарий и чем кончился его последний прогон.</summary>
public sealed partial class ScenarioViewModel : ObservableObject
{
    private RunOutcome? _lastRun;

    public LoadScenario Model { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    private string _name;

    [ObservableProperty] private string _target;

    /// <summary>Есть в репозитории. Новый тест туда попадает, только когда его сохранят.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(IsStatusError))]
    private bool _isSaved = true;

    /// <summary>«идёт, 9 из 20 с» — пока идёт прогон.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(IsStatusError))]
    private string? _liveStatus;

    public ScenarioViewModel(LoadScenario model)
    {
        Model = model;
        _name = model.Name;
        _target = model.Target;
    }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Strings.Instance.Root.Bench.NewTest : Name;

    public string Status => LiveStatus
        ?? (!IsSaved ? Strings.Instance.Root.Bench.Unsaved : _lastRun?.Status ?? Strings.Instance.Root.Bench.NeverRun);

    public bool IsStatusError => LiveStatus is null && IsSaved && _lastRun is { IsError: true };

    public void ShowLastRun(TestRunReport? report)
    {
        _lastRun = report is null ? null : ReportFormatting.Outcome(report);
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(IsStatusError));
    }

    partial void OnNameChanged(string value) => Model.Name = value;
    partial void OnTargetChanged(string value) => Model.Target = value;
}
