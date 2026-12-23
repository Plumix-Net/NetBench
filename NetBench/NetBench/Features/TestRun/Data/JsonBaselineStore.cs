using System.Text.Json;
using System.Text.Json.Serialization;
using NetBench.Features.TestRun.Domain;

namespace NetBench.Features.TestRun.Data;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<StoredBaseline>))]
internal sealed partial class BaselineJsonContext : JsonSerializerContext;

/// <summary>
/// Эталон на диске: отчёт без хроники и три её ряда — ровно то, что рисуют графики. Полные снапшоты
/// часового прогона заняли бы мегабайты.
/// </summary>
internal sealed class StoredBaseline
{
    public TestRunReport? Report { get; init; }
    public double[] Seconds { get; init; } = [];
    public double[] RequestsPerSecond { get; init; } = [];
    public double[] LatencyP95Ms { get; init; } = [];

    public static StoredBaseline From(TestRunReport report) => new()
    {
        Report = report.WithTimeline([]),
        Seconds = [.. report.Timeline.Select(s => Math.Round(s.Elapsed.TotalSeconds, 3))],
        RequestsPerSecond = [.. report.Timeline.Select(s => Math.Round(s.CurrentRequestsPerSecond, 1))],
        LatencyP95Ms = [.. report.Timeline.Select(s => Math.Round(s.IntervalLatencyP95Ms, 2))],
    };

    public TestRunReport? ToReport()
    {
        if (Report is not { Scenario: not null, Summary: not null })
            return null;

        var timeline = new TestRunStats[Math.Min(Seconds.Length, Math.Min(RequestsPerSecond.Length, LatencyP95Ms.Length))];
        for (var i = 0; i < timeline.Length; i++)
        {
            timeline[i] = new TestRunStats
            {
                Elapsed = TimeSpan.FromSeconds(Seconds[i]),
                CurrentRequestsPerSecond = RequestsPerSecond[i],
                IntervalLatencyP95Ms = LatencyP95Ms[i],
            };
        }

        return Report.WithTimeline(timeline);
    }
}

/// <summary>Эталоны одним файлом рядом с историей; пишется, когда эталон меняют.</summary>
public sealed class JsonBaselineStore : IBaselineStore
{
    private readonly Dictionary<Guid, TestRunReport> _baselines = [];
    private readonly string _path;

    public JsonBaselineStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NetBench", "baselines.json");

        foreach (var stored in Load(_path))
        {
            if (stored.ToReport() is { } report)
                _baselines[report.Scenario.Id] = report;
        }
    }

    public TestRunReport? Get(Guid scenarioId) => _baselines.GetValueOrDefault(scenarioId);

    public void Set(TestRunReport report)
    {
        _baselines[report.Scenario.Id] = report;
        Persist();
    }

    public void Clear(Guid scenarioId)
    {
        if (_baselines.Remove(scenarioId))
            Persist();
    }

    private void Persist()
    {
        // Не записалось — эталон остаётся в памяти до перезапуска, как и история.
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temp = _path + ".tmp";
            List<StoredBaseline> stored = [.. _baselines.Values.Select(StoredBaseline.From)];
            File.WriteAllText(temp, JsonSerializer.Serialize(stored, BaselineJsonContext.Default.ListStoredBaseline));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static List<StoredBaseline> Load(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize(File.ReadAllText(path), BaselineJsonContext.Default.ListStoredBaseline) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }
}
