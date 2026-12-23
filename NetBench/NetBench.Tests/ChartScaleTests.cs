using System.Globalization;
using Xunit;
using NetBench.Features.Report.Domain;

namespace NetBench.Tests;

public class ChartScaleTests
{
    private static readonly CultureInfo _culture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData(192, 4, 200, 50)]
    [InlineData(1290, 3, 1500, 500)]
    [InlineData(200, 4, 200, 50)]
    [InlineData(8.3, 4, 10, 2.5)]
    [InlineData(0.7, 4, 0.8, 0.2)]
    [InlineData(0, 4, 1, 1)]
    [InlineData(double.NaN, 4, 1, 1)]
    public void ValueAxisHasRoundSteps(double maximum, int intervals, double top, double step)
    {
        var axis = ChartScale.Values(maximum, intervals);

        Assert.Equal(top, axis.Maximum, 6);
        Assert.Equal(step, axis.Step, 6);
    }

    [Fact]
    public void ValueAxisAlwaysCoversTheDataWithinTheRequestedIntervals()
    {
        for (var maximum = 0.013; maximum < 5_000_000; maximum *= 1.17)
        {
            var (top, step) = ChartScale.Values(maximum, 4);

            Assert.True(top >= maximum * 0.999999, $"{maximum}: верх {top}");
            Assert.InRange(top / step, 1, 4.000001);
        }
    }

    [Theory]
    [InlineData(20, 5, 5)]
    [InlineData(1, 6, 1)]
    [InlineData(60, 6, 10)]
    [InlineData(300, 6, 60)]
    [InlineData(3600, 6, 600)]
    [InlineData(86400, 6, 14400)]
    public void TimeAxisHasRoundSteps(double seconds, int intervals, double step) =>
        Assert.Equal(step, ChartScale.TimeStep(seconds, intervals));

    [Fact]
    public void LabelsShowAsManyDecimalsAsTheStepNeeds()
    {
        Assert.Equal("1,500", ChartScale.ValueLabel(1500, 500, _culture));
        Assert.Equal("5.0", ChartScale.ValueLabel(5, 2.5, _culture));
        Assert.Equal("0.25", ChartScale.ValueLabel(0.25, 0.25, _culture));
        Assert.Equal("15 s", ChartScale.TimeLabel(15, 20, "s", _culture));
        Assert.Equal("5:00", ChartScale.TimeLabel(300, 600, "s", _culture));
    }

    [Fact]
    public void ThinningKeepsSpikesOrderAndGaps()
    {
        var points = Enumerable.Range(0, 14_400)
            .Select(i => i is >= 7000 and < 7100
                ? ChartPoint.Gap(i * 0.25)
                : new ChartPoint(i * 0.25, i == 5001 ? 900 : 40 + i % 3))
            .ToList();

        var thin = ChartScale.Thin(points, 3600, 500);

        Assert.True(thin.Count <= 1002, $"точек {thin.Count}");
        Assert.Contains(points[5001], thin);
        Assert.Single(thin, p => p.IsGap);
        Assert.Equal(thin.OrderBy(p => p.X), thin);
    }

    [Fact]
    public void ShortSeriesIsNotThinned()
    {
        List<ChartPoint> points = [new(0, 1), new(1, 2)];

        Assert.Same(points, ChartScale.Thin(points, 20, 500));
    }
}
