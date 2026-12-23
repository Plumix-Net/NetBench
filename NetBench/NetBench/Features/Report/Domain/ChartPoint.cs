namespace NetBench.Features.Report.Domain;

public readonly record struct ChartPoint(double X, double Y)
{
    /// <summary>Разрыв линии: в этот момент значения не было (например, сервер не ответил ни разу).</summary>
    public static ChartPoint Gap(double x) => new(x, double.NaN);

    public bool IsGap => double.IsNaN(Y);
}
