using Budget.Core.Model;

namespace Budget.Core;

/// <summary>Ukázková data pro první spuštění – čtyři měsíce smyšlených plateb.</summary>
public static class DemoData
{
    public static readonly string[] Palette =
    [
        "#6366f1",
        "#f59e0b",
        "#10b981",
        "#ef4444",
        "#06b6d4",
        "#ec4899",
        "#84cc16",
        "#8b5cf6",
        "#f97316",
        "#14b8a6",
    ];

    public static BudgetData Create(DateOnly today, int seed = 2026)
    {
        var book = new BudgetBook(new BudgetData());
        var housing = book.AddCategory("Bydlení", "#6366f1", EntryKind.Expense);
        var food = book.AddCategory("Jídlo", "#f59e0b", EntryKind.Expense);
        var transport = book.AddCategory("Doprava", "#06b6d4", EntryKind.Expense);
        var fun = book.AddCategory("Zábava", "#ec4899", EntryKind.Expense);
        var health = book.AddCategory("Zdraví", "#10b981", EntryKind.Expense);
        var subscriptions = book.AddCategory("Předplatné", "#8b5cf6", EntryKind.Expense);
        var salary = book.AddCategory("Mzda", "#22c55e", EntryKind.Income);
        var extra = book.AddCategory("Ostatní příjmy", "#84cc16", EntryKind.Income);

        var start = YearMonth.From(today).AddMonths(-3).FirstDay;
        book.AddRecurring("Nájem", 14_500m, housing.Id, start, Frequency.Monthly);
        book.AddRecurring("Mzda", 42_000m, salary.Id, start.AddDays(14), Frequency.Monthly);
        // platba poslední den 31denního měsíce – ukazuje přechod přes kratší měsíce
        var longMonth = YearMonth.From(start);
        while (longMonth.DaysInMonth < 31)
        {
            longMonth = longMonth.AddMonths(-1);
        }

        book.AddRecurring("Streamovací služba", 299m, subscriptions.Id, longMonth.LastDay, Frequency.Monthly);
        book.AddRecurring("Posilovna", 890m, health.Id, start.AddDays(4), Frequency.Monthly);
        book.AddRecurring("Lítačka", 3_650m, transport.Id, new DateOnly(today.Year, 1, 10), Frequency.Yearly);
        book.MaterializeRecurring(today);

        var random = new Random(seed);
        for (var day = start; day <= today; day = day.AddDays(1))
        {
            if (random.NextDouble() < 0.55)
            {
                book.AddTransaction(day, Round(random.Next(90, 900)), food.Id, Pick(random, "Potraviny", "Oběd", "Pekárna", "Trh"));
            }

            if (random.NextDouble() < 0.12)
            {
                book.AddTransaction(day, Round(random.Next(150, 1600)), fun.Id, Pick(random, "Kino", "Koncert", "Knihy", "Hospoda"));
            }

            if (random.NextDouble() < 0.08)
            {
                book.AddTransaction(day, Round(random.Next(40, 700)), transport.Id, Pick(random, "Benzín", "Vlak", "Sdílené kolo"));
            }

            if (random.NextDouble() < 0.03)
            {
                book.AddTransaction(day, Round(random.Next(100, 900)), health.Id, "Lékárna");
            }
        }

        book.AddTransaction(YearMonth.From(today).AddMonths(-1).FirstDay.AddDays(20), 3_200m, extra.Id, "Prodej kola");

        book.SetBudget(food.Id, 7_000m);
        book.SetBudget(fun.Id, 2_500m);
        book.SetBudget(transport.Id, 1_500m);
        book.SetBudget(housing.Id, 15_000m);
        book.SetBudget(subscriptions.Id, 300m);
        return book.Data;
    }

    private static decimal Round(int value) => value - (value % 10) + 0.9m * (value % 2);

    private static string Pick(Random random, params string[] options) => options[random.Next(options.Length)];
}
