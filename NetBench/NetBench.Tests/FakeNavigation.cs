using CommunityToolkit.Mvvm.ComponentModel;
using NetBench.Desktop.Services;

namespace NetBench.Tests;

/// <summary>Навигация без окна: помнит открытую страницу и сообщает о смене, как настоящая.</summary>
internal sealed class FakeNavigation : INavigationService
{
    public event Action<ObservableObject?>? PageChanged;

    public ObservableObject? Current { get; private set; }

    public void NavigateTo(ObservableObject? page)
    {
        Current = page;
        PageChanged?.Invoke(page);
    }
}
