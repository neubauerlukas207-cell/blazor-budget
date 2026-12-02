using System.Globalization;
using System.Text.RegularExpressions;
using Budget.Web.Charts;

namespace Budget.Web.Tests;

public partial class ChartGeometryTests
{
    [GeneratedRegex(@"-?\d+(?:\.\d+)?")]
    private static partial Regex NumberRegex();

    [Fact]
    public void Vysece_maji_podily_podle_hodnot_a_vynechaji_nulove()
    {
        var segments = ChartGeometry.Donut(
            [new("A", 300m, "#f00"), new("nula", 0m, "#0f0"), new("B", 100m, "#00f"), new("záporná", -50m, "#000")],
            100, 100, 90, 50);
        Assert.Equal(["A", "B"], segments.Select(s => s.Slice.Label));
        Assert.Equal(0.75, segments[0].Fraction, 9);
        Assert.Equal(0.25, segments[1].Fraction, 9);
    }

    [Fact]
    public void Vysec_pres_polovinu_kruhu_ma_priznak_velkeho_oblouku()
    {
        var segments = ChartGeometry.Donut([new("velká", 3m, "#f00"), new("malá", 1m, "#00f")], 100, 100, 90, 50);
        Assert.Contains("A90 90 0 1 1", segments[0].Path);
        Assert.Contains("A90 90 0 0 1", segments[1].Path);
    }

    [Fact]
    public void Prvni_vysec_zacina_nahore_a_druha_navazuje()
    {
        var segments = ChartGeometry.Donut([new("a", 1m, "#f00"), new("b", 1m, "#00f")], 100, 100, 90, 50);
        Assert.StartsWith("M100 10A", segments[0].Path); // vrchol kruhu
        Assert.StartsWith("M100 190A", segments[1].Path); // polovina = spodek
    }

    [Fact]
    public void Jedina_kategorie_nakresli_cely_prstenec()
    {
        // oblouk se stejným začátkem a koncem by SVG vůbec nevykreslilo
        var segment = Assert.Single(ChartGeometry.Donut([new("vše", 42m, "#f00")], 100, 100, 90, 50));
        Assert.Equal(1.0, segment.Fraction);
        Assert.Equal(4, segment.Path.Split('A').Length - 1);
        Assert.DoesNotContain("NaN", segment.Path);
    }

    [Fact]
    public void Bez_dat_zadne_vysece() =>
        Assert.Empty(ChartGeometry.Donut([new("nula", 0m, "#f00")], 100, 100, 90, 50));

    [Fact]
    public void Cisla_v_SVG_maji_desetinnou_tecku_i_v_ceske_kulture()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("cs-CZ");
        try
        {
            var path = ChartGeometry.Donut([new("a", 1m, "#f00"), new("b", 2m, "#00f")], 100.5, 100.25, 90.3, 50.7)[0].Path;
            Assert.DoesNotContain(",", path);
            Assert.Contains(".", path);
            Assert.All(NumberRegex().Matches(path), m => double.Parse(m.Value, CultureInfo.InvariantCulture));
            Assert.Equal("12.5", ChartGeometry.F(12.5));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData(37, new double[] { 0, 10, 20, 30, 40 })]
    [InlineData(1234, new double[] { 0, 500, 1000, 1500 })]
    [InlineData(999, new double[] { 0, 250, 500, 750, 1000 })]
    [InlineData(40000, new double[] { 0, 10000, 20000, 30000, 40000 })]
    [InlineData(0.7, new double[] { 0, 0.2, 0.4, 0.6, 0.8 })]
    [InlineData(0, new double[] { 0, 1 })]
    [InlineData(-5, new double[] { 0, 1 })]
    public void Hezke_hodnoty_osy(double max, double[] expected) =>
        Assert.Equal(expected, ChartGeometry.NiceTicks(max, 4));
}
