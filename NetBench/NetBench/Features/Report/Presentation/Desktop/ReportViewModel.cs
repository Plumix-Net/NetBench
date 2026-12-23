using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Desktop.Controls;
using NetBench.Desktop.Services;
using NetBench.Features.Report.Data;
using NetBench.Features.Report.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;

namespace NetBench.Features.Report.Presentation.Desktop;

/// <summary>Вариант в списке «Сравнить с»; без отчёта — «не сравнивать».</summary>
public sealed record CompareOption(TestRunReport? Report, string Label, bool IsBaseline = false)
{
    // ComboBox озвучивает и ищет по первым буквам то, что вернёт ToString.
    public override string ToString() => Label;
}

/// <summary>Результат прогона внутри «Стенда» — сам по себе или рядом с другим прогоном.</summary>
public sealed partial class ReportViewModel : ObservableObject
{
    private readonly IFileSaveService _files;
    private readonly IReportStore _reports;
    private readonly IBaselineStore _baselines;

    public TestRunReport Report { get; }

    public string ScenarioName => Report.Scenario.Name;

    /// <summary>
    /// Чем настройки прогона отличаются от набранных сейчас; <c>null</c> — ничем. Заполняет «Стенд»:
    /// только он видит черновик.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDifference))]
    private string? _settingsDifference;

    public bool HasDifference => SettingsDifference is not null;

    /// <summary>Просят вернуть настройки этого прогона в черновик.</summary>
    public event Action? RestoreRequested;

    // ---- Сравнение ----

    [ObservableProperty] private IReadOnlyList<CompareOption> _compareOptions = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ComparedReport))]
    private CompareOption? _selectedCompare;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConditionsTitle))]
    private string _title = "";

    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private MetricsTable _metrics = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConditions))]
    [NotifyPropertyChangedFor(nameof(HasConditionsTitle))]
    private IReadOnlyList<ConditionRow> _conditions = [];

    /// <summary>Как назван второй прогон в таблицах и на графиках: «Эталон», время или имя сценария.</summary>
    [ObservableProperty] private string? _otherLabel;
    [ObservableProperty] private string? _otherLegend;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOtherTimeline))]
    private ObservableCollection<ChartPoint>? _otherRpsTimeline;

    [ObservableProperty] private ObservableCollection<ChartPoint>? _otherLatencyTimeline;

    /// <summary>Прогон, с которым сравниваем; <c>null</c> — ни с каким.</summary>
    public TestRunReport? ComparedReport => SelectedCompare?.Report;

    public bool HasConditions => Conditions.Count > 0;

    /// <summary>Заголовок занят исходом прогона («Остановлен») — о разных условиях говорит сама таблица.</summary>
    public bool HasConditionsTitle => HasConditions && Title != Strings.Instance.Root.Bench.ConditionsDiffer;
    public bool CanCompare => CompareOptions.Count > 1;

    /// <summary>Есть вторая линия — нужна и легенда.</summary>
    public bool HasOtherTimeline => HasTimeline && OtherRpsTimeline is { Count: > 0 };

    // ---- Сам прогон ----

    /// <summary>Сервер ответил хотя бы раз — иначе распределение задержек из одних нулей не показываем.</summary>
    public bool HasLatency { get; }

    /// <summary>Ни один запрос не получил ответа — баннер с причиной.</summary>
    public bool AllFailed { get; }
    public string AllFailedText { get; }

    public IReadOnlyList<ErrorRow> ErrorRows { get; }
    public bool HasErrorRows => ErrorRows.Count > 0;

    public IReadOnlyList<LatencyRow> LatencyRows { get; }
    public IReadOnlyList<StatusRow> StatusRows { get; }
    public ObservableCollection<ChartPoint> LatencyTimeline { get; }
    public ObservableCollection<ChartPoint> RpsTimeline { get; }
    public double DurationSeconds => Report.Scenario.Load.Duration.TotalSeconds;
    public bool HasTimeline => RpsTimeline.Count >= 2;

    /// <summary>Прогон из прошлых запусков приложения: хронику на диске хранит только эталон.</summary>
    public bool TimelineLost => Report.Timeline.Count == 0;

    public ReportViewModel(TestRunReport report, IFileSaveService files, IReportStore reports, IBaselineStore baselines)
    {
        Report = report;
        _files = files;
        _reports = reports;
        _baselines = baselines;

        var s = report.Summary;
        HasLatency = s.HasLatency;
        ErrorRows = ReportFormatting.ErrorRows(report);

        AllFailed = ReportFormatting.AllFailed(report);
        AllFailedText = report.Errors is [var top, ..]
            ? Strings.Instance.Root.TestRun.TopError(ErrorText.Label(top.Kind), ErrorText.Hint(top.Kind))
            : Strings.Instance.Root.Report.AllFailed;
        LatencyRows = ReportFormatting.LatencyRows(s);
        StatusRows = ReportFormatting.StatusRows(report.StatusCodes);
        LatencyTimeline = ReportFormatting.LatencyTimeline(report);
        RpsTimeline = ReportFormatting.RpsTimeline(report);

        ResetComparison();
    }

    /// <summary>
    /// Собрать список «Сравнить с» заново и вернуться к сравнению по умолчанию: полный прогон — с эталоном,
    /// если он есть. Остановленный или безответный сам с эталоном не сравнивается.
    /// </summary>
    public void ResetComparison()
    {
        CompareOptions = Options();
        OnPropertyChanged(nameof(CanCompare));
        SelectedCompare = CompareOptions.FirstOrDefault(o => o.IsBaseline && RunComparison.CanBeBaseline(Report)) ?? CompareOptions[0];
        ShowComparison();
    }

    private List<CompareOption> Options()
    {
        var strings = Strings.Instance.Root;
        var scenarioId = Report.Scenario.Id;
        var baseline = _baselines.Get(scenarioId);
        var now = DateTime.Now;

        // Свои прогоны, потом последние прогоны других сценариев.
        List<CompareOption> options = [new(null, strings.Bench.CompareNone)];
        foreach (var report in RunHistory.For(scenarioId, _reports, _baselines))
        {
            if (!report.IsSameRun(Report))
                options.Add(new CompareOption(report, Label(report, ReportFormatting.When(report.StartedAt, now)), report == baseline));
        }

        foreach (var report in _reports.GetAll())
        {
            if (report.Scenario.Id != scenarioId)
                options.Add(new CompareOption(report, Label(report, $"{report.Scenario.Name}, {ReportFormatting.When(report.StartedAt, now)}")));
        }

        return options;

        string Label(TestRunReport report, string label) =>
            report == baseline ? $"{label}, {strings.Bench.Baseline}"
            : report.StoppedEarly ? $"{label}, {strings.Report.StoppedEarly}"
            : label;
    }

    // null ComboBox присылает, пока меняется список: сразу после этого выбор поставит ResetComparison.
    partial void OnSelectedCompareChanged(CompareOption? value)
    {
        if (value is not null)
            ShowComparison();
    }

    private void ShowComparison()
    {
        var strings = Strings.Instance.Root.Bench;
        var outcome = ReportFormatting.Outcome(Report).Title;
        var run = MetricsRow.Of(strings.ThisRun, Report.Summary);
        SummaryText = ReportFormatting.Summary(Report);

        if (SelectedCompare is not { Report: { } other } option)
        {
            Title = outcome;
            if (Report.StoppedEarly && CompareOptions.Any(o => o.IsBaseline))
                SummaryText += " " + strings.StoppedNotCompared;
            Metrics = new MetricsTable(run);
            Conditions = [];
            OtherLabel = OtherLegend = null;
            OtherLatencyTimeline = OtherRpsTimeline = null;
            return;
        }

        var sameScenario = other.Scenario.Id == Report.Scenario.Id;
        OtherLabel = option.IsBaseline ? strings.BaselineRow
            : sameScenario ? ReportFormatting.When(other.StartedAt, DateTime.Now)
            : other.Scenario.Name;
        OtherLegend = option.IsBaseline ? strings.Baseline : OtherLabel;

        var comparison = new RunComparison(Report, other);
        // «Остановлен» и «сервер не отвечает» важнее вывода о разнице; что условия другие, скажет таблица.
        Title = RunComparison.CanBeBaseline(Report) && (comparison.IsRated || comparison.Conditions != ConditionDifference.None)
            ? ComparisonText.Verdict(comparison, option.IsBaseline)
            : outcome;
        Metrics = new MetricsTable(run, MetricsRow.Of(OtherLabel, other.Summary), MetricsRow.Difference(comparison));
        Conditions = ComparisonText.Conditions(comparison);
        OtherLatencyTimeline = ReportFormatting.LatencyTimeline(other);
        OtherRpsTimeline = ReportFormatting.RpsTimeline(other);
    }

    // ---- Команды ----

    [RelayCommand]
    private Task ExportJsonAsync(CancellationToken ct) =>
        _files.SaveTextAsync(FileName("json"), ReportExporter.ToJson(Report), ct);

    [RelayCommand]
    private Task ExportHtmlAsync(CancellationToken ct) =>
        _files.SaveTextAsync(FileName("html"), ReportExporter.ToHtml(Report), ct);

    [RelayCommand]
    private Task ExportCsvAsync(CancellationToken ct) =>
        _files.SaveTextAsync(FileName("csv"), ReportExporter.ToCsv(Report), ct);

    [RelayCommand]
    private void RestoreSettings() => RestoreRequested?.Invoke();

    private string FileName(string ext)
    {
        var name = string.Join("-", ScenarioName.Split(Path.GetInvalidFileNameChars(),
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return $"netbench-{name}-{Report.StartedAt.ToLocalTime():yyyyMMdd-HHmm}.{ext}";
    }
}
