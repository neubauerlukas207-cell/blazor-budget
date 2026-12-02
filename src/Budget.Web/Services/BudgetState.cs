using Budget.Core;
using Budget.Core.Model;

namespace Budget.Web.Services;

/// <summary>
/// Stav aplikace sdílený mezi stránkami: data rozpočtu, vybraný měsíc a ukládání.
/// Každá změna jde přes <see cref="UpdateAsync"/>, která data uloží a oznámí komponentám.
/// </summary>
public sealed class BudgetState(IBudgetStorage storage, TimeProvider time)
{
    private YearMonth? selectedMonth;

    public BudgetBook Book { get; private set; } = new(new BudgetData());

    public bool IsLoaded { get; private set; }

    /// <summary>Data v úložišti byla poškozená a aplikace začala znovu s ukázkovými.</summary>
    public bool RecoveredFromCorruption { get; private set; }

    public event Action? Changed;

    public DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public YearMonth SelectedMonth
    {
        get => selectedMonth ?? YearMonth.From(Today);
        set
        {
            selectedMonth = value;
            Changed?.Invoke();
        }
    }

    public async Task InitializeAsync()
    {
        if (IsLoaded)
        {
            return;
        }

        var json = await storage.LoadAsync();
        var data = BudgetSerializer.Deserialize(json);
        RecoveredFromCorruption = data is null && !string.IsNullOrWhiteSpace(json);
        Book = new BudgetBook(data ?? DemoData.Create(Today));
        Book.MaterializeRecurring(Today);
        IsLoaded = true;
        await storage.SaveAsync(BudgetSerializer.Serialize(Book.Data));
    }

    /// <summary>Provede změnu, uloží ji a překreslí stránky. Validační chyba data nezmění.</summary>
    public async Task UpdateAsync(Action<BudgetBook> change)
    {
        var backup = BudgetSerializer.Serialize(Book.Data);
        try
        {
            change(Book);
        }
        catch (BudgetValidationException)
        {
            // operace mohla data změnit napůl – vrátíme je do původního stavu
            Book = new BudgetBook(BudgetSerializer.Deserialize(backup)!);
            throw;
        }

        await storage.SaveAsync(BudgetSerializer.Serialize(Book.Data));
        Changed?.Invoke();
    }

    public Task ResetToDemoAsync() => ReplaceAsync(DemoData.Create(Today));

    /// <summary>Smaže transakce, rozpočty i opakované platby; kategorie ponechá.</summary>
    public Task ClearAsync() => ReplaceAsync(new BudgetData { Categories = [.. Book.Categories] });

    private async Task ReplaceAsync(BudgetData data)
    {
        Book = new BudgetBook(data);
        Book.MaterializeRecurring(Today);
        await storage.SaveAsync(BudgetSerializer.Serialize(Book.Data));
        Changed?.Invoke();
    }
}
