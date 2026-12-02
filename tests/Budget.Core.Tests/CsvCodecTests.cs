using Budget.Core.Csv;

namespace Budget.Core.Tests;

public class CsvCodecTests
{
    private static string[][] Fields(string text, char? sep = null) =>
        CsvCodec.Parse(text, sep).Select(r => r.Fields.ToArray()).ToArray();

    [Fact]
    public void Jednoduche_radky_se_strednikem()
    {
        Assert.Equal([["a", "b", "c"], ["1", "2", "3"]], Fields("a;b;c\n1;2;3\n"));
    }

    [Fact]
    public void Oddelovac_a_konec_radku_uvnitr_uvozovek()
    {
        var rows = Fields("Datum;Poznámka\n1.1.2026;\"oběd; s kolegy\nna dva řádky\"\n");
        Assert.Equal("oběd; s kolegy\nna dva řádky", rows[1][1]);
    }

    [Fact]
    public void Zdvojene_uvozovky_jsou_jedna_uvozovka()
    {
        Assert.Equal("řekl \"ahoj\"", Fields("\"řekl \"\"ahoj\"\"\"")[0][0]);
        Assert.Equal("\"", Fields("\"\"\"\"")[0][0]);
    }

    [Fact]
    public void Prazdna_pole_a_prazdne_pole_v_uvozovkach()
    {
        Assert.Equal([["", "", ""]], Fields(";;"));
        Assert.Equal([["a", "", "b"]], Fields("a;\"\";b"));
    }

    [Fact]
    public void Cislo_radku_zaznamu_pocita_i_viceradkova_pole()
    {
        var records = CsvCodec.Parse("h1;h2\n\"a\nb\nc\";x\n\nposlední;y");
        Assert.Equal([1, 2, 6], records.Select(r => r.Line));
    }

    [Theory]
    [InlineData("a;b\r\nc;d\r\n")]
    [InlineData("a;b\rc;d")]
    [InlineData("﻿a;b\nc;d")]
    [InlineData("a;b\n\n\nc;d\n\n")]
    public void Konce_radku_BOM_a_prazdne_radky(string text)
    {
        Assert.Equal([["a", "b"], ["c", "d"]], Fields(text));
    }

    [Fact]
    public void Mezery_kolem_neuvozovanych_poli_se_orizou_v_uvozovkach_zustanou()
    {
        Assert.Equal([["a", " b "]], Fields("  a  ; \" b \" "));
    }

    [Fact]
    public void Neukoncene_uvozovky_hlasi_radek_kde_zacaly()
    {
        var e = Assert.Throws<CsvFormatException>(() => CsvCodec.Parse("a;b\nc;\"neukončené\nřádky"));
        Assert.Equal(2, e.Line);
    }

    [Fact]
    public void Text_za_uzaviraci_uvozovkou_je_chyba()
    {
        Assert.Throws<CsvFormatException>(() => CsvCodec.Parse("\"abc\"def;x"));
    }

    [Theory]
    [InlineData("a;b;c\n1,5;2,5;3", ';')]
    [InlineData("a,b,c\n1;2;3", ',')]
    [InlineData("\"a,b\";c;d", ';')]
    [InlineData("a\tb\tc", '\t')]
    public void Detekce_oddelovace(string text, char expected) =>
        Assert.Equal(expected, CsvCodec.DetectSeparator(text));

    [Theory]
    [InlineData("prosté", "prosté")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("řekl \"x\"", "\"řekl \"\"x\"\"\"")]
    [InlineData("dva\nřádky", "\"dva\nřádky\"")]
    [InlineData(" mezera", "\" mezera\"")]
    [InlineData("", "")]
    public void Escapovani_poli(string value, string expected) =>
        Assert.Equal(expected, CsvCodec.Escape(value));

    [Fact]
    public void Zapis_a_cteni_nahodnych_dat_je_beze_ztraty()
    {
        var random = new Random(42);
        const string alphabet = "ab ;\",\n\r\t0čř\"\"";
        for (var round = 0; round < 300; round++)
        {
            var rows = Enumerable.Range(0, random.Next(1, 5)).Select(_ =>
                (IReadOnlyList<string>)Enumerable.Range(0, 3).Select(_ =>
                    new string(Enumerable.Range(0, random.Next(0, 8)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray())
                ).ToArray()).ToList();
            // všechny řádky mají tři pole, takže žádný není „prázdný řádek“, který čtení přeskakuje
            var text = CsvCodec.Write(rows, ';');
            var parsed = CsvCodec.Parse(text, ';').Select(r => r.Fields).ToList();
            Assert.Equal(rows.Count, parsed.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                Assert.Equal(rows[i], parsed[i]);
            }
        }
    }
}
