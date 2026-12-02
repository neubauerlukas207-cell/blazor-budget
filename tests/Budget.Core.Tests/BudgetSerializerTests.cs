using Budget.Core.Model;
using static Budget.Core.Tests.TestData;

namespace Budget.Core.Tests;

public class BudgetSerializerTests
{
    [Fact]
    public void Ulozeni_a_nacteni_zachova_vsechna_data()
    {
        var data = DemoData.Create(D(2026, 12, 2));
        var json = BudgetSerializer.Serialize(data);
        var loaded = BudgetSerializer.Deserialize(json);

        Assert.NotNull(loaded);
        Assert.Equal(data.Categories, loaded.Categories);
        Assert.Equal(data.Transactions, loaded.Transactions);
        Assert.Equal(data.Budgets, loaded.Budgets);
        Assert.Equal(data.Recurring, loaded.Recurring);
        Assert.Contains("\"kind\":\"Expense\"", json);
        Assert.Contains("\"date\":\"2026-", json);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{neplatný json")]
    [InlineData("[]")]
    [InlineData("{\"version\":99,\"categories\":[]}")]
    public void Poskozena_nebo_cizi_data_vrati_null(string? json) => Assert.Null(BudgetSerializer.Deserialize(json));

    [Fact]
    public void Osirele_zaznamy_se_pri_nacteni_odstrani()
    {
        var (book, food, _, _) = Book();
        book.AddTransaction(D(2026, 1, 1), 10m, food.Id, "platná");
        book.Data.Transactions.Add(new Transaction(Guid.NewGuid(), D(2026, 1, 2), 5m, EntryKind.Expense, Guid.NewGuid(), "bez kategorie"));
        book.Data.Budgets.Add(new MonthlyBudget(Guid.NewGuid(), 100m));

        var loaded = BudgetSerializer.Deserialize(BudgetSerializer.Serialize(book.Data))!;
        Assert.Equal("platná", Assert.Single(loaded.Transactions).Note);
        Assert.Empty(loaded.Budgets);
    }

    [Fact]
    public void Ukazkova_data_jsou_konzistentni()
    {
        var today = D(2026, 12, 2);
        var data = DemoData.Create(today);
        var book = new BudgetBook(data);
        Assert.NotEmpty(data.Transactions);
        Assert.All(data.Transactions, t => Assert.NotNull(book.FindCategory(t.CategoryId)));
        Assert.All(data.Transactions, t => Assert.True(t.Date <= today));
        Assert.All(data.Transactions, t => Assert.Equal(book.FindCategory(t.CategoryId)!.Kind, t.Kind));
        // opakované platby už jsou zapsané do dneška – další zápis nic nepřidá
        Assert.Equal(0, book.MaterializeRecurring(today));
        Assert.Equal(DemoData.Create(today).Transactions.Count, data.Transactions.Count);
    }
}
