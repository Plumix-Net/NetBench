using NetBench.Features.Scenarios.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using Plumix.Rendering;

namespace NetBench.Mobile.Tests.Infrastructure;

/// <summary>Шаги, общие для нескольких сценариев: заполнить новый тест, запустить и остановить прогон.</summary>
public static class MobileFlows
{
    private static Strings En => Strings.Instance.Root;

    /// <summary>Форма нового теста с адресом: из списка или сразу, если показывать в списке нечего.</summary>
    public static void OpenNewTest(this MobileHarness app, string url)
    {
        if (app.HasLabel(En.Scenarios.MobileTitle))
            app.Tap(En.Bench.NewTest);
        app.Tap(En.Mobile.TestAddress);
        app.Type(url);
    }

    /// <summary>Узлы ряда пресетов в порядке слева направо.</summary>
    public static IReadOnlyList<SemanticsNode> Presets(this MobileHarness app, IEnumerable<string> labels) =>
        [.. labels.Select(app.GetByLabel)];

    public static bool IsSelected(this SemanticsNode node) => node.Flags.HasFlag(SemanticsFlags.IsSelected);

    public static async Task WaitForRunAsync(this MobileHarness app) =>
        await app.PumpUntilAsync(() => app.HasLabel(En.Mobile.StopRun), "the run is live");

    /// <summary>«Остановить» и ожидание результата на том же экране (отчёт к этому моменту сохранён).</summary>
    public static async Task StopRunAsync(this MobileHarness app)
    {
        app.Tap(En.Mobile.StopRun);
        await app.WaitForResultAsync();
    }

    public static async Task WaitForResultAsync(this MobileHarness app) =>
        await app.PumpUntilAsync(
            () => app.HasLabel(En.Mobile.ShareReport) && !app.HasLabel(En.Mobile.StopRun), "the result is shown");

    /// <summary>Есть ли на экране текст — целиком или внутри чужой подписи.</summary>
    public static bool Shows(this MobileHarness app, string text) => app.Nodes().Any(node =>
        node.Label.Contains(text, StringComparison.Ordinal) || node.Hint.Contains(text, StringComparison.Ordinal));

    public static IReadOnlyList<TestRunReport> ReadHistory(this MobileHarness app) =>
        new JsonReportStore(Path.Combine(app.DataDirectory, "history.json")).GetHistory();

    public static TestRunReport? ReadBaseline(this MobileHarness app, Guid scenarioId) =>
        new JsonBaselineStore(Path.Combine(app.DataDirectory, "baselines.json")).Get(scenarioId);

    public static Task<List<LoadScenario>> ReadScenariosAsync(this MobileHarness app) =>
        new JsonScenarioRepository(Path.Combine(app.DataDirectory, "scenarios")).LoadAllAsync();
}
