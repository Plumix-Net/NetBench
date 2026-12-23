using System.Globalization;
using NetBench.Features.Report.Domain;
using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Localization;
using Xunit;

namespace NetBench.Tests;

public sealed class RunComparisonTests
{
    private static LoadScenario Scenario(string target = "https://shop.dev/api/orders", params RequestStep[] steps) => new()
    {
        Name = "s",
        Target = target,
        Requests = [.. steps],
        Load = new LoadConfig { ConcurrentUsers = 50, Duration = TimeSpan.FromSeconds(20) },
    };

    private static TestRunReport Report(LoadScenario? scenario = null, double rps = 1000, double p50 = 36, double p95 = 44,
        double p99 = 121, double max = 168, long errors = 0, bool stopped = false, long responded = 10_000) => new()
    {
        Scenario = scenario ?? Scenario(),
        StoppedEarly = stopped,
        Summary = new TestRunStats
        {
            TotalRequests = 10_000,
            RespondedRequests = responded,
            ErrorCount = errors,
            RequestsPerSecond = rps,
            LatencyP50Ms = p50,
            LatencyP95Ms = p95,
            LatencyP99Ms = p99,
            LatencyMaxMs = max,
            Elapsed = TimeSpan.FromSeconds(stopped ? 2 : 20),
        },
    };

    [Fact]
    public void OnlyNoticeableChangesAreRated()
    {
        // Как на макете: RPS −4,4 % и p50 +2 мс — разброс, остальное стало хуже.
        var c = new RunComparison(Report(rps: 1186, p50: 38, p95: 50, p99: 192, max: 303, errors: 40), Report(rps: 1241, errors: 10));

        Assert.True(c.IsRated);
        Assert.Equal(
            (MetricChange.None, MetricChange.None, MetricChange.Worse, MetricChange.Worse, MetricChange.Worse, MetricChange.Worse),
            (c.Rps, c.P50, c.P95, c.P99, c.Max, c.Errors));
    }

    [Fact]
    public void GrowthOfRpsIsBetterAndGrowthOfLatencyIsWorse()
    {
        Assert.Equal(MetricChange.Better, new RunComparison(Report(rps: 1200), Report()).Rps);
        Assert.Equal(MetricChange.Worse, new RunComparison(Report(rps: 800), Report()).Rps);
        Assert.Equal(MetricChange.Better, new RunComparison(Report(p95: 30), Report()).P95);
        Assert.Equal(MetricChange.Better, new RunComparison(Report(), Report(errors: 100)).Errors);
    }

    [Fact]
    public void FractionsOfAMillisecondAreNoise() =>
        Assert.Equal(MetricChange.None, new RunComparison(Report(p95: 1.4), Report(p95: 0.9)).P95);

    [Fact]
    public void DifferentConditionsAreNamedAndNotRated()
    {
        var other = Scenario("https://shop.dev/api/v1/orders");
        other.Load.ConcurrentUsers = 25;
        other.Load.ThinkTime = TimeSpan.FromMilliseconds(100);

        var c = new RunComparison(Report(), Report(other, p95: 10));

        Assert.False(c.IsRated);
        Assert.Equal(ConditionDifference.Requests | ConditionDifference.Users | ConditionDifference.Pause, c.Conditions);
        Assert.Equal(MetricChange.None, c.P95);
    }

    [Fact]
    public void SameRequestWrittenDifferentlyIsTheSameCondition()
    {
        var split = Scenario("https://shop.dev", new RequestStep { Path = "/api/orders" });
        Assert.Equal(ConditionDifference.None, RunComparison.Difference(Scenario(), split));
        Assert.Equal(ConditionDifference.None, RunComparison.Difference(Scenario(), Scenario(steps: new RequestStep())));

        var token = Scenario(steps: new RequestStep { Headers = { ["Authorization"] = "x" } });
        Assert.Equal(ConditionDifference.Payload, RunComparison.Difference(Scenario(), token));
    }

    [Fact]
    public void StoppedOrUnansweredRunIsNeverRated()
    {
        Assert.Equal(ConditionDifference.Elapsed, new RunComparison(Report(stopped: true), Report()).Conditions);
        Assert.False(new RunComparison(Report(stopped: true), Report()).IsRated);
        Assert.False(new RunComparison(Report(max: 0, responded: 0), Report()).IsRated);
        Assert.False(RunComparison.CanBeBaseline(Report(stopped: true)));
        Assert.False(RunComparison.CanBeBaseline(Report(max: 0, responded: 0)));
        Assert.True(RunComparison.CanBeBaseline(Report()));
    }

    // ---- Слова и числа ----

    [Fact]
    public void VerdictNamesTheTwoMainFacts()
    {
        var strings = Strings.Instance.Root.Bench;
        string Verdict(TestRunReport run, TestRunReport other) => ComparisonText.Verdict(new RunComparison(run, other), withBaseline: true);

        Assert.Equal(strings.NoDifference, Verdict(Report(), Report()));
        Assert.Equal($"{strings.LatencyUp("P95", "6")}, {strings.LatencyUpAlso("P99", "71")}",
            Verdict(Report(p95: 50, p99: 192, rps: 500), Report()));
        Assert.Equal($"{strings.ErrorsUp(strings.PercentagePoints("1"))}, {strings.LatencyUp("P95", "6")}",
            Verdict(Report(p95: 50, p99: 192, errors: 100), Report()));
        // Стало и хуже и лучше — сначала о плохом.
        Assert.Equal(strings.RpsDown(strings.PercentValue("20")), Verdict(Report(rps: 800, p95: 20), Report()));
        Assert.Equal(strings.LatencyDown("P95", "24"), Verdict(Report(p95: 20), Report()));
    }

    [Theory]
    [InlineData(50.4, 43.6, "+6")] // разница показанных 50 и 44
    [InlineData(44, 50, "\u22126")]
    [InlineData(44.2, 43.8, "0")]
    [InlineData(2.5, 1.2, "+1.3")]
    public void LatencyDifferenceMatchesTheShownNumbers(double now, double then, string expected)
    {
        var separator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
        Assert.Equal(expected.Replace(".", separator),
            ComparisonText.LatencyDelta(Report(p95: now).Summary, Report(p95: then).Summary, s => s.LatencyP95Ms));
    }

    [Fact]
    public void UnansweredRunHasNoLatencyDifference() => Assert.Equal(Strings.Instance.Root.TestRun.NoValue,
        ComparisonText.LatencyDelta(Report(max: 0, responded: 0).Summary, Report().Summary, s => s.LatencyP95Ms));

    [Fact]
    public void ConditionsNeverShowHeaderValues()
    {
        LoadScenario With(string token) => Scenario(steps: new RequestStep { Headers = { ["Authorization"] = token } });

        var row = Assert.Single(ComparisonText.Conditions(new RunComparison(Report(With("secret-a")), Report(With("secret-b")))));

        Assert.NotEqual(row.Value, row.OtherValue);
        Assert.DoesNotContain("secret", row.Value + row.OtherValue);
    }

    [Fact]
    public void OnlyDifferentHostsAreSpelledOut()
    {
        ConditionRow Row(string other) =>
            Assert.Single(ComparisonText.Conditions(new RunComparison(Report(), Report(Scenario(other)))));

        Assert.Equal("GET /api/v1/orders", Row("https://shop.dev/api/v1/orders").OtherValue);
        Assert.Equal("GET https://staging.shop.dev/api/orders", Row("https://staging.shop.dev/api/orders").OtherValue);
    }
}
