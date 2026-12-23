using Avalonia.Controls;
using NetBench.Features.Shell.Presentation.Desktop;

namespace NetBench.Desktop.Views;

public partial class MainWindow : Window
{
    private bool _isPreparingToClose;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Крестик, ⌘W, «Завершить» и выключение компьютера приходят сюда. Ответа на вопрос здесь не
    /// дождаться, поэтому закрытие отменяем и, если пользователь согласился, закрываем окно сами.
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || DataContext is not ShellViewModel shell || shell.CanCloseNow)
            return;

        e.Cancel = true;
        if (!_isPreparingToClose)
            _ = PrepareAndCloseAsync(shell);
    }

    private async Task PrepareAndCloseAsync(ShellViewModel shell)
    {
        _isPreparingToClose = true;
        try
        {
            if (!await shell.PrepareToCloseAsync())
                return;
        }
        finally
        {
            _isPreparingToClose = false;
        }

        Close();
    }
}
