namespace Budget.Core.Model;

/// <summary>Výdaj, nebo příjem.</summary>
public enum EntryKind
{
    Expense,
    Income,
}

public sealed record Category(Guid Id, string Name, string Color, EntryKind Kind);

/// <summary>Jedna platba. Částka je vždy kladná, směr určuje <see cref="Kind"/>.</summary>
public sealed record Transaction(
    Guid Id,
    DateOnly Date,
    decimal Amount,
    EntryKind Kind,
    Guid CategoryId,
    string Note,
    Guid? RecurringId = null)
{
    /// <summary>Částka se znaménkem: příjem kladně, výdaj záporně.</summary>
    public decimal Signed => Kind == EntryKind.Income ? Amount : -Amount;
}

/// <summary>Měsíční limit výdajů pro kategorii.</summary>
public sealed record MonthlyBudget(Guid CategoryId, decimal Limit);

public enum Frequency
{
    Weekly,
    Monthly,
    Yearly,
}

/// <summary>
/// Opakovaná platba (nájem, předplatné, mzda). <see cref="GeneratedThrough"/> si pamatuje,
/// do kterého dne už byly vytvořeny transakce – smazaná transakce se proto znovu neobjeví.
/// </summary>
public sealed record RecurringPayment(
    Guid Id,
    string Name,
    decimal Amount,
    EntryKind Kind,
    Guid CategoryId,
    DateOnly Start,
    Frequency Frequency,
    int Interval = 1,
    DateOnly? End = null,
    DateOnly? GeneratedThrough = null);

/// <summary>Kompletní uložená data aplikace.</summary>
public sealed class BudgetData
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public List<Category> Categories { get; set; } = [];
    public List<Transaction> Transactions { get; set; } = [];
    public List<MonthlyBudget> Budgets { get; set; } = [];
    public List<RecurringPayment> Recurring { get; set; } = [];
}
