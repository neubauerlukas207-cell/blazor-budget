using Budget.Core.Csv;
using Budget.Core.Model;
using static Budget.Core.Tests.TestData;

namespace Budget.Core.Tests;

public class TransactionCsvTests
{
    [Fact]
    public void Export_pro_cesky_Excel()
    {
        var (book, food, _, salary) = Book();
        book.AddTransaction(D(2026, 1, 5), 123.4m, food.Id, "Oběd; s \"kolegy\"");
        book.AddTransaction(D(2026, 1, 15), 42000m, salary.Id, "Leden");

        var csv = TransactionCsv.Export(book);

        Assert.StartsWith("﻿", csv);
        var lines = csv.TrimStart('﻿').Split("\r\n");
        Assert.Equal("Datum;Typ;Kategorie;Částka;Poznámka", lines[0]);
        Assert.Equal("05.01.2026;Výdaj;Jídlo;-123,40;\"Oběd; s \"\"kolegy\"\"\"", lines[1]);
        Assert.Equal("15.01.2026;Příjem;Mzda;42000,00;Leden", lines[2]);
    }

    [Fact]
    public void Export_a_import_zpet_da_stejne_transakce()
    {
        var source = new BudgetBook(DemoData.Create(D(2026, 12, 2)));
        var csv = TransactionCsv.Export(source);

        var target = new BudgetBook(new BudgetData());
        var result = TransactionCsv.Import(csv, target);
        Assert.Empty(result.Errors);
        TransactionCsv.Apply(result, target, _ => "#000");

        static object Key(BudgetBook b, Transaction t) => (t.Date, t.Amount, t.Kind, b.FindCategory(t.CategoryId)!.Name, t.Note);
        Assert.Equal(
            source.Transactions.Select(t => Key(source, t)).OrderBy(k => k.ToString()),
            target.Transactions.Select(t => Key(target, t)).OrderBy(k => k.ToString()));
    }

    [Fact]
    public void Import_s_anglickou_hlavickou_carkou_a_ISO_daty()
    {
        var (book, _, _, _) = Book();
        const string csv = "date,amount,category,note\n2026-03-01,-250.50,jídlo,\"Trh, zelenina\"\n2026-03-02,1500,Bonus,\n";
        var result = TransactionCsv.Import(csv, book);
        Assert.Empty(result.Errors);
        Assert.Equal(2, result.Transactions.Count);
        var first = result.Transactions[0];
        Assert.Equal((D(2026, 3, 1), 250.50m, EntryKind.Expense, "jídlo", "Trh, zelenina"),
            (first.Date, first.Amount, first.Kind, first.Category, first.Note));
        Assert.Equal(EntryKind.Income, result.Transactions[1].Kind);
        Assert.Equal(["Bonus"], result.NewCategories);
    }

    [Theory]
    [InlineData("1 234,50", 1234.50)]
    [InlineData("1 234,50 Kč", 1234.50)]
    [InlineData("1234.50", 1234.50)]
    [InlineData("1.234,50", 1234.50)]
    [InlineData("1,234.50", 1234.50)]
    [InlineData("-250 Kč", -250)]
    [InlineData("−99,9", -99.9)]
    [InlineData("+42 000", 42000)]
    [InlineData("12'500", 12500)]
    [InlineData("150,-", 150)]
    public void Castky_v_ruznych_zapisech(string text, double expected)
    {
        Assert.True(TransactionCsv.TryParseAmount(text, out var amount));
        Assert.Equal((decimal)expected, amount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12abc")]
    [InlineData("1.2.3")]
    [InlineData("--5")]
    public void Neplatne_castky(string text) => Assert.False(TransactionCsv.TryParseAmount(text, out _));

    [Fact]
    public void Chybne_radky_se_preskoci_s_cislem_radku()
    {
        var (book, _, _, _) = Book();
        const string csv =
            "Datum;Typ;Kategorie;Částka;Poznámka\n" +
            "01.02.2026;Výdaj;Jídlo;-100;\"poznámka\nna dva řádky\"\n" +
            "31.02.2026;Výdaj;Jídlo;-100;neexistující den\n" +
            "02.02.2026;Výdaj;Jídlo;sto;\n" +
            "03.02.2026;Převod;Jídlo;-5;\n" +
            "04.02.2026;Příjem;Jídlo;50;příjem do výdajové kategorie\n" +
            "05.02.2026;Výdaj;Jídlo;0;\n" +
            "06.02.2026;;;-80;bez kategorie\n";

        var result = TransactionCsv.Import(csv, book);

        Assert.Equal([4, 5, 6, 7, 8], result.Errors.Select(e => e.Line));
        Assert.Contains("datum", result.Errors[0].Message);
        Assert.Contains("částka", result.Errors[1].Message);
        Assert.Contains("typ", result.Errors[2].Message);
        Assert.Contains("výdajová", result.Errors[3].Message);
        Assert.Equal(2, result.Transactions.Count);
        Assert.Equal("Ostatní", result.Transactions[1].Category);
        Assert.Equal(EntryKind.Expense, result.Transactions[1].Kind);
    }

    [Fact]
    public void Nova_kategorie_se_zalozi_jednou_a_druhy_typ_do_ni_nesmi()
    {
        var (book, _, _, _) = Book();
        const string csv = "Datum;Kategorie;Částka\n1.1.2026;Dárky;-500\n2.1.2026;DÁRKY;-300\n3.1.2026;dárky;200\n";
        var result = TransactionCsv.Import(csv, book);
        Assert.Equal(["Dárky"], result.NewCategories);
        Assert.Equal(2, result.Transactions.Count);
        Assert.Equal(4, Assert.Single(result.Errors).Line);

        TransactionCsv.Apply(result, book, kind => kind == EntryKind.Expense ? "#f00" : "#0f0");
        var gifts = book.FindCategory("dárky");
        Assert.NotNull(gifts);
        Assert.Equal("#f00", gifts.Color);
        Assert.Equal(800m, book.Transactions.Where(t => t.CategoryId == gifts.Id).Sum(t => t.Amount));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Kategorie;Poznámka\nJídlo;x")]
    [InlineData("Datum;Částka\n\"neukončené")]
    public void Soubor_bez_dat_nebo_hlavicky_vrati_chybu(string csv)
    {
        var (book, _, _, _) = Book();
        var result = TransactionCsv.Import(csv, book);
        Assert.Empty(result.Transactions);
        Assert.Single(result.Errors);
    }
}
