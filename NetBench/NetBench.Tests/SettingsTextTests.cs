using NetBench.Features.Report.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Localization;
using Xunit;

namespace NetBench.Tests;

public class SettingsTextTests
{
    [Fact]
    public void SameSettingsHaveNoDifference()
    {
        var scenario = new LoadScenario { Name = "a", Target = "https://api.shop.dev" };

        // Имя на прогон не влияет.
        var renamed = scenario.Snapshot();
        renamed.Name = "b";

        Assert.Null(SettingsText.Difference(scenario, renamed));
    }

    [Fact]
    public void NamesOnlyWhatDiffers()
    {
        var then = new LoadScenario { Target = "https://api.shop.dev", Load = new LoadConfig { ConcurrentUsers = 50 } };
        var now = new LoadScenario { Target = "https://api.shop.dev", Load = new LoadConfig { ConcurrentUsers = 25 } };

        Assert.Equal(Strings.Instance.Root.Bench.DiffUsers("50"), SettingsText.Difference(then, now));
    }
}
