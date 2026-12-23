using Avalonia.Controls;
using NetBench.Desktop.Services;

namespace NetBench.Desktop.Views;

public partial class ConfirmDialog : Window
{
    // Для XAML-загрузчика и дизайнера
    public ConfirmDialog() => InitializeComponent();

    public ConfirmDialog(DialogQuestion question) : this()
    {
        Title = question.Title;
        TitleText.Text = question.Title;
        MessageText.Text = question.Message;

        PrimaryButton.Content = question.Primary;
        CancelButton.Content = question.Cancel;
        AlternativeButton.Content = question.Alternative;
        AlternativeButton.IsVisible = question.Alternative is not null;

        PrimaryButton.Classes.AddRange(question.IsDestructive ? ["ghost", "destructive"] : ["run"]);
        (question.IsDestructive ? CancelButton : PrimaryButton).IsDefault = true;

        PrimaryButton.Click += (_, _) => Close(DialogChoice.Primary);
        AlternativeButton.Click += (_, _) => Close(DialogChoice.Alternative);
        CancelButton.Click += (_, _) => Close(DialogChoice.Cancel);
    }
}
