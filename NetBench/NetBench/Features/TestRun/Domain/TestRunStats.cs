using System.Text.Json.Serialization;
using NetBench.Features.Scenarios.Domain;

namespace NetBench.Features.TestRun.Domain;

public sealed class TestRunStats
{
    /// <summary>Средний RPS с начала прогона — итог для отчёта.</summary>
    public double RequestsPerSecond { get; init; }

    /// <summary>RPS за последний интервал снапшота (~250 мс) — живая цифра и график во время прогона.</summary>
    public double CurrentRequestsPerSecond { get; init; }

    public long TotalRequests { get; init; }
    public long ErrorCount { get; init; }
    public double ErrorRate => TotalRequests == 0 ? 0 : (double)ErrorCount / TotalRequests;

    /// <summary>
    /// Запросы, на которые сервер ответил (любым кодом). Задержки и перцентили считаются только по ним:
    /// время «до ошибки соединения» — не время ответа сервера.
    /// </summary>
    public long RespondedRequests { get; init; }

    /// <summary>
    /// Есть ли что показывать в задержках. У отчётов, записанных до появления <see cref="RespondedRequests"/>,
    /// поле равно 0, но задержки посчитаны — их узнаём по ненулевому максимуму.
    /// </summary>
    [JsonIgnore]
    public bool HasLatency => RespondedRequests > 0 || LatencyMaxMs > 0;

    public double LatencyP50Ms { get; init; }
    public double LatencyP95Ms { get; init; }
    public double LatencyP99Ms { get; init; }
    public double LatencyMinMs { get; init; }
    public double LatencyMaxMs { get; init; }
    public double LatencyMeanMs { get; init; }

    /// <summary>P95 ответов за последний интервал снапшота; 0 — ответов в интервале не было.</summary>
    public double IntervalLatencyP95Ms { get; init; }

    public long TotalBytesReceived { get; init; }

    /// <summary>Запросы в полёте прямо сейчас.</summary>
    public int ActiveConnections { get; init; }

    /// <summary>Запущенные виртуальные пользователи — растут во время ramp-up.</summary>
    public int ActiveUsers { get; init; }

    public TimeSpan Elapsed { get; init; }

    /// <summary>Самая частая причина запросов без ответа; null — таких не было.</summary>
    public ErrorBucket? TopError { get; init; }
}

public sealed class TestRunReport
{
    /// <summary>Настройки на момент запуска (<see cref="LoadScenario.Snapshot"/>), а не текущий сценарий.</summary>
    public LoadScenario Scenario { get; init; } = null!;
    public DateTime StartedAt { get; init; }
    public DateTime FinishedAt { get; init; }

    /// <summary>
    /// Прогон остановлен раньше заданной длительности — пользователем или самим движком. В истории,
    /// записанной до появления поля, — <c>false</c>: причину остановки там не узнать.
    /// </summary>
    public bool StoppedEarly { get; init; }

    /// <summary>
    /// Прогон оборвался, потому что приложение на телефоне свернули, — иначе спустя день не вспомнить, почему он
    /// неполный. Только у <see cref="StoppedEarly"/>; движок причины не знает, её ставит экран прогона.
    /// </summary>
    public bool StoppedInBackground { get; init; }

    public TestRunStats Summary { get; init; } = null!;
    public IReadOnlyList<StatusCodeBucket> StatusCodes { get; init; } = [];

    /// <summary>Запросы без ответа по причинам, частые первыми.</summary>
    public IReadOnlyList<ErrorBucket> Errors { get; init; } = [];

    /// <summary>Снапшоты статистики по ходу прогона (~4/с) — для графиков в отчёте.</summary>
    public IReadOnlyList<TestRunStats> Timeline { get; init; } = [];

    /// <summary>Тот же прогон, прочитанный с диска, — другой объект; узнаём по сценарию и времени начала.</summary>
    public bool IsSameRun(TestRunReport other) =>
        Scenario.Id == other.Scenario.Id && StartedAt == other.StartedAt;

    /// <summary>Копия с другой хроникой: на диск она не идёт или идёт отдельно. Новое поле — добавить и сюда.</summary>
    public TestRunReport WithTimeline(IReadOnlyList<TestRunStats> timeline) => Copy(timeline, StoppedInBackground);

    /// <summary>Тот же отчёт с причиной «приложение свернули»; дошедший до конца прогон ею не помечаем.</summary>
    public TestRunReport MarkStoppedInBackground() => StoppedEarly ? Copy(Timeline, stoppedInBackground: true) : this;

    private TestRunReport Copy(IReadOnlyList<TestRunStats> timeline, bool stoppedInBackground) => new()
    {
        Scenario = Scenario,
        StartedAt = StartedAt,
        FinishedAt = FinishedAt,
        StoppedEarly = StoppedEarly,
        StoppedInBackground = stoppedInBackground,
        Summary = Summary,
        StatusCodes = StatusCodes,
        Errors = Errors,
        Timeline = timeline,
    };
}

public sealed class StatusCodeBucket
{
    public int StatusCode { get; init; }
    public long Count { get; init; }
}

public sealed class ErrorBucket
{
    public RequestErrorKind Kind { get; init; }
    public long Count { get; init; }

    /// <summary>Текст первого исключения этого вида — подробность для пользователя (может быть пустым).</summary>
    public string? Message { get; init; }
}
