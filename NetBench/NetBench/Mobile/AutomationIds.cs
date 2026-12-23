namespace NetBench.Mobile;

/// <summary>
/// Стабильные идентификаторы узлов семантики (<c>Semantics(identifier:)</c>) для e2e-тестов в
/// <c>e2e/</c>: на Android они становятся resource-id, на iOS — accessibilityIdentifier.
/// Нужны там, где подписи не хватает: у текстового поля Android отдаёт наружу его значение, а не label.
/// Переименование ломает флоу Maestro — меняй вместе с ними.
/// </summary>
public static class AutomationIds
{
    public const string RequestUrl = "request_url";

    public const string ScenarioName = "scenario_name";

    public const string RequestBody = "request_body";

    public static string HeaderName(int index) => $"header_name_{index}";

    public static string HeaderValue(int index) => $"header_value_{index}";
}
