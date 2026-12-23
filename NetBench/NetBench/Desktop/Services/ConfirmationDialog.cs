using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using NetBench.Desktop.Views;

namespace NetBench.Desktop.Services;

internal sealed class ConfirmationDialog : IConfirmationDialog
{
    private bool _isOpen;

    private static Window? Owner =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public async Task<bool> ConfirmAsync(string title, string message, string confirm, string cancel) =>
        Owner is { } owner &&
        await ShowAsync(owner, new DialogQuestion(title, message, confirm, cancel)) == DialogChoice.Primary;

    public async Task<DialogChoice> AskAsync(DialogQuestion question) =>
        Owner is { } owner ? await ShowAsync(owner, question) : DialogChoice.Primary;

    private async Task<DialogChoice> ShowAsync(Window owner, DialogQuestion question)
    {
        // Меню macOS работает и поверх модального окна: пока на первый вопрос не ответили, второй не задаём.
        if (_isOpen)
            return DialogChoice.Cancel;

        _isOpen = true;
        try
        {
            return await new ConfirmDialog(question).ShowDialog<DialogChoice>(owner);
        }
        finally
        {
            _isOpen = false;
        }
    }
}
