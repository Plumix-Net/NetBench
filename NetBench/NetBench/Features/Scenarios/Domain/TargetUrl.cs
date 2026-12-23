using System.Diagnostics.CodeAnalysis;

namespace NetBench.Features.Scenarios.Domain;

/// <summary>Что не так с введённым адресом — чтобы подсказать, как его исправить.</summary>
public enum TargetProblem
{
    None,
    Empty,

    /// <summary>Есть схема, но нет хоста: «http://».</summary>
    NoHost,

    /// <summary>Схема не http и не https.</summary>
    UnsupportedScheme,

    Invalid,
}

/// <summary>
/// Проверка Target URL перед запуском: движок бьёт в него как есть, и с битым адресом
/// прогон честно отработает всю длительность одними ошибками — лучше не пускать.
/// </summary>
public static class TargetUrl
{
    /// <summary>Абсолютный http(s)-адрес с хостом — то, что движок сможет запросить.</summary>
    public static bool IsValid([NotNullWhen(true)] string? target) =>
        Uri.TryCreate(target?.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        uri.Host.Length > 0;

    /// <summary>
    /// Ввод пользователя → валидный URL: схему можно не писать, по умолчанию https.
    /// Явная чужая схема (ftp:// и т.п.) не переписывается, а отклоняется.
    /// </summary>
    public static bool TryNormalize(string? input, [NotNullWhen(true)] out string? url)
    {
        var trimmed = input?.Trim() ?? string.Empty;
        if (trimmed.Length > 0 && !trimmed.Contains("://", StringComparison.Ordinal))
            trimmed = "https://" + trimmed;

        url = IsValid(trimmed) ? trimmed : null;
        return url is not null;
    }

    /// <summary>Почему <see cref="TryNormalize"/> не принял ввод; <see cref="TargetProblem.None"/> — принял.</summary>
    public static TargetProblem FindProblem(string? input)
    {
        var trimmed = input?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            return TargetProblem.Empty;
        if (TryNormalize(trimmed, out _))
            return TargetProblem.None;

        var end = trimmed.IndexOf("://", StringComparison.Ordinal);
        if (end < 0)
            return TargetProblem.Invalid;

        var scheme = trimmed[..end];
        if (!scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return TargetProblem.UnsupportedScheme;

        return trimmed[(end + 3)..].Trim('/').Length == 0 ? TargetProblem.NoHost : TargetProblem.Invalid;
    }

    /// <summary>Адрес без схемы и хвостового слеша — имя теста, которому его ещё не дали.</summary>
    public static string ShortName(string target) =>
        Uri.TryCreate(target, UriKind.Absolute, out var uri)
            ? uri.Authority + uri.AbsolutePath.TrimEnd('/')
            : target;

    /// <summary>
    /// Адрес запроса шага. Пустой путь или «/» — бить в Target как есть (в нём может быть полный
    /// URL с путём). Слеш перед путём можно не писать: без него «orders» приклеился бы к имени
    /// хоста и нагрузка ушла бы на чужой сервер.
    /// </summary>
    public static string Combine(string target, string? path) => path switch
    {
        null or "" or "/" => target,
        ['/', ..] => target.TrimEnd('/') + path,
        ['?', ..] => target + path,
        _ => $"{target.TrimEnd('/')}/{path}",
    };
}
