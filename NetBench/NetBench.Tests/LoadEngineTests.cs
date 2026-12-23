using System.Net;
using System.Net.Sockets;
using NetBench.Features.Scenarios.Domain;
using NetBench.Features.TestRun.Data;
using NetBench.Features.TestRun.Domain;
using Xunit;

namespace NetBench.Tests;

/// <summary>Движок против своих серверов на loopback — без внешней сети.</summary>
public class LoadEngineTests
{
    private static LoadScenario Scenario(string target, int users = 2, double seconds = 1, string method = "GET") => new()
    {
        Name = "test",
        Target = target,
        Requests = [new RequestStep { Method = method, Path = "/" }],
        Load = new LoadConfig { ConcurrentUsers = users, Duration = TimeSpan.FromSeconds(seconds) },
    };

    private static async Task<TestRunReport> RunAsync(LoadScenario scenario)
    {
        await using var engine = new LoadEngine();
        TestRunReport? report = null;
        engine.RunCompleted += r => report = r;
        try
        {
            await engine.RunAsync(scenario);
        }
        catch (OperationCanceledException)
        {
            // прогон остановил сам движок (битый запрос) — отчёт всё равно есть
        }

        return Assert.IsType<TestRunReport>(report);
    }

    [Fact]
    public async Task TargetWithoutSchemeIsRejectedBeforeAnyRequest()
    {
        await using var engine = new LoadEngine();

        await Assert.ThrowsAsync<ArgumentException>(() => engine.RunAsync(Scenario("google.com")));
    }

    [Fact]
    public async Task ClosedPortIsReportedAsConnectionRefusedWithoutLatency()
    {
        var report = await RunAsync(Scenario($"http://127.0.0.1:{FreePort()}/"));

        Assert.True(report.Summary.TotalRequests > 0);
        Assert.Equal(report.Summary.TotalRequests, report.Summary.ErrorCount);
        Assert.Equal(0, report.Summary.RespondedRequests);
        Assert.Equal(0, report.Summary.LatencyP95Ms);
        var error = Assert.Single(report.Errors);
        Assert.Equal(RequestErrorKind.ConnectionRefused, error.Kind);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.Equal(RequestErrorKind.ConnectionRefused, report.Summary.TopError?.Kind);
    }

    [Fact]
    public async Task InvalidRequestStopsTheRunImmediately()
    {
        using var server = new LoopbackServer();
        var started = DateTime.UtcNow;

        var report = await RunAsync(Scenario(server.Url, seconds: 30, method: "BAD METHOD"));

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
        Assert.Equal(RequestErrorKind.InvalidRequest, Assert.Single(report.Errors).Kind);
    }

    [Fact]
    public async Task ResponsesFeedLatencyAndLiveThroughput()
    {
        using var server = new LoopbackServer();
        var engine = new LoadEngine();
        var snapshots = new List<TestRunStats>();
        engine.StatsUpdated += s => { lock (snapshots) snapshots.Add(s); };
        TestRunReport? report = null;
        engine.RunCompleted += r => report = r;

        await engine.RunAsync(Scenario(server.Url, users: 4, seconds: 1.5));
        await engine.DisposeAsync();

        Assert.NotNull(report);
        Assert.Equal(0, report.Summary.ErrorCount);
        Assert.Equal(report.Summary.TotalRequests, report.Summary.RespondedRequests);
        Assert.True(report.Summary.LatencyP95Ms > 0);
        Assert.Empty(report.Errors);
        lock (snapshots)
        {
            Assert.Contains(snapshots, s => s.CurrentRequestsPerSecond > 0 && s.ActiveUsers == 4);
        }
    }

    [Fact]
    public async Task ReportKeepsTheSettingsTheRunStartedWith()
    {
        using var server = new LoopbackServer();
        var scenario = Scenario(server.Url, users: 2, seconds: 0.5);

        await using var engine = new LoadEngine();
        TestRunReport? report = null;
        engine.RunCompleted += r => report = r;
        var run = engine.RunAsync(scenario);

        // Сценарий правят, пока прогон ещё идёт: ни нагрузка, ни отчёт этого не видят.
        scenario.Target = "https://changed.example";
        scenario.Load.ConcurrentUsers = 80;
        scenario.Requests.Clear();
        await run;

        Assert.NotNull(report);
        Assert.Equal(server.Url, report.Scenario.Target);
        Assert.Equal(2, report.Scenario.Load.ConcurrentUsers);
        Assert.Single(report.Scenario.Requests);
        Assert.Equal(scenario.Id, report.Scenario.Id);
        Assert.Equal(0, report.Summary.ErrorCount);
        Assert.False(report.StoppedEarly);
    }

    [Fact]
    public async Task CancelledRunIsMarkedAsStoppedEarly()
    {
        using var server = new LoopbackServer();
        await using var engine = new LoadEngine();
        TestRunReport? report = null;
        engine.RunCompleted += r => report = r;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.RunAsync(Scenario(server.Url, seconds: 30), cts.Token));

        Assert.NotNull(report);
        Assert.True(report.StoppedEarly);
        Assert.True(report.Summary.TotalRequests > 0);
    }

    [Fact]
    public async Task StepPathWithoutSlashStaysOnTheTargetHost()
    {
        using var server = new LoopbackServer();
        var scenario = new LoadScenario
        {
            Target = server.Url.TrimEnd('/'),
            Requests = [new RequestStep { Path = "orders" }],
            Load = new LoadConfig { ConcurrentUsers = 1, Duration = TimeSpan.FromSeconds(0.3) },
        };

        var report = await RunAsync(scenario);

        Assert.Equal(0, report.Summary.ErrorCount);
        Assert.Equal("/orders", server.LastPath);
    }

    [Fact]
    public async Task HeadersAndBodyReachTheServer()
    {
        using var server = new LoopbackServer();
        var step = new RequestStep
        {
            Method = "POST",
            Path = "/orders",
            Headers = { ["Authorization"] = "Bearer test", ["Content-Type"] = "text/csv" },
            Body = "id;1",
        };
        var plain = new RequestStep { Method = "POST", Body = "{}" };
        await using var engine = new LoadEngine();

        var results = await engine.CheckStepsAsync(new LoadScenario { Target = server.Url, Requests = [plain] });
        Assert.Equal(200, Assert.Single(results).StatusCode);
        Assert.StartsWith("application/json", server.LastContentType);

        await engine.CheckStepsAsync(new LoadScenario { Target = server.Url, Requests = [step] });
        Assert.Equal("Bearer test", server.LastAuthorization);
        Assert.Equal("text/csv", server.LastContentType); // свой Content-Type заменяет подставленный
        Assert.Equal("id;1", server.LastBody);
    }

    [Fact]
    public async Task EmptyBodyIsNoBodyButTheContentTypeIsStillSent()
    {
        using var server = new LoopbackServer();
        await using var engine = new LoadEngine();

        await engine.CheckStepsAsync(new LoadScenario { Target = server.Url, Requests = [new RequestStep { Body = "" }] });
        Assert.Null(server.LastContentType);

        await engine.CheckStepsAsync(new LoadScenario
        {
            Target = server.Url,
            Requests = [new RequestStep { Method = "POST", Headers = { ["Content-Type"] = "application/xml" } }],
        });
        Assert.Equal("application/xml", server.LastContentType);
    }

    [Fact]
    public async Task CheckGoesThroughAllStepsEvenIfOneIsBroken()
    {
        using var server = new LoopbackServer();
        await using var engine = new LoadEngine();

        var results = await engine.CheckStepsAsync(new LoadScenario
        {
            Target = server.Url,
            Requests = [new RequestStep { Headers = { ["X Client"] = "1" } }, new RequestStep { Path = "/ok" }],
        });

        Assert.Equal(RequestErrorKind.InvalidRequest, results[0].ErrorKind);
        Assert.Equal(200, results[1].StatusCode);
        Assert.Equal("/ok", server.LastPath);
    }

    [Fact]
    public async Task StopRightAfterTheStartStillGivesAReport()
    {
        using var server = new LoopbackServer();
        for (var i = 0; i < 20; i++)
        {
            TestRunReport? report = null;
            await using var engine = new LoadEngine();
            engine.RunCompleted += r => report = r;
            using var cts = new CancellationTokenSource();

            var run = engine.RunAsync(Scenario(server.Url, users: 2, seconds: 10), cts.Token);
            await cts.CancelAsync();
            try
            {
                await run;
            }
            catch (OperationCanceledException)
            {
                // так прогон сообщает об остановке
            }

            Assert.True(report?.StoppedEarly);
        }
    }

    [Fact]
    public async Task RampUpLongerThanTheRunDoesNotProlongIt()
    {
        using var server = new LoopbackServer();
        var scenario = Scenario(server.Url, users: 20, seconds: 0.5);
        scenario.Load.RampUp = TimeSpan.FromSeconds(20);
        scenario.Load.ThinkTime = TimeSpan.FromMilliseconds(20);

        var report = await RunAsync(scenario);

        Assert.True(report.Summary.Elapsed < TimeSpan.FromSeconds(5), $"{report.Summary.Elapsed}");
        Assert.False(report.StoppedEarly);
    }

    private static int FreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    private sealed class LoopbackServer : IDisposable
    {
        private readonly HttpListener _listener = new();

        public LoopbackServer()
        {
            Url = $"http://127.0.0.1:{FreePort()}/";
            _listener.Prefixes.Add(Url);
            _listener.Start();
            _ = Task.Run(ServeAsync);
        }

        public string Url { get; }

        public string? LastPath { get; private set; }
        public string? LastAuthorization { get; private set; }
        public string? LastContentType { get; private set; }
        public string? LastBody { get; private set; }

        public void Dispose() => _listener.Close();

        private async Task ServeAsync()
        {
            while (_listener.IsListening)
            {
                try
                {
                    var context = await _listener.GetContextAsync();
                    LastPath = context.Request.Url?.AbsolutePath;
                    LastAuthorization = context.Request.Headers["Authorization"];
                    LastContentType = context.Request.ContentType;
                    LastBody = await new StreamReader(context.Request.InputStream).ReadToEndAsync();
                    context.Response.StatusCode = 200;
                    context.Response.Close();
                }
                catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }
            }
        }
    }
}
