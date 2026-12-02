using Budget.Core.Model;
using Budget.Web.Services;

namespace Budget.Web.Tests;

public class FormatTests
{
    [Theory]
    [InlineData(1234.5, "1 234,50 Kč")]
    [InlineData(0, "0,00 Kč")]
    [InlineData(-15220, "−15 220,00 Kč")]
    [InlineData(1000000, "1 000 000,00 Kč")]
    public void Ceska_mena(decimal value, string expected) => Assert.Equal(expected, Format.Money(value).Plain());

    [Fact]
    public void Castka_se_znamenkem_podle_typu()
    {
        Assert.Equal("+42 000,00 Kč", Format.Signed(42000m, EntryKind.Income).Plain());
        Assert.Equal("−349,90 Kč", Format.Signed(349.9m, EntryKind.Expense).Plain());
        Assert.Equal("12 346 Kč", Format.MoneyRounded(12345.6m).Plain());
    }

    [Fact]
    public void Datum_a_mesice_cesky()
    {
        Assert.Equal("2. 12. 2026", Format.Date(new DateOnly(2026, 12, 2)));
        Assert.Equal("Prosinec 2026", Format.Month(new YearMonth(2026, 12)));
        Assert.Equal("Leden 2027", Format.Month(new YearMonth(2027, 1)));
        Assert.Equal("čvc", Format.MonthShort(new YearMonth(2026, 7)));
    }

    [Fact]
    public void Procenta_a_opakovani()
    {
        Assert.Equal("85 %", Format.Percent(0.85m).Plain());
        Assert.Equal("každý měsíc", Format.Frequency(Frequency.Monthly, 1));
        Assert.Equal("každé 2 týdny", Format.Frequency(Frequency.Weekly, 2));
    }
}
