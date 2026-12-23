using System.Text.Json;
using NetBench.Features.Scenarios.Domain;
using Xunit;

namespace NetBench.Tests;

public class LoadScenarioTests
{
    private static LoadScenario Sample() => new()
    {
        Name = "Checkout",
        Target = "https://api.shop.dev",
        IsQuickTest = true,
        Requests = [new RequestStep { Method = "POST", Path = "/orders", Headers = { ["X-Client"] = "netbench" }, Body = "{}" }],
        Load = new LoadConfig
        {
            ConcurrentUsers = 8,
            Duration = TimeSpan.FromSeconds(20),
            RampUp = TimeSpan.FromSeconds(5),
            ThinkTime = TimeSpan.FromMilliseconds(100),
        },
    };

    [Fact]
    public void SnapshotCopiesEveryField()
    {
        var scenario = Sample();

        Assert.Equal(JsonSerializer.Serialize(scenario), JsonSerializer.Serialize(scenario.Snapshot()));
    }

    [Fact]
    public void SnapshotDoesNotFollowLaterEdits()
    {
        var scenario = Sample();
        var snapshot = scenario.Snapshot();
        var before = JsonSerializer.Serialize(snapshot);

        scenario.Name = "Renamed";
        scenario.Target = "https://other.dev";
        scenario.Load.ConcurrentUsers = 80;
        scenario.Load.Duration = TimeSpan.FromSeconds(60);
        scenario.Requests[0].Path = "/v2/orders";
        scenario.Requests[0].Headers["X-Client"] = "changed";
        scenario.Requests.Add(new RequestStep());

        Assert.Equal(before, JsonSerializer.Serialize(snapshot));
    }
}
