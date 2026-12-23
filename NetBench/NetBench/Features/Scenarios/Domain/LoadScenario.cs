using System.Text.Json.Serialization;

namespace NetBench.Features.Scenarios.Domain;

public sealed class LoadScenario
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;

    /// <summary>
    /// Разовый прогон с экрана быстрого теста: такого сценария нет в репозитории, а имя
    /// показывается локализованным на текущем языке, а не тем, что было при запуске.
    /// </summary>
    public bool IsQuickTest { get; set; }

    public List<RequestStep> Requests { get; init; } = [];
    public LoadConfig Load { get; init; } = new();

    /// <summary>
    /// Независимая копия со всеми шагами и нагрузкой: прогон и его отчёт описывают то, что было
    /// при запуске, и не должны меняться вместе со сценарием. Новое поле — добавить и сюда.
    /// </summary>
    public LoadScenario Snapshot() => new()
    {
        Id = Id,
        Name = Name,
        Target = Target,
        IsQuickTest = IsQuickTest,
        Requests = [.. Requests.Select(step => step.Copy())],
        Load = Load.Copy(),
    };

    /// <summary>Что уходит на сервер: сценарий без шагов — это один GET на Target.</summary>
    [JsonIgnore]
    public IReadOnlyList<RequestStep> EffectiveSteps => Requests.Count > 0 ? Requests : [new RequestStep()];

    /// <summary>Прогоны пошли бы с одинаковыми настройками: адрес, запросы и нагрузка. Имя не считается.</summary>
    public bool HasSameSettings(LoadScenario other) =>
        Target == other.Target && Load.HasSameContent(other.Load) && HasSameRequests(other.Requests);

    /// <summary>Сценарий без шагов и сценарий с одним «пустым» GET отправляют одно и то же.</summary>
    public bool HasSameRequests(IReadOnlyList<RequestStep> other)
    {
        if (RequestStep.IsPlainGet(Requests) || Requests.Count == 0)
            return RequestStep.IsPlainGet(other) || other.Count == 0;

        return Requests.Count == other.Count && Requests.Zip(other).All(pair => pair.First.HasSameContent(pair.Second));
    }
}

public sealed class RequestStep
{
    public string Method { get; set; } = "GET";
    public string Path { get; set; } = "/";
    public Dictionary<string, string> Headers { get; init; } = [];
    public string? Body { get; set; }

    /// <summary>Шаги отправят одинаковый запрос; пустые путь и тело равны отсутствующим.</summary>
    public bool HasSameContent(RequestStep other) =>
        Method == other.Method &&
        (Path ?? "") == (other.Path ?? "") &&
        HasSamePayload(other);

    /// <summary>Одинаковые заголовки и тело; пустое тело равно отсутствующему.</summary>
    public bool HasSamePayload(RequestStep other) =>
        (Body ?? "") == (other.Body ?? "") &&
        Headers.Count == other.Headers.Count &&
        Headers.All(h => other.Headers.TryGetValue(h.Key, out var value) && value == h.Value);

    [JsonIgnore]
    public bool HasPayload => Headers.Count > 0 || !string.IsNullOrEmpty(Body);

    /// <summary>Шаг бьёт в сам Target, без своего пути (см. <see cref="TargetUrl.Combine"/>).</summary>
    [JsonIgnore]
    public bool TargetsRoot => string.IsNullOrEmpty(Path) || Path == "/";

    /// <summary>Единственный шаг, который ничего не добавляет к адресу: то же, что сценарий без шагов.</summary>
    public static bool IsPlainGet(IReadOnlyList<RequestStep> steps) =>
        steps is [{ Method: "GET", Headers.Count: 0, TargetsRoot: true } step] && string.IsNullOrEmpty(step.Body);

    public RequestStep Copy() => new()
    {
        Method = Method,
        Path = Path,
        Headers = new Dictionary<string, string>(Headers),
        Body = Body,
    };
}

public sealed class LoadConfig
{
    public int ConcurrentUsers { get; set; } = 10;
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan RampUp { get; set; } = TimeSpan.Zero;
    public TimeSpan ThinkTime { get; set; } = TimeSpan.Zero;

    public bool HasSameContent(LoadConfig other) =>
        ConcurrentUsers == other.ConcurrentUsers &&
        Duration == other.Duration &&
        RampUp == other.RampUp &&
        ThinkTime == other.ThinkTime;

    public LoadConfig Copy() => new()
    {
        ConcurrentUsers = ConcurrentUsers,
        Duration = Duration,
        RampUp = RampUp,
        ThinkTime = ThinkTime,
    };
}
