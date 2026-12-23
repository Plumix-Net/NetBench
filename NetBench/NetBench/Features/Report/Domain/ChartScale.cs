using System.Globalization;

namespace NetBench.Features.Report.Domain;

/// <summary>Расчёты графика без отрисовки: круглые деления осей, подписи и прореживание точек.</summary>
public static class ChartScale
{
    private static readonly double[] _timeSteps = [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800];

    /// <summary>
    /// Шаг и верх оси значений: шаг круглый (1, 2, 2,5 или 5 на степень десяти), верх кратен шагу.
    /// </summary>
    public static (double Maximum, double Step) Values(double maximum, int intervals)
    {
        if (!(maximum > 0))
            return (1, 1);

        var raw = maximum / Math.Max(intervals, 1);
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = magnitude * ((raw / magnitude) switch
        {
            <= 1 => 1,
            <= 2 => 2,
            <= 2.5 => 2.5,
            <= 5 => 5,
            _ => 10,
        });

        return (Math.Ceiling(maximum / step - 1e-9) * step, step);
    }

    /// <summary>Шаг оси времени в секундах — не больше <paramref name="intervals"/> делений.</summary>
    public static double TimeStep(double seconds, int intervals)
    {
        foreach (var step in _timeSteps)
        {
            if (seconds / step <= intervals + 1e-9)
                return step;
        }

        return 3600 * Math.Max(1, Math.Ceiling(seconds / 3600 / Math.Max(intervals, 1)));
    }

    /// <summary>Подпись деления: столько знаков после запятой, сколько нужно шагу.</summary>
    public static string ValueLabel(double value, double step, CultureInfo culture)
    {
        var decimals = 0;
        while (decimals < 4 && Math.Abs(Math.Round(step, decimals) - step) > step * 1e-6)
            decimals++;
        return value.ToString("N" + decimals, culture);
    }

    /// <summary>Прогон до двух минут подписываем секундами, длиннее — минутами и секундами.</summary>
    public static string TimeLabel(double seconds, double span, string secondsUnit, CultureInfo culture, string format = "0.#")
    {
        if (span <= 120)
            return $"{seconds.ToString(format, culture)} {secondsUnit}";

        var whole = (int)Math.Round(seconds);
        return $"{whole / 60}:{whole % 60:00}";
    }

    /// <summary>
    /// Не больше пары точек на столбец пикселей: у часового прогона их 14 тысяч. В столбце остаются
    /// минимум и максимум, поэтому всплески не пропадают; разрывы сохраняются.
    /// </summary>
    public static IReadOnlyList<ChartPoint> Thin(IReadOnlyList<ChartPoint> points, double maximumX, int columns)
    {
        if (columns <= 0 || points.Count <= columns * 2)
            return points;

        var result = new List<ChartPoint>(columns * 2);
        var column = -1;
        ChartPoint low = default, high = default;

        foreach (var point in points)
        {
            if (point.IsGap)
            {
                Flush();
                if (result.Count > 0 && !result[^1].IsGap)
                    result.Add(point);
                continue;
            }

            var next = (int)(point.X / maximumX * columns);
            if (next != column)
            {
                Flush();
                column = next;
                low = high = point;
                continue;
            }

            if (point.Y < low.Y) low = point;
            if (point.Y > high.Y) high = point;
        }

        Flush();
        return result;

        void Flush()
        {
            if (column < 0)
                return;
            var (first, second) = low.X <= high.X ? (low, high) : (high, low);
            result.Add(first);
            if (second != first)
                result.Add(second);
            column = -1;
        }
    }
}
