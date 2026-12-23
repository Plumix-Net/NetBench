using NetBench.Features.Report.Presentation.Desktop;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Domain;
using NetBench.Features.TestRun.Presentation.Desktop;
using Xunit;

namespace NetBench.Tests;

public class ReportFormattingTests
{
    private static TestRunReport Report(bool stoppedEarly = false, params TestRunStats[] timeline) => new()
    {
        Scenario = new LoadScenario { Name = "s", Load = new LoadConfig { Duration = TimeSpan.FromSeconds(20) } },
        Summary = new TestRunStats { Elapsed = TimeSpan.FromSeconds(stoppedEarly ? 2 : 20), TotalRequests = 1 },
        StoppedEarly = stoppedEarly,
        Timeline = timeline,
    };

    [Fact]
    public void LatencyTimelineShowsIntervalSpikesNotTheRunningPercentile()
    {
        var report = Report(false,
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(1), LatencyP95Ms = 40, IntervalLatencyP95Ms = 40 },
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(2), LatencyP95Ms = 42, IntervalLatencyP95Ms = 190 },
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(3), LatencyP95Ms = 42, IntervalLatencyP95Ms = 0 });

        // Секунда без ответов — разрыв, а не нулевая задержка.
        Assert.Equal([40, 190, double.NaN], ReportFormatting.LatencyTimeline(report).Select(p => p.Y).ToArray());
    }

    [Fact]
    public void TimelineDropsTheScrapSnapshotTakenAtTheMomentOfStopping()
    {
        var report = Report(false,
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(0.25), CurrentRequestsPerSecond = 1000, IntervalLatencyP95Ms = 40 },
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(0.5), CurrentRequestsPerSecond = 1100, IntervalLatencyP95Ms = 41 },
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(0.503), CurrentRequestsPerSecond = 9000, IntervalLatencyP95Ms = 300 });

        Assert.Equal([1000, 1100], ReportFormatting.RpsTimeline(report).Select(p => p.Y).ToArray());
        Assert.Equal([40, 41], ReportFormatting.LatencyTimeline(report).Select(p => p.Y).ToArray());
    }

    [Fact]
    public void TimelineEndsWithTheLoadNotWithTheStragglers()
    {
        var report = Report(false,
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(19.77), CurrentRequestsPerSecond = 1000, IntervalLatencyP95Ms = 40 },
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(20.02), CurrentRequestsPerSecond = 1100, IntervalLatencyP95Ms = 41 },
            new TestRunStats { Elapsed = TimeSpan.FromSeconds(20.2), CurrentRequestsPerSecond = 30, IntervalLatencyP95Ms = 230 });

        Assert.Equal([1000, 1100], ReportFormatting.RpsTimeline(report).Select(p => p.Y).ToArray());
        Assert.Equal([40, 41], ReportFormatting.LatencyTimeline(report).Select(p => p.Y).ToArray());
    }

    [Fact]
    public void RunStatusCountsDownAndThenFinishes()
    {
        string Status(double elapsed, double duration) =>
            TestRunViewModel.RunStatus(TimeSpan.FromSeconds(elapsed), TimeSpan.FromSeconds(duration));

        Assert.Contains("11", Status(9.2, 20));
        Assert.Contains("5:00", Status(300, 600));
        Assert.NotEqual(Status(19.5, 20), Status(20, 20));
        Assert.Equal(Status(20, 20), Status(21, 20));
    }

    [Fact]
    public void MetaTellsAStoppedRunFromAFullOne()
    {
        var full = ReportFormatting.Meta(Report()).Split('·')[1];
        var stopped = ReportFormatting.Meta(Report(stoppedEarly: true)).Split('·')[1];

        // Остановленный называет и прошедшее время, и заданное.
        Assert.Contains(2.0.ToString("F1"), stopped);
        Assert.Contains("20", stopped);
        Assert.DoesNotContain(2.0.ToString("F1"), full);
    }
}
