using Budget.Core.Model;

namespace Budget.Core;

/// <summary>Chyba vstupu, kterou má uživatel vidět (neplatná částka, duplicitní název…).</summary>
public sealed class BudgetValidationException(string message) : Exception(message);

/// <summary>
/// Operace nad daty rozpočtu s validací. Všechny změny jdou přes tuto třídu,
/// takže data v úložišti jsou vždy konzistentní (existující kategorie, kladné částky).
/// </summary>
public sealed class BudgetBook(BudgetData data)
{
    public BudgetData Data { get; } = data;

    public IReadOnlyList<Category> Categories => Data.Categories;

    public IReadOnlyList<Transaction> Transactions => Data.Transactions;

    public IReadOnlyList<MonthlyBudget> Budgets => Data.Budgets;

    public IReadOnlyList<RecurringPayment> Recurring => Data.Recurring;

    public Category? FindCategory(Guid id) => Data.Categories.Find(c => c.Id == id);

    public Category? FindCategory(string name) =>
        Data.Categories.Find(c => string.Equals(c.Name.Trim(), name.Trim(), StringComparison.CurrentCultureIgnoreCase));

    // --- kategorie --------------------------------------------------------------

    public Category AddCategory(string name, string color, EntryKind kind)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            throw new BudgetValidationException("Kategorie musí mít název.");
        }

        if (FindCategory(name) is not null)
        {
            throw new BudgetValidationException($"Kategorie „{name}“ už existuje.");
        }

        var category = new Category(Guid.NewGuid(), name, color, kind);
        Data.Categories.Add(category);
        return category;
    }

    public bool IsCategoryUsed(Guid id) =>
        Data.Transactions.Exists(t => t.CategoryId == id) || Data.Recurring.Exists(r => r.CategoryId == id);

    public void RemoveCategory(Guid id)
    {
        if (IsCategoryUsed(id))
        {
            throw new BudgetValidationException("Kategorii používají transakce nebo opakované platby.");
        }

        Data.Categories.RemoveAll(c => c.Id == id);
        Data.Budgets.RemoveAll(b => b.CategoryId == id);
    }

    // --- transakce --------------------------------------------------------------

    public Transaction AddTransaction(DateOnly date, decimal amount, Guid categoryId, string note, Guid? recurringId = null)
    {
        var category = RequireCategory(categoryId);
        ValidateAmount(amount);
        var tx = new Transaction(Guid.NewGuid(), date, decimal.Round(amount, 2), category.Kind, categoryId, note.Trim(), recurringId);
        Data.Transactions.Add(tx);
        return tx;
    }

    public void UpdateTransaction(Transaction updated)
    {
        var index = Data.Transactions.FindIndex(t => t.Id == updated.Id);
        if (index < 0)
        {
            throw new BudgetValidationException("Transakce neexistuje.");
        }

        var category = RequireCategory(updated.CategoryId);
        ValidateAmount(updated.Amount);
        Data.Transactions[index] = updated with
        {
            Amount = decimal.Round(updated.Amount, 2),
            Kind = category.Kind,
            Note = updated.Note.Trim(),
        };
    }

    public bool RemoveTransaction(Guid id) => Data.Transactions.RemoveAll(t => t.Id == id) > 0;

    // --- rozpočty ---------------------------------------------------------------

    /// <summary>Nastaví měsíční limit; nulový nebo prázdný limit rozpočet zruší.</summary>
    public void SetBudget(Guid categoryId, decimal? limit)
    {
        var category = RequireCategory(categoryId);
        if (category.Kind != EntryKind.Expense)
        {
            throw new BudgetValidationException("Rozpočet jde nastavit jen pro výdajovou kategorii.");
        }

        Data.Budgets.RemoveAll(b => b.CategoryId == categoryId);
        if (limit is > 0)
        {
            Data.Budgets.Add(new MonthlyBudget(categoryId, decimal.Round(limit.Value, 2)));
        }
        else if (limit < 0)
        {
            throw new BudgetValidationException("Limit nemůže být záporný.");
        }
    }

    public decimal? GetBudget(Guid categoryId) => Data.Budgets.Find(b => b.CategoryId == categoryId)?.Limit;

    // --- opakované platby -------------------------------------------------------

    public RecurringPayment AddRecurring(
        string name, decimal amount, Guid categoryId, DateOnly start, Frequency frequency, int interval = 1, DateOnly? end = null)
    {
        var category = RequireCategory(categoryId);
        ValidateAmount(amount);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BudgetValidationException("Opakovaná platba musí mít název.");
        }

        if (interval is < 1 or > 52)
        {
            throw new BudgetValidationException("Interval musí být 1–52.");
        }

        if (end < start)
        {
            throw new BudgetValidationException("Konec nemůže být před začátkem.");
        }

        var payment = new RecurringPayment(
            Guid.NewGuid(), name.Trim(), decimal.Round(amount, 2), category.Kind, categoryId, start, frequency, interval, end);
        Data.Recurring.Add(payment);
        return payment;
    }

    /// <summary>Smaže předpis; už vytvořené transakce zůstanou.</summary>
    public bool RemoveRecurring(Guid id) => Data.Recurring.RemoveAll(r => r.Id == id) > 0;

    /// <summary>
    /// Vytvoří transakce za všechny termíny opakovaných plateb do <paramref name="today"/> včetně,
    /// které ještě vytvořené nebyly. Opakované volání nic nezdvojí.
    /// </summary>
    public int MaterializeRecurring(DateOnly today)
    {
        var created = 0;
        for (var i = 0; i < Data.Recurring.Count; i++)
        {
            var payment = Data.Recurring[i];
            var from = payment.GeneratedThrough?.AddDays(1) ?? payment.Start;
            foreach (var date in Recurrence.Between(payment, from, today))
            {
                Data.Transactions.Add(new Transaction(
                    Guid.NewGuid(), date, payment.Amount, payment.Kind, payment.CategoryId, payment.Name, payment.Id));
                created++;
            }

            if (today >= from)
            {
                Data.Recurring[i] = payment with { GeneratedThrough = today };
            }
        }

        return created;
    }

    // --- dotazy -----------------------------------------------------------------

    public IEnumerable<Transaction> InMonth(YearMonth month) =>
        Data.Transactions.Where(t => month.Contains(t.Date));

    /// <summary>Kolik zbývajících plateb z předpisů ještě v měsíci přijde (po dni <paramref name="today"/>).</summary>
    public IEnumerable<(RecurringPayment Payment, DateOnly Date)> UpcomingInMonth(YearMonth month, DateOnly today)
    {
        var from = month.FirstDay > today ? month.FirstDay : today.AddDays(1);
        foreach (var payment in Data.Recurring)
        {
            var notBefore = payment.GeneratedThrough is { } g && g >= from ? g.AddDays(1) : from;
            foreach (var date in Recurrence.Between(payment, notBefore, month.LastDay))
            {
                yield return (payment, date);
            }
        }
    }

    private Category RequireCategory(Guid id) =>
        FindCategory(id) ?? throw new BudgetValidationException("Vyber existující kategorii.");

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0)
        {
            throw new BudgetValidationException("Částka musí být kladná.");
        }

        if (amount > 1_000_000_000m)
        {
            throw new BudgetValidationException("Částka je nesmyslně vysoká.");
        }
    }
}
