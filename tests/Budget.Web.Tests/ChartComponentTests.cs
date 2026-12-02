using System.Globalization;
using Budget.Core;
using Budget.Core.Model;
using Budget.Web.Charts;
using Budget.Web.Components;

namespace Budget.Web.Tests;

public class ChartComponentTests : BunitContext
{
    [Fact]
    public void Prstencovy_graf_ma_vysec_a_polozku_legendy_pro_kazdou_kategorii()
    {
        var cut = Render<DonutChart>(p => p
            .Add(c => c.Slices, [new ChartSlice("Jídlo", 750m, "#f59e0b"), new ChartSlice("Zábava", 250m, "#ec4899")])
            .Add(c => c.Title, "Výdaje"));

        var paths = cut.FindAll("path.segment");
        Assert.Equal(2, paths.Count);
        Assert.Equal("#f59e0b", paths[0].GetAttribute("fill"));
        Assert.Equal("1 000 Kč", cut.Find(".donut-total").TextContent.Plain());
        var legend = cut.FindAll(".legend li");
        Assert.Equal(["Jídlo", "Zábava"], legend.Select(li => li.QuerySelector(".legend-name")!.TextContent));
        Assert.Equal("75 %", legend[0].QuerySelector(".legend-pct")!.TextContent.Plain());
        Assert.Equal("svg", cut.Find("[role=img]").TagName.ToLowerInvariant());
    }

    [Fact]
    public void Prstencovy_graf_bez_dat_ukaze_text()
    {
        var cut = Render<DonutChart>(p => p.Add(c => c.Slices, []).Add(c => c.EmptyText, "Nic tu není"));
        Assert.Empty(cut.FindAll("svg"));
        Assert.Equal("Nic tu není", cut.Find(".empty").TextContent);
    }

    [Fact]
    public void Sloupcovy_graf_vyska_odpovida_hodnote()
    {
        var cut = Render<BarChart>(p => p
            .Add(c => c.Groups, [new BarGroup("led", [40000m, 20000m]), new BarGroup("úno", [10000m, 0m])])
            .Add(c => c.SeriesNames, ["Příjmy", "Výdaje"]));

        var bars = cut.FindAll("rect.bar");
        Assert.Equal(4, bars.Count);
        double Height(int i) => double.Parse(bars[i].GetAttribute("height")!, CultureInfo.InvariantCulture);
        Assert.Equal(2.0, Height(0) / Height(1), 2);
        Assert.Equal(4.0, Height(0) / Height(2), 2);
        Assert.Equal(0, Height(3));
        Assert.Contains("led – Příjmy: 40 000,00 Kč", bars[0].TextContent.Plain());
        Assert.Equal(["0 Kč", "10 000 Kč", "20 000 Kč", "30 000 Kč", "40 000 Kč"],
            cut.FindAll(".axis-y").Select(t => t.TextContent.Plain()));
    }

    private static BudgetUsage Usage(decimal spent, decimal limit, decimal planned = 0) =>
        new(new Category(Guid.NewGuid(), "Jídlo", "#f59e0b", EntryKind.Expense), limit, spent, planned);

    [Fact]
    public void Prekroceny_rozpocet_je_cerveny_a_rika_o_kolik()
    {
        var cut = Render<BudgetProgress>(p => p.Add(c => c.Usage, Usage(5200m, 5000m)));
        var root = cut.Find(".budget");
        Assert.Contains("exceeded", root.ClassList);
        Assert.Equal("Překročeno o 200,00 Kč", cut.Find(".status").TextContent.Plain());
        Assert.Equal("104", cut.Find("[role=progressbar]").GetAttribute("aria-valuenow"));
        Assert.Equal("width:100%", cut.Find(".bar-fill").GetAttribute("style"));
    }

    [Fact]
    public void Blizko_limitu_je_upozorneni()
    {
        var cut = Render<BudgetProgress>(p => p.Add(c => c.Usage, Usage(4100m, 5000m)));
        Assert.Contains("warning", cut.Find(".budget").ClassList);
        Assert.Equal("Vyčerpáno 82 %, zbývá 900,00 Kč", cut.Find(".status").TextContent.Plain());
    }

    [Fact]
    public void Planovana_platba_ktera_rozpocet_prelije_je_zvyraznena()
    {
        var cut = Render<BudgetProgress>(p => p.Add(c => c.Usage, Usage(1000m, 5000m, planned: 4500m)));
        Assert.Contains("ok", cut.Find(".budget").ClassList);
        Assert.Contains("risk", cut.Find(".planned").ClassList);
        Assert.Equal("width:80%", cut.Find(".bar-planned").GetAttribute("style")!.Split(';')[1]);
    }
}
