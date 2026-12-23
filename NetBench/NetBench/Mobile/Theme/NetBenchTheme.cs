using NetBench.Features.Settings.Domain;
using Plumix.Material;
using Plumix.UI;
using Plumix.Widgets;

namespace NetBench.Mobile.Theme;

/// <summary>
/// Дизайн-токены мобильной темы — те же, что в Desktop/Themes/Colors.axaml. Интерфейс нейтральный: цвет несут
/// только данные прогона (<see cref="Data"/>) и ошибки (<see cref="Error"/>).
/// </summary>
public sealed record NetBenchPalette
{
    public required bool IsDark { get; init; }

    // Поверхности
    public required Color BgBase { get; init; }
    public required Color BgPanel { get; init; }
    public required Color BgField { get; init; }
    public required Color BgSelected { get; init; }

    // Линии: разделители, сетка графика, рамки полей и кнопок
    public required Color Border { get; init; }
    public required Color GridLine { get; init; }
    public required Color BorderStrong { get; init; }

    // Текст: контраст не ниже 4,5:1 на BgBase и BgPanel
    public required Color Text { get; init; }
    public required Color TextMid { get; init; }
    public required Color TextDim { get; init; }

    /// <summary>Данные прогона: линия графика и ход прогона.</summary>
    public required Color Data { get; init; }

    /// <summary>Линия эталона под линией прогона.</summary>
    public required Color Reference { get; init; }

    public required Color Error { get; init; }

    // Основная кнопка
    public required Color Primary { get; init; }
    public required Color OnPrimary { get; init; }

    public static NetBenchPalette Dark { get; } = new()
    {
        IsDark = true,
        BgBase = new(0xFF1D1D1F),
        BgPanel = new(0xFF262628),
        BgField = new(0xFF29292B),
        BgSelected = new(0xFF3B3B3F),
        Border = new(0xFF3A3A3D),
        GridLine = new(0xFF303033),
        BorderStrong = new(0xFF4A4A4E),
        Text = new(0xFFF2F2F3),
        TextMid = new(0xFFBDBDC2),
        TextDim = new(0xFFA0A0A6),
        Data = new(0xFF9B7BF2),
        Reference = new(0xFFA0A0A6),
        Error = new(0xFFFF8370),
        Primary = new(0xFFF2F2F3),
        OnPrimary = new(0xFF1D1D1F),
    };

    public static NetBenchPalette Light { get; } = new()
    {
        IsDark = false,
        BgBase = new(0xFFFFFFFF),
        BgPanel = new(0xFFF3F3F4),
        BgField = new(0xFFFFFFFF),
        BgSelected = new(0xFFE1E1E4),
        Border = new(0xFFDDDDE0),
        GridLine = new(0xFFEBEBED),
        BorderStrong = new(0xFFC6C6CB),
        Text = new(0xFF18181A),
        TextMid = new(0xFF48484D),
        TextDim = new(0xFF66666C),
        Data = new(0xFF6337C8),
        Reference = new(0xFF8A8A90),
        Error = new(0xFFBF2F1C),
        Primary = new(0xFF18181A),
        OnPrimary = new(0xFFFFFFFF),
    };
}

/// <summary>Шрифты: Inter — интерфейс и числа, моноширинный — только адреса, заголовки и тело запроса.</summary>
public static class NetBenchFonts
{
    // Начертания Inter встроены ресурсами сборки (Mobile/Fonts) — не зависят от хоста; регистрируем их под
    // семейством "Inter" через FontLoader до первой отрисовки текста.
    static NetBenchFonts()
    {
        var loader = new FontLoader("Inter");
        foreach (var face in new[] { "Thin", "Light", "Regular", "Medium", "SemiBold", "Bold" })
            loader.AddFont(ReadFace(face));
        _ = loader.Load();
    }

    private static ReadOnlyMemory<byte> ReadFace(string face)
    {
        using var stream = typeof(NetBenchFonts).Assembly.GetManifestResourceStream($"NetBench.Fonts.Inter-{face}.ttf")
            ?? throw new InvalidOperationException($"Inter-{face}.ttf is not embedded");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    public static string Ui { get; } = "Inter";

    // JetBrains Mono не встроен — берём системный моноширинный шрифт платформы
    public static string Mono { get; } =
        OperatingSystem.IsAndroid() ? "monospace"
        : OperatingSystem.IsIOS() || OperatingSystem.IsMacOS() ? "Menlo"
        : OperatingSystem.IsWindows() ? "Consolas"
        : "monospace";
}

/// <summary>
/// Раздаёт палитру токенов и выбор оформления вниз по дереву —
/// мобильный аналог ThemeDictionaries из Desktop/Themes.
/// </summary>
public sealed class NetBenchTheme : InheritedWidget
{
    public NetBenchTheme(
        NetBenchPalette palette,
        ThemePreference preference,
        Action<ThemePreference> setPreference,
        Widget child,
        Plumix.Foundation.Key? key = null) : base(child, key)
    {
        Palette = palette;
        Preference = preference;
        SetPreference = setPreference;
    }

    public NetBenchPalette Palette { get; }

    /// <summary>Что выбрал пользователь; <see cref="Palette"/> — во что это разрешилось.</summary>
    public ThemePreference Preference { get; }

    public Action<ThemePreference> SetPreference { get; }

    public override bool UpdateShouldNotify(InheritedWidget oldWidget) =>
        oldWidget is not NetBenchTheme old || !Equals(old.Palette, Palette) || old.Preference != Preference;

    public static NetBenchPalette PaletteOf(BuildContext context) => Of(context).Palette;

    public static NetBenchTheme Of(BuildContext context) =>
        context.DependOnInheritedWidgetOfExactType<NetBenchTheme>()
        ?? throw new InvalidOperationException("NetBenchTheme не найдена в дереве виджетов.");

    /// <summary>Material-тема из палитры — для стандартных виджетов (SnackBar, поля ввода и т.п.).</summary>
    public static ThemeData CreateThemeData(NetBenchPalette palette)
    {
        // Базовая схема M3 под яркость, поверх — только роли, для которых есть токены дизайна.
        var colorScheme = (palette.IsDark ? ColorScheme.Dark() : ColorScheme.Light()) with
        {
            Primary = palette.Primary,
            OnPrimary = palette.OnPrimary,
            Surface = palette.BgBase,
            OnSurface = palette.Text,
            OnSurfaceVariant = palette.TextMid,
            SurfaceContainerLow = palette.BgBase,
            SurfaceContainer = palette.BgPanel,
            SurfaceContainerHigh = palette.BgBase,
            SurfaceContainerHighest = palette.BgSelected,
            Outline = palette.BorderStrong,
            OutlineVariant = palette.Border,
            Error = palette.Error,
            InverseSurface = palette.Primary,
            OnInverseSurface = palette.OnPrimary,
        };

        // Inter и для Material-текстов (снекбары, экран лицензий): вид не зависит от системного шрифта.
        return new ThemeData(
            fontFamily: NetBenchFonts.Ui,
            colorScheme: colorScheme,
            scaffoldBackgroundColor: palette.BgBase,
            canvasColor: palette.BgBase,
            dividerColor: palette.Border,
            cardColor: palette.BgBase,
            iconTheme: new IconThemeData(Color: palette.Text, Size: 24));
    }
}

/// <summary>Стили текста: размер и цвет задаёт место, шрифт и цифры — здесь.</summary>
public static class NetBenchText
{
    // Одинаковая ширина цифр: столбцы таблиц ровные, а живые числа не дёргаются.
    private static readonly FontFeature[] _tabular = [FontFeature.TabularFigures()];

    public static TextStyle Ui(double size, Color color, FontWeight? weight = null, double? height = null) => new(
        FontSize: size,
        FontWeight: weight ?? FontWeight.Normal,
        Color: color,
        Height: height,
        FontFamily: NetBenchFonts.Ui);

    public static TextStyle Number(double size, Color color, FontWeight? weight = null) => new(
        FontSize: size,
        FontWeight: weight ?? FontWeight.Normal,
        Color: color,
        FontFeatures: _tabular,
        FontFamily: NetBenchFonts.Ui);

    public static TextStyle Address(double size, Color color, FontWeight? weight = null) => new(
        FontSize: size,
        FontWeight: weight ?? FontWeight.Normal,
        Color: color,
        FontFamily: NetBenchFonts.Mono);
}
