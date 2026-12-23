namespace NetBench.Desktop.Services;

/// <summary>Подписи сочетаний рядом с кнопками; сами сочетания задаёт <c>MainMenu</c>.</summary>
public static class Shortcuts
{
    public static string NewTest { get; } = Text("N");
    public static string Run { get; } = Text("R");
    public static string Stop { get; } = Text(".");

    private static string Text(string key) => OperatingSystem.IsMacOS() ? $"⌘{key}" : $"Ctrl+{key}";
}
