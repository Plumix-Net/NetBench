using NetBench.Mobile.Platform;
using Plumix.Bloc;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Features.Bench.Presentation.Mobile;

/// <summary>
/// Есть в дереве, только пока идёт прогон: экран не гаснет, а уход приложения в фон останавливает прогон
/// (<see cref="BenchCubit.StopInBackground"/>). Inactive (шторка, входящий звонок поверх) прогон не трогает —
/// приложение ещё видно и работает.
/// </summary>
internal sealed class RunSessionGuard(Widget child) : StatefulWidget
{
    public Widget Child { get; } = child;

    public override State CreateState() => new RunSessionGuardState();
}

internal sealed class RunSessionGuardState : State<RunSessionGuard>, IDisposable
{
    private AppLifecycleListener? _lifecycle;
    private IPlatformServices? _platform;

    public override void InitState()
    {
        base.InitState();

        _platform = RepositoryProvider<IPlatformServices>.ReadOf(Context);
        _platform.SetKeepScreenOn(true);

        var cubit = Context.Read<BenchCubit>();
        _lifecycle = new AppLifecycleListener(onStateChange: state =>
        {
            if (state is AppLifecycleState.Hidden or AppLifecycleState.Paused or AppLifecycleState.Detached)
                cubit.StopInBackground();
        });
    }

    public override void Dispose()
    {
        _lifecycle?.Dispose();
        _platform?.SetKeepScreenOn(false);
        base.Dispose();
    }

    public override Widget Build(BuildContext context) => Widget.Child;
}
