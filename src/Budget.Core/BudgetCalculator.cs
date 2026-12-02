using Budget.Core.Model;

namespace Budget.Core;

public enum BudgetStatus
{
    Ok,
    Warning,
    Exceeded,
}

/// <summary>Čerpání rozpočtu jedné kategorie v měsíci.</summary>
public sealed record BudgetUsage(Category Category, decimal Limit, decimal Spent, decimal Planned)
{
    public decimal Remaining => Limit - Spent;

    /// <summary>Podíl utracené částky z limitu (1 = 100 %).</summary>
    public decimal Ratio => Limit == 0 ? (Spent > 0 ? decimal.MaxValue : 0) : Spent / Limit;

    public BudgetStatus Status => BudgetCalculator.StatusOf(Spent, Limit);

    /// <summary>Stav po zaplacení plateb, které v měsíci ještě přijdou.</summary>
    public BudgetStatus ProjectedStatus => BudgetCalculator.StatusOf(Spent + Planned, Limit);
}

public sealed record MonthSummary(YearMonth Month, decimal Income, decimal Expense)
{
    public decimal Balance => Income - Expense;
}

public sealed record CategoryTotal(Category Category, decimal Total);

/// <summary>Souhrny a vyhodnocení rozpočtů – čisté funkce nad daty.</summary>
public static class BudgetCalculator
{
    /// <summary>Od kolika procent limitu se ukáže upozornění.</summary>
    public const decimal WarningThreshold = 0.8m;

    public static BudgetStatus StatusOf(decimal spent, decimal limit)
    {
        if (spent > limit)
        {
            return BudgetStatus.Exceeded;
        }

        return limit > 0 && spent >= limit * WarningThreshold ? BudgetStatus.Warning : BudgetStatus.Ok;
    }

    /// <summary>Čerpání všech nastavených rozpočtů v měsíci, nejvíc vyčerpané první.</summary>
    public static IReadOnlyList<BudgetUsage> Evaluate(BudgetBook book, YearMonth month, DateOnly today)
    {
        var spent = book.InMonth(month)
            .Where(t => t.Kind == EntryKind.Expense)
            .GroupBy(t => t.CategoryId)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));
        var planned = book.UpcomingInMonth(month, today)
            .Where(u => u.Payment.Kind == EntryKind.Expense)
            .GroupBy(u => u.Payment.CategoryId)
            .ToDictionary(g => g.Key, g => g.Sum(u => u.Payment.Amount));

        return book.Budgets
            .Select(b => (Budget: b, Category: book.FindCategory(b.CategoryId)))
            .Where(x => x.Category is not null)
            .Select(x => new BudgetUsage(
                x.Category!,
                x.Budget.Limit,
                spent.GetValueOrDefault(x.Budget.CategoryId),
                planned.GetValueOrDefault(x.Budget.CategoryId)))
            .OrderByDescending(u => u.Ratio)
            .ThenBy(u => u.Category.Name, StringComparer.CurrentCulture)
            .ToList();
    }

    public static MonthSummary Summarize(BudgetBook book, YearMonth month)
    {
        decimal income = 0, expense = 0;
        foreach (var t in book.InMonth(month))
        {
            if (t.Kind == EntryKind.Income)
            {
                income += t.Amount;
            }
            else
            {
                expense += t.Amount;
            }
        }

        return new MonthSummary(month, income, expense);
    }

    /// <summary>Souhrny za <paramref name="count"/> měsíců končících měsícem <paramref name="last"/>, od nejstaršího.</summary>
    public static IReadOnlyList<MonthSummary> History(BudgetBook book, YearMonth last, int count) =>
        Enumerable.Range(0, count).Select(i => Summarize(book, last.AddMonths(i - count + 1))).ToList();

    /// <summary>Součty podle kategorií pro daný typ, sestupně.</summary>
    public static IReadOnlyList<CategoryTotal> ByCategory(BudgetBook book, YearMonth month, EntryKind kind) =>
        book.InMonth(month)
            .Where(t => t.Kind == kind)
            .GroupBy(t => t.CategoryId)
            .Select(g => (Category: book.FindCategory(g.Key), Total: g.Sum(t => t.Amount)))
            .Where(x => x.Category is not null)
            .Select(x => new CategoryTotal(x.Category!, x.Total))
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.Category.Name, StringComparer.CurrentCulture)
            .ToList();
}
