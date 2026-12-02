using Budget.Core.Model;
using static Budget.Core.Tests.TestData;

namespace Budget.Core.Tests;

public class BudgetBookTests
{
    [Fact]
    public void Transakce_prevezme_typ_z_kategorie_a_zaokrouhli_castku()
    {
        var (book, food, _, salary) = Book();
        var expense = book.AddTransaction(D(2026, 5, 1), 99.999m, food.Id, "  oběd ");
        var income = book.AddTransaction(D(2026, 5, 1), 1000m, salary.Id, "");
        Assert.Equal(EntryKind.Expense, expense.Kind);
        Assert.Equal(100.00m, expense.Amount);
        Assert.Equal(-100m, expense.Signed);
        Assert.Equal("oběd", expense.Note);
        Assert.Equal(1000m, income.Signed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(2_000_000_000)]
    public void Neplatna_castka_se_odmitne(decimal amount)
    {
        var (book, food, _, _) = Book();
        Assert.Throws<BudgetValidationException>(() => book.AddTransaction(D(2026, 1, 1), amount, food.Id, ""));
        Assert.Empty(book.Transactions);
    }

    [Fact]
    public void Neexistujici_kategorie_se_odmitne()
    {
        var (book, _, _, _) = Book();
        Assert.Throws<BudgetValidationException>(() => book.AddTransaction(D(2026, 1, 1), 10m, Guid.NewGuid(), ""));
    }

    [Fact]
    public void Uprava_transakce_zmeni_typ_podle_nove_kategorie()
    {
        var (book, food, _, salary) = Book();
        var tx = book.AddTransaction(D(2026, 1, 1), 10m, food.Id, "");
        book.UpdateTransaction(tx with { CategoryId = salary.Id, Amount = 20m });
        var updated = Assert.Single(book.Transactions);
        Assert.Equal(EntryKind.Income, updated.Kind);
        Assert.Equal(20m, updated.Amount);
    }

    [Fact]
    public void Nazev_kategorie_je_unikatni_bez_ohledu_na_velikost_pismen()
    {
        var (book, _, _, _) = Book();
        Assert.Throws<BudgetValidationException>(() => book.AddCategory(" JÍDLO ", "#000", EntryKind.Expense));
        Assert.Throws<BudgetValidationException>(() => book.AddCategory("   ", "#000", EntryKind.Expense));
    }

    [Fact]
    public void Pouzitou_kategorii_nejde_smazat_nepouzitou_ano_i_s_rozpoctem()
    {
        var (book, food, housing, _) = Book();
        book.AddTransaction(D(2026, 1, 1), 10m, food.Id, "");
        book.SetBudget(housing.Id, 5000m);
        Assert.Throws<BudgetValidationException>(() => book.RemoveCategory(food.Id));
        book.RemoveCategory(housing.Id);
        Assert.Null(book.FindCategory(housing.Id));
        Assert.Empty(book.Budgets);
    }

    [Fact]
    public void Rozpocet_jen_pro_vydaje_prazdny_limit_ho_zrusi()
    {
        var (book, food, _, salary) = Book();
        Assert.Throws<BudgetValidationException>(() => book.SetBudget(salary.Id, 100m));
        Assert.Throws<BudgetValidationException>(() => book.SetBudget(food.Id, -1m));
        book.SetBudget(food.Id, 3000m);
        book.SetBudget(food.Id, 3500m);
        Assert.Equal(3500m, book.GetBudget(food.Id));
        Assert.Single(book.Budgets);
        book.SetBudget(food.Id, null);
        Assert.Null(book.GetBudget(food.Id));
    }

    [Fact]
    public void Opakovane_platby_se_zapisou_do_dneska_vcetne_konce_mesice()
    {
        var (book, _, housing, _) = Book();
        book.AddRecurring("Nájem", 14500m, housing.Id, D(2027, 1, 31), Frequency.Monthly);
        var created = book.MaterializeRecurring(D(2027, 4, 30));
        Assert.Equal(4, created);
        Assert.Equal([D(2027, 1, 31), D(2027, 2, 28), D(2027, 3, 31), D(2027, 4, 30)],
            book.Transactions.Select(t => t.Date).OrderBy(d => d));
        Assert.All(book.Transactions, t =>
        {
            Assert.Equal("Nájem", t.Note);
            Assert.Equal(EntryKind.Expense, t.Kind);
            Assert.NotNull(t.RecurringId);
        });
    }

    [Fact]
    public void Opakovane_zapsani_nic_nezdvoji_a_dalsi_den_prida_jen_nove()
    {
        var (book, _, _, salary) = Book();
        book.AddRecurring("Mzda", 40000m, salary.Id, D(2026, 1, 15), Frequency.Monthly);
        Assert.Equal(3, book.MaterializeRecurring(D(2026, 3, 20)));
        Assert.Equal(0, book.MaterializeRecurring(D(2026, 3, 20)));
        Assert.Equal(0, book.MaterializeRecurring(D(2026, 4, 14)));
        Assert.Equal(1, book.MaterializeRecurring(D(2026, 4, 15)));
        Assert.Equal(4, book.Transactions.Count);
    }

    [Fact]
    public void Smazana_vygenerovana_transakce_se_znovu_neobjevi()
    {
        var (book, food, _, _) = Book();
        book.AddRecurring("Bedýnka", 500m, food.Id, D(2026, 1, 1), Frequency.Weekly);
        book.MaterializeRecurring(D(2026, 1, 20));
        var first = book.Transactions.Single(t => t.Date == D(2026, 1, 8));
        book.RemoveTransaction(first.Id);
        book.MaterializeRecurring(D(2026, 1, 21));
        Assert.DoesNotContain(book.Transactions, t => t.Date == D(2026, 1, 8));
        Assert.Equal(2, book.Transactions.Count);
    }

    [Fact]
    public void Platba_s_budoucim_zacatkem_nebo_po_konci_nic_nevytvori()
    {
        var (book, food, _, _) = Book();
        book.AddRecurring("Budoucí", 10m, food.Id, D(2027, 1, 1), Frequency.Monthly);
        book.AddRecurring("Ukončená", 10m, food.Id, D(2026, 1, 1), Frequency.Monthly, end: D(2026, 2, 1));
        Assert.Equal(2, book.MaterializeRecurring(D(2026, 12, 2)));
        Assert.All(book.Transactions, t => Assert.Equal("Ukončená", t.Note));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("X", 0)]
    [InlineData("X", 53)]
    public void Neplatna_opakovana_platba_se_odmitne(string name, int interval)
    {
        var (book, food, _, _) = Book();
        Assert.Throws<BudgetValidationException>(() =>
            book.AddRecurring(name, 10m, food.Id, D(2026, 1, 1), Frequency.Monthly, interval));
        Assert.Throws<BudgetValidationException>(() =>
            book.AddRecurring("X", 10m, food.Id, D(2026, 2, 1), Frequency.Monthly, end: D(2026, 1, 1)));
    }

    [Fact]
    public void Nadchazejici_platby_v_mesici_jen_po_dnesku_a_nezapsane()
    {
        var (book, food, housing, _) = Book();
        book.AddRecurring("Nájem", 100m, housing.Id, D(2026, 1, 1), Frequency.Monthly);
        book.AddRecurring("Trh", 50m, food.Id, D(2026, 1, 3), Frequency.Weekly);
        var today = D(2026, 2, 10);
        book.MaterializeRecurring(today);

        var upcoming = book.UpcomingInMonth(new YearMonth(2026, 2), today).Select(u => u.Date).ToList();
        Assert.Equal([D(2026, 2, 14), D(2026, 2, 21), D(2026, 2, 28)], upcoming);

        // minulý měsíc už nic nečeká, příští celý
        Assert.Empty(book.UpcomingInMonth(new YearMonth(2026, 1), today));
        Assert.Equal(5, book.UpcomingInMonth(new YearMonth(2026, 3), today).Count());
    }
}
