using System.Globalization;

namespace Budget.Web.Charts;

public sealed record ChartSlice(string Label, decimal Value, string Color);

public sealed record DonutSegment(ChartSlice Slice, string Path, double Fraction);

public sealed record BarGroup(string Label, IReadOnlyList<decimal> Values);

/// <summary>
/// Geometrie grafů pro vlastní SVG komponenty. Čísla se zapisují vždy s desetinnou tečkou –
/// s českou kulturou by "12,5" v atributu d rozbilo celý obrázek.
/// </summary>
public static class ChartGeometry
{
    public static string F(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Výseče prstencového grafu. Záporné a nulové hodnoty se vynechají.</summary>
    public static IReadOnlyList<DonutSegment> Donut(
        IReadOnlyList<ChartSlice> slices, double cx, double cy, double outerRadius, double innerRadius)
    {
        var positive = slices.Where(s => s.Value > 0).ToList();
        var total = positive.Sum(s => (double)s.Value);
        if (total <= 0)
        {
            return [];
        }

        var result = new List<DonutSegment>(positive.Count);
        var angle = 0.0;
        foreach (var slice in positive)
        {
            var fraction = (double)slice.Value / total;
            var sweep = fraction * 2 * Math.PI;
            var path = fraction >= 0.99999
                ? FullRing(cx, cy, outerRadius, innerRadius)
                : RingSegment(cx, cy, outerRadius, innerRadius, angle, angle + sweep);
            result.Add(new DonutSegment(slice, path, fraction));
            angle += sweep;
        }

        return result;
    }

    /// <summary>Hodnoty osy Y: „hezké“ kroky 1, 2, 2,5 nebo 5 × 10^n od nuly do čísla ≥ max.</summary>
    public static IReadOnlyList<double> NiceTicks(double max, int targetCount = 5)
    {
        if (max <= 0 || double.IsNaN(max) || double.IsInfinity(max))
        {
            return [0, 1];
        }

        var rough = max / Math.Max(1, targetCount);
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.Select(m => m * magnitude).First(s => s >= rough);
        var ticks = new List<double>();
        for (var v = 0.0; ; v += step)
        {
            var rounded = Math.Round(v, 10);
            ticks.Add(rounded);
            if (rounded >= max)
            {
                break;
            }
        }

        return ticks;
    }

    /// <summary>Úhel 0 = nahoře, po směru hodinových ručiček.</summary>
    internal static (double X, double Y) Point(double cx, double cy, double r, double angle) =>
        (cx + (r * Math.Sin(angle)), cy - (r * Math.Cos(angle)));

    private static string RingSegment(double cx, double cy, double ro, double ri, double from, double to)
    {
        var large = to - from > Math.PI ? 1 : 0;
        var (x1, y1) = Point(cx, cy, ro, from);
        var (x2, y2) = Point(cx, cy, ro, to);
        var (x3, y3) = Point(cx, cy, ri, to);
        var (x4, y4) = Point(cx, cy, ri, from);
        return $"M{F(x1)} {F(y1)}A{F(ro)} {F(ro)} 0 {large} 1 {F(x2)} {F(y2)}"
            + $"L{F(x3)} {F(y3)}A{F(ri)} {F(ri)} 0 {large} 0 {F(x4)} {F(y4)}Z";
    }

    /// <summary>Celý prstenec: oblouk se stejným začátkem a koncem SVG nevykreslí, proto dvě poloviny.</summary>
    private static string FullRing(double cx, double cy, double ro, double ri) =>
        $"M{F(cx)} {F(cy - ro)}A{F(ro)} {F(ro)} 0 1 1 {F(cx)} {F(cy + ro)}A{F(ro)} {F(ro)} 0 1 1 {F(cx)} {F(cy - ro)}Z"
        + $"M{F(cx)} {F(cy - ri)}A{F(ri)} {F(ri)} 0 1 0 {F(cx)} {F(cy + ri)}A{F(ri)} {F(ri)} 0 1 0 {F(cx)} {F(cy - ri)}Z";
}
