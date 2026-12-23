using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace NetBench.Features.Bench.Presentation.Desktop;

public partial class BenchView : UserControl
{
    public BenchView()
    {
        InitializeComponent();
    }

    /// <summary>В пустом новом тесте сразу печатают адрес; Enter в адресе — запуск.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is BenchViewModel { Editor.IsUntouchedNewTest: true })
            Dispatcher.UIThread.Post(() => AddressBox.Focus(), DispatcherPriority.Loaded);
    }

    private void OnAddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is BenchViewModel bench && bench.RunCommand.CanExecute(null))
        {
            bench.RunCommand.Execute(null);
            e.Handled = true;
        }
    }
}
