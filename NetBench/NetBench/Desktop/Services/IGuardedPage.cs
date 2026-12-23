namespace NetBench.Desktop.Services;

/// <summary>Страница, уход с которой может что-то потерять: черновик, идущий прогон.</summary>
public interface IGuardedPage
{
    /// <summary>Есть что терять прямо сейчас.</summary>
    bool HasUnsavedWork { get; }

    /// <summary>
    /// Можно ли уйти; если есть что терять — спрашивает пользователя. После согласия терять
    /// больше нечего (или уход уже разрешён), поэтому повторный вызов не переспрашивает.
    /// </summary>
    Task<bool> CanLeaveAsync();
}
