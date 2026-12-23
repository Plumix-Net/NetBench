using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using Xunit;

namespace NetBench.Tests;

public sealed class JsonBaselineStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "netbench-tests", Guid.NewGuid().ToString("N"));

    private string BaselinesPath => Path.Combine(_directory, "baselines.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static TestRunReport Report(LoadScenario scenario, double p95 = 42) => new()
    {
        Scenario = scenario,
        StartedAt = DateTime.UtcNow,
        FinishedAt = DateTime.UtcNow,
        Summary = new TestRunStats { TotalRequests = 100, RespondedRequests = 100, LatencyP95Ms = p95 },
        StatusCodes = [new StatusCodeBucket { StatusCode = 200, Count = 100 }],
        Timeline =
        [
            new TestRunStats { Elapsed = TimeSpan.FromMilliseconds(250), CurrentRequestsPerSecond = 512.34, IntervalLatencyP95Ms = 41.236 },
            new TestRunStats { Elapsed = TimeSpan.FromMilliseconds(500) },
        ],
    };

    [Fact]
    public void BaselineSurvivesRestartWithItsCharts()
    {
        var report = Report(new LoadScenario { Name = "s", Target = "https://example.com" });
        new JsonBaselineStore(BaselinesPath).Set(report);

        var restored = new JsonBaselineStore(BaselinesPath).Get(report.Scenario.Id);

        Assert.NotNull(restored);
        Assert.True(restored.IsSameRun(report));
        Assert.Equal(42, restored.Summary.LatencyP95Ms);
        Assert.Equal(200, Assert.Single(restored.StatusCodes).StatusCode);
        Assert.Equal([0.25, 0.5], restored.Timeline.Select(s => s.Elapsed.TotalSeconds));
        Assert.Equal([512.3, 0], restored.Timeline.Select(s => s.CurrentRequestsPerSecond));
        Assert.Equal([41.24, 0], restored.Timeline.Select(s => s.IntervalLatencyP95Ms));
    }

    [Fact]
    public void ScenarioHasOneBaseline()
    {
        LoadScenario a = new() { Name = "a" }, b = new() { Name = "b" };
        var store = new JsonBaselineStore(BaselinesPath);
        store.Set(Report(a, p95: 1));
        store.Set(Report(b, p95: 2));
        store.Set(Report(a, p95: 3));
        store.Clear(b.Id);

        var restored = new JsonBaselineStore(BaselinesPath);
        Assert.Equal(3, restored.Get(a.Id)?.Summary.LatencyP95Ms);
        Assert.Null(restored.Get(b.Id));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[{}]")]
    public void BrokenFileMeansNoBaselines(string content)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(BaselinesPath, content);

        Assert.Null(new JsonBaselineStore(BaselinesPath).Get(Guid.NewGuid()));
    }
}
