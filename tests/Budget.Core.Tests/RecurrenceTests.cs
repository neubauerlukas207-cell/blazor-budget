using Budget.Core.Model;
using static Budget.Core.Tests.TestData;

namespace Budget.Core.Tests;

public class RecurrenceTests
{
    [Fact]
    public void Platba_31_pripadne_na_konec_kratsiho_mesice_a_pak_zase_na_31()
    {
        var payment = Monthly(D(2027, 1, 31));
        var dates = Recurrence.Between(payment, D(2027, 1, 1), D(2027, 7, 31)).ToList();
        Assert.Equal(
            [D(2027, 1, 31), D(2027, 2, 28), D(2027, 3, 31), D(2027, 4, 30), D(2027, 5, 31), D(2027, 6, 30), D(2027, 7, 31)],
            dates);
    }

    [Fact]
    public void Prestupny_unor_ma_29_dni()
    {
        var payment = Monthly(D(2028, 1, 30));
        Assert.Equal(D(2028, 2, 29), Recurrence.Nth(payment, 1));
        Assert.Equal(D(2028, 3, 30), Recurrence.Nth(payment, 2));
    }

    [Fact]
    public void Termin_se_neposouva_ani_po_mnoha_kratkych_mesicich()
    {
        // naivní „přičti měsíc k minulému termínu“ by po únoru zůstalo na 28.
        var payment = Monthly(D(2026, 1, 31));
        Assert.Equal(D(2036, 12, 31), Recurrence.Nth(payment, 131));
    }

    [Fact]
    public void Prechod_pres_konec_roku()
    {
        var payment = Monthly(D(2026, 11, 30));
        Assert.Equal([D(2026, 11, 30), D(2026, 12, 30), D(2027, 1, 30), D(2027, 2, 28)],
            Recurrence.Between(payment, D(2026, 11, 1), D(2027, 2, 28)).ToList());
    }

    [Fact]
    public void Interval_dva_mesice()
    {
        var payment = Monthly(D(2026, 1, 31), interval: 2);
        Assert.Equal([D(2026, 1, 31), D(2026, 3, 31), D(2026, 5, 31), D(2026, 7, 31)],
            Recurrence.Between(payment, D(2026, 1, 1), D(2026, 8, 31)).ToList());
    }

    [Fact]
    public void Tydenni_platba_po_sedmi_dnech()
    {
        var payment = Monthly(D(2026, 12, 28)) with { Frequency = Frequency.Weekly };
        Assert.Equal([D(2026, 12, 28), D(2027, 1, 4), D(2027, 1, 11)],
            Recurrence.Between(payment, D(2026, 12, 1), D(2027, 1, 12)).ToList());
    }

    [Fact]
    public void Rocni_platba_29_unora_v_neprestupnem_roce_28_unora()
    {
        var payment = Monthly(D(2028, 2, 29)) with { Frequency = Frequency.Yearly };
        Assert.Equal([D(2028, 2, 29), D(2029, 2, 28), D(2030, 2, 28), D(2031, 2, 28), D(2032, 2, 29)],
            Recurrence.Between(payment, D(2028, 1, 1), D(2032, 12, 31)).ToList());
    }

    [Fact]
    public void Konec_platby_omezi_terminy_vcetne_dne_konce()
    {
        var payment = Monthly(D(2026, 1, 15), end: D(2026, 4, 15));
        Assert.Equal([D(2026, 2, 15), D(2026, 3, 15), D(2026, 4, 15)],
            Recurrence.Between(payment, D(2026, 2, 1), D(2026, 12, 31)).ToList());
    }

    [Fact]
    public void Interval_pred_zacatkem_nebo_obraceny_je_prazdny()
    {
        var payment = Monthly(D(2026, 6, 1));
        Assert.Empty(Recurrence.Between(payment, D(2026, 1, 1), D(2026, 5, 31)));
        Assert.Empty(Recurrence.Between(payment, D(2026, 9, 1), D(2026, 8, 1)));
    }

    [Fact]
    public void Vzdaleny_interval_najde_spravne_terminy_bez_prochazeni_od_zacatku()
    {
        var payment = Monthly(D(1990, 3, 31));
        var dates = Recurrence.Between(payment, D(2026, 2, 1), D(2026, 4, 30)).ToList();
        Assert.Equal([D(2026, 2, 28), D(2026, 3, 31), D(2026, 4, 30)], dates);
    }

    [Theory]
    [InlineData(2026, 1, 1)]
    [InlineData(2026, 2, 28)]
    [InlineData(2026, 3, 31)]
    [InlineData(2027, 12, 31)]
    public void Between_odpovida_vyctu_vsech_terminu(int y, int m, int d)
    {
        // porovnání rychlé cesty s hrubou silou
        var payment = Monthly(D(2025, 1, 31)) with { Interval = 3 };
        var from = D(y, m, d);
        var to = from.AddDays(400);
        var expected = Enumerable.Range(0, 200).Select(n => Recurrence.Nth(payment, n)).Where(x => x >= from && x <= to);
        Assert.Equal(expected, Recurrence.Between(payment, from, to));
    }

    [Fact]
    public void Dalsi_termin_po_konci_platby_neni()
    {
        var payment = Monthly(D(2026, 1, 10), end: D(2026, 3, 10));
        Assert.Equal(D(2026, 3, 10), Recurrence.NextOnOrAfter(payment, D(2026, 2, 11)));
        Assert.Null(Recurrence.NextOnOrAfter(payment, D(2026, 3, 11)));
    }

    [Theory]
    [InlineData(2026, 3, 31, -1, 2026, 2, 28)]
    [InlineData(2026, 1, 15, -1, 2025, 12, 15)]
    [InlineData(2024, 2, 29, 12, 2025, 2, 28)]
    [InlineData(2026, 12, 31, 2, 2027, 2, 28)]
    public void Pricteni_mesicu_s_orezanim_dne(int y, int m, int d, int months, int ey, int em, int ed) =>
        Assert.Equal(D(ey, em, ed), Recurrence.AddMonthsClamped(D(y, m, d), months));
}
