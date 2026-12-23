namespace NetBench.Features.Scenarios.Domain;

/// <summary>Имя HTTP-заголовка: латиница, цифры и знаки из RFC 9110 (token), без пробелов и двоеточий.</summary>
public static class HttpHeaderName
{
    public static bool IsValid(string? name) =>
        !string.IsNullOrEmpty(name) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c));
}
