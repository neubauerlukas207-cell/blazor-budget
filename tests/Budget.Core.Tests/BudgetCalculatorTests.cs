using Budget.Core.Model;
using static Budget.Core.Tests.TestData;

namespace Budget.Core.Tests;

public class BudgetCalculatorTests
{
    [Theory]
    [InlineData(0, 1000, BudgetStatus.Ok)]
    [InlineData(799.99, 1000, BudgetStatus.Ok)]
    [InlineData(800, 1000, BudgetStatus.Warning)]
    [InlineData(1000, 1000, BudgetStatus.Warning)]
    [InlineData(1000.01, 1000, BudgetStatus.Exceeded)]
    [InlineData(1, 0, BudgetStatus.Exceeded)]
    public void Stav_rozpoctu_podle_hranic(decimal spent, decimal limit, BudgetStatus expected) =>
        Assert.Equal(expected, BudgetCalculator.StatusOf(spent, limit));

    [Fact]
    public void Cerpani_pocita_jen_vydaje_v_danem_mesici()
    {
        var (book, food, housing, salary) = Book();
        book.SetBudget(food.Id, 1000m);
        book.SetBudget(housing.Id, 10000m);
        book.AddTransaction(D(2026, 3, 1), 600m, food.Id, "");
        book.AddTransaction(D(2026, 3, 31), 500m, food.Id, "");
        book.AddTransaction(D(2026, 2, 28), 999m, food.Id, "jiný měsíc");
        book.AddTransaction(D(2026, 4, 1), 999m, food.Id, "jiný měsíc");
        book.AddTransaction(D(2026, 3, 15), 50000m, salary.Id, "příjem se nepočítá");
        book.AddTransaction(D(2026, 3, 2), 2000m, housing.Id, "");

        var usage = BudgetCalculator.Evaluate(book, new YearMonth(2026, 3), D(2026, 3, 31));

        Assert.Equal(2, usage.Count);
        var foodUsage = usage[0]; // nejvíc vyčerpaný je první
        Assert.Equal("Jídlo", foodUsage.Category.Name);
        Assert.Equal(1100m, foodUsage.Spent);
        Assert.Equal(-100m, foodUsage.Remaining);
        Assert.Equal(1.1m, foodUsage.Ratio);
        Assert.Equal(BudgetStatus.Exceeded, foodUsage.Status);
        Assert.Equal(BudgetStatus.Ok, usage[1].Status);
    }

    [Fact]
    public void Planovane_platby_varuji_pred_budoucim_prekrocenim()
    {
        var (book, _, housing, _) = Book();
        book.SetBudget(housing.Id, 15000m);
        book.AddRecurring("Nájem", 14000m, housing.Id, D(2026, 1, 20), Frequency.Monthly);
        book.AddTransaction(D(2026, 3, 5), 1500m, housing.Id, "opravy");
        var today = D(2026, 3, 10);
        book.MaterializeRecurring(today);

        var usage = Assert.Single(BudgetCalculator.Evaluate(book, new YearMonth(2026, 3), today));
        Assert.Equal(1500m, usage.Spent);
        Assert.Equal(14000m, usage.Planned);
        Assert.Equal(BudgetStatus.Ok, usage.Status);
        Assert.Equal(BudgetStatus.Exceeded, usage.ProjectedStatus);
    }

    [Fact]
    public void Souhrn_a_historie_pres_konec_roku()
    {
        var (book, food, _, salary) = Book();
        book.AddTransaction(D(2026, 12, 5), 300m, food.Id, "");
        book.AddTransaction(D(2027, 1, 5), 200m, food.Id, "");
        book.AddTransaction(D(2027, 1, 15), 1000m, salary.Id, "");

        var history = BudgetCalculator.History(book, new YearMonth(2027, 1), 3);
        Assert.Equal([new YearMonth(2026, 11), new YearMonth(2026, 12), new YearMonth(2027, 1)], history.Select(h => h.Month));
        Assert.Equal([0m, 300m, 200m], history.Select(h => h.Expense));
        Assert.Equal(800m, history[2].Balance);
    }

    [Fact]
    public void Soucty_podle_kategorii_sestupne()
    {
        var (book, food, housing, salary) = Book();
        book.AddTransaction(D(2026, 5, 1), 100m, food.Id, "");
        book.AddTransaction(D(2026, 5, 2), 150m, food.Id, "");
        book.AddTransaction(D(2026, 5, 3), 900m, housing.Id, "");
        book.AddTransaction(D(2026, 5, 3), 5000m, salary.Id, "");

        var totals = BudgetCalculator.ByCategory(book, new YearMonth(2026, 5), EntryKind.Expense);
        Assert.Equal(["Bydlení", "Jídlo"], totals.Select(t => t.Category.Name));
        Assert.Equal([900m, 250m], totals.Select(t => t.Total));
    }

    [Fact]
    public void YearMonth_aritmetika()
    {
        var m = new YearMonth(2026, 12);
        Assert.Equal(new YearMonth(2027, 1), m.AddMonths(1));
        Assert.Equal(new YearMonth(2025, 12), m.AddMonths(-12));
        Assert.Equal(new YearMonth(2026, 1), m.AddMonths(-11));
        Assert.Equal(D(2026, 12, 31), m.LastDay);
        Assert.Equal(29, new YearMonth(2028, 2).DaysInMonth);
        Assert.True(new YearMonth(2026, 2) < new YearMonth(2026, 10));
        Assert.Equal("2026-02", new YearMonth(2026, 2).ToString());
    }
}
