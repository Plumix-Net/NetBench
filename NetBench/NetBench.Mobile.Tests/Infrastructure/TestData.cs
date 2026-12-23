using NetBench.Features.Scenarios.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;

namespace NetBench.Mobile.Tests.Infrastructure;

/// <summary>Каталог данных, с которым приложение «уже пользовались»: сценарии, история, эталоны.</summary>
public static class TestData
{
    public static async Task<string> SeedAsync(
        LoadScenario? scenario = null, IEnumerable<TestRunReport>? history = null, TestRunReport? baseline = null)
    {
        var directory = Directory.CreateTempSubdirectory("netbench-mobile-tests-").FullName;
        if (scenario is not null)
            await new JsonScenarioRepository(Path.Combine(directory, "scenarios")).SaveAsync(scenario);

        var reports = new JsonReportStore(Path.Combine(directory, "history.json"));
        foreach (var report in history ?? [])
            reports.Save(report);
        if (baseline is not null)
            new JsonBaselineStore(Path.Combine(directory, "baselines.json")).Set(baseline);
        return directory;
    }

    public static LoadScenario Scenario(string target = "https://api.example.com/orders", int users = 50, int seconds = 30) => new()
    {
        Name = "Checkout API",
        Target = target,
        Load = new LoadConfig { ConcurrentUsers = users, Duration = TimeSpan.FromSeconds(seconds) },
    };

    public static TestRunReport Report(
        LoadScenario scenario, DateTime startedAt, double p95 = 40, double errorShare = 0, bool stoppedInBackground = false)
    {
        var elapsed = stoppedInBackground ? TimeSpan.FromSeconds(3.5) : scenario.Load.Duration;
        const long Total = 10_000;
        var failed = (long)(Total * errorShare);

        return new TestRunReport
        {
            Scenario = scenario.Snapshot(),
            StartedAt = startedAt,
            FinishedAt = startedAt + elapsed,
            StoppedEarly = stoppedInBackground,
            StoppedInBackground = stoppedInBackground,
            Summary = new TestRunStats
            {
                RequestsPerSecond = 1000,
                TotalRequests = Total,
                ErrorCount = failed,
                RespondedRequests = Total,
                LatencyP50Ms = 30,
                LatencyP95Ms = p95,
                LatencyP99Ms = p95 * 1.5,
                LatencyMaxMs = p95 * 2,
                Elapsed = elapsed,
            },
            StatusCodes = failed == 0
                ? [new StatusCodeBucket { StatusCode = 200, Count = Total }]
                : [new StatusCodeBucket { StatusCode = 200, Count = Total - failed }, new StatusCodeBucket { StatusCode = 503, Count = failed }],
        };
    }
}
