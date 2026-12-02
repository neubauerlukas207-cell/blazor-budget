using Budget.Core;
using Budget.Core.Model;

namespace Budget.Core.Tests;

internal static class TestData
{
    public static DateOnly D(int year, int month, int day) => new(year, month, day);

    /// <summary>Kniha se základními kategoriemi: Jídlo, Bydlení (výdaje), Mzda (příjem).</summary>
    public static (BudgetBook Book, Category Food, Category Housing, Category Salary) Book()
    {
        var book = new BudgetBook(new BudgetData());
        var food = book.AddCategory("Jídlo", "#f59e0b", EntryKind.Expense);
        var housing = book.AddCategory("Bydlení", "#6366f1", EntryKind.Expense);
        var salary = book.AddCategory("Mzda", "#22c55e", EntryKind.Income);
        return (book, food, housing, salary);
    }

    public static RecurringPayment Monthly(DateOnly start, int interval = 1, DateOnly? end = null) =>
        new(Guid.NewGuid(), "Test", 100m, EntryKind.Expense, Guid.NewGuid(), start, Frequency.Monthly, interval, end);
}
