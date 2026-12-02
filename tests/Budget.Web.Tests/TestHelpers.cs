using Budget.Core;
using Budget.Core.Model;
using Budget.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Budget.Web.Tests;

/// <summary>Pevné „dnes“ – testy nezávisí na skutečném datu.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

/// <summary>Úložiště v paměti, které si pamatuje poslední uložený JSON.</summary>
internal sealed class MemoryStorage(string? initial = null) : IBudgetStorage
{
    public string? Json { get; private set; } = initial;

    public int SaveCount { get; private set; }

    public ValueTask<string?> LoadAsync() => ValueTask.FromResult(Json);

    public ValueTask SaveAsync(string json)
    {
        Json = json;
        SaveCount++;
        return ValueTask.CompletedTask;
    }
}

internal static class TestSetup
{
    public static readonly DateOnly Today = new(2026, 3, 18);

    public static BudgetData SampleData()
    {
        var book = new BudgetBook(new BudgetData());
        var food = book.AddCategory("Jídlo", "#f59e0b", EntryKind.Expense);
        var fun = book.AddCategory("Zábava", "#ec4899", EntryKind.Expense);
        var salary = book.AddCategory("Mzda", "#22c55e", EntryKind.Income);
        book.AddTransaction(new DateOnly(2026, 3, 2), 1234.5m, food.Id, "Nákup");
        book.AddTransaction(new DateOnly(2026, 3, 5), 2600m, fun.Id, "Koncert");
        book.AddTransaction(new DateOnly(2026, 3, 10), 40000m, salary.Id, "Mzda březen");
        book.AddTransaction(new DateOnly(2026, 2, 10), 500m, food.Id, "Únor");
        book.SetBudget(food.Id, 5000m);
        book.SetBudget(fun.Id, 2500m);
        return book.Data;
    }

    /// <summary>Zaregistruje služby aplikace s pevným datem a úložištěm v paměti a načte data.</summary>
    public static (BudgetState State, MemoryStorage Storage) AddBudgetServices(this BunitContext ctx, BudgetData? data = null)
    {
        var storage = new MemoryStorage(data is null ? null : BudgetSerializer.Serialize(data));
        ctx.Services.AddSingleton<IBudgetStorage>(storage);
        ctx.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(Today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero)));
        ctx.Services.AddSingleton<BudgetState>();
        ctx.Services.AddSingleton<FileDownloader>();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var state = ctx.Services.GetRequiredService<BudgetState>();
        state.InitializeAsync().GetAwaiter().GetResult();
        return (state, storage);
    }

    /// <summary>cs-CZ používá nezlomitelné mezery; pro čitelné asserty je převedeme na obyčejné.</summary>
    public static string Plain(this string text) => text.Replace(' ', ' ').Replace(' ', ' ');
}
