using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Desktop.Services;
using NetBench.Features.Bench.Presentation.Desktop;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Presentation.Desktop;

namespace NetBench.Features.Shell.Presentation.Desktop;

/// <summary>Окно: сайдбар, открытая страница и команды меню, которые к ней относятся.</summary>
public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private BenchViewModel? _observedBench;

    public ScenarioListViewModel Sidebar { get; }

    [ObservableProperty]
    private ObservableObject? _currentPage;

    public ShellViewModel(INavigationService navigation, ScenarioListViewModel sidebar)
    {
        Sidebar = sidebar;
        _navigation = navigation;

        navigation.PageChanged += OnPageChanged;

        _ = sidebar.LoadCommand.ExecuteAsync(null);
    }

    /// <summary>Открытый «Стенд»; <c>null</c> — сценарий не выбран.</summary>
    public BenchViewModel? Bench => CurrentPage as BenchViewModel;

    public bool IsRunning => Bench is { IsRunning: true };

    private ReportViewModel? Report => Bench?.Report;

    // ---- Команды меню и сочетаний ----

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task RunAsync() => Bench?.RunCommand.ExecuteAsync(null) ?? Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop() => Bench?.StopCommand.Execute(null);

    /// <summary>Раскрыть или свернуть шаги, заголовки и тело.</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void ToggleRequest() => Bench?.ToggleRequestPanelCommand.Execute(null);

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task SaveAsync() => Bench?.Editor.SaveCommand.ExecuteAsync(null) ?? Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task DuplicateAsync() => Sidebar.DuplicateScenarioCommand.ExecuteAsync(null);

    private bool CanEdit() => Bench is { IsRunning: false };

    [RelayCommand(CanExecute = nameof(IsReportOpen))]
    private Task ExportJsonAsync() => Report?.ExportJsonCommand.ExecuteAsync(null) ?? Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(IsReportOpen))]
    private Task ExportHtmlAsync() => Report?.ExportHtmlCommand.ExecuteAsync(null) ?? Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(IsReportOpen))]
    private Task ExportCsvAsync() => Report?.ExportCsvCommand.ExecuteAsync(null) ?? Task.CompletedTask;

    public bool IsReportOpen => Report is not null;

    // ---- Закрытие окна ----

    /// <summary>Окно можно закрыть, ни о чём не спрашивая.</summary>
    public bool CanCloseNow => CurrentPage is not IGuardedPage { HasUnsavedWork: true };

    /// <summary>
    /// Перед закрытием окна: спросить о черновике или идущем прогоне и дождаться, пока отчёт
    /// остановленного прогона сохранится. <c>false</c> — пользователь передумал.
    /// </summary>
    public async Task<bool> PrepareToCloseAsync()
    {
        if (!await _navigation.CanLeaveAsync())
            return false;

        if (Bench is { } bench)
            await bench.StopAndSaveAsync();
        return true;
    }

    // ---- Подписки ----

    private void OnPageChanged(ObservableObject? page)
    {
        if (_observedBench is not null)
        {
            _observedBench.PropertyChanged -= OnBenchPropertyChanged;

            // Ушли со «Стенда» — нагрузка не должна идти дальше невидимой: останавливаем,
            // отчёт сохранится в историю.
            if (!ReferenceEquals(page, _observedBench))
                _observedBench.StopCommand.Execute(null);
        }

        CurrentPage = page;

        _observedBench = page as BenchViewModel;
        if (_observedBench is not null)
            _observedBench.PropertyChanged += OnBenchPropertyChanged;

        RefreshCommands();
    }

    private void OnBenchPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BenchViewModel.IsRunning) or nameof(BenchViewModel.Report))
            RefreshCommands();
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(Bench));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(IsReportOpen));
        RunCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
        ToggleRequestCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        DuplicateCommand.NotifyCanExecuteChanged();
        ExportJsonCommand.NotifyCanExecuteChanged();
        ExportHtmlCommand.NotifyCanExecuteChanged();
        ExportCsvCommand.NotifyCanExecuteChanged();
    }
}
