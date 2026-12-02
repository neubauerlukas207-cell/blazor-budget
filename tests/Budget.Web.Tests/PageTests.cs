using Budget.Core;
using Budget.Core.Model;
using Budget.Web.Layout;
using Budget.Web.Pages;
using Budget.Web.Services;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace Budget.Web.Tests;

public class PageTests : BunitContext
{
    [Fact]
    public void Prehled_ukaze_souhrn_mesice_a_varovani_o_prekroceni()
    {
        AddBudgetServicesWithSample();
        var cut = Render<Home>();

        Assert.Equal("40 000,00 Kč", cut.Find("[data-testid=income]").TextContent.Plain());
        Assert.Equal("3 834,50 Kč", cut.Find("[data-testid=expense]").TextContent.Plain());
        Assert.Equal("36 165,50 Kč", cut.Find("[data-testid=balance]").TextContent.Plain());
        var alert = cut.Find(".alert.danger");
        Assert.Equal("Rozpočet Zábava je překročený o 100,00 Kč.", alert.TextContent.Trim().Plain());
        Assert.Equal(2, cut.FindAll("path.segment").Count);
        Assert.Equal(6 * 2, cut.FindAll("rect.bar").Count);
    }

    [Fact]
    public void Prepnuti_mesice_prepocita_prehled()
    {
        var (state, _) = AddBudgetServicesWithSample();
        var cut = Render<Home>();
        cut.Find("button[aria-label='Předchozí měsíc']").Click();

        Assert.Equal(new YearMonth(2026, 2), state.SelectedMonth);
        Assert.Equal("500,00 Kč", cut.Find("[data-testid=expense]").TextContent.Plain());
        Assert.Empty(cut.FindAll(".alert.danger"));
    }

    [Fact]
    public void Pridani_transakce_ji_ulozi_a_zobrazi()
    {
        var (state, storage) = AddBudgetServicesWithSample();
        var cut = Render<Transactions>();
        Assert.Equal(3, cut.FindAll("table.transactions tbody tr").Count);

        cut.Find("#tx-amount").Change("349,90");
        cut.Find("#tx-note").Change("Pizza");
        cut.Find("form").Submit();

        var rows = cut.FindAll("table.transactions tbody tr");
        Assert.Equal(4, rows.Count);
        var added = Assert.Single(state.Book.Transactions, t => t.Note == "Pizza");
        Assert.Equal(349.90m, added.Amount);
        Assert.Equal(TestSetup.Today, added.Date);
        Assert.Contains("\"note\":\"Pizza\"", storage.Json);
        Assert.Contains("−349,90 Kč", cut.Markup.Plain());
    }

    [Fact]
    public void Neplatna_castka_ukaze_chybu_a_nic_neulozi()
    {
        var (state, storage) = AddBudgetServicesWithSample();
        var cut = Render<Transactions>();
        var saves = storage.SaveCount;

        cut.Find("#tx-amount").Change("hodně");
        cut.Find("form").Submit();

        Assert.Equal("Zadej částku, třeba 349,90.", cut.Find(".form-error").TextContent);
        Assert.Equal(4, state.Book.Transactions.Count);
        Assert.Equal(saves, storage.SaveCount);
    }

    [Fact]
    public void Smazani_a_uprava_transakce()
    {
        var (state, _) = AddBudgetServicesWithSample();
        var cut = Render<Transactions>();

        cut.Find("button[aria-label='Smazat Koncert']").Click();
        Assert.DoesNotContain(state.Book.Transactions, t => t.Note == "Koncert");
        Assert.Equal(2, cut.FindAll("table.transactions tbody tr").Count);

        cut.FindAll("button.link-button").First(b => b.TextContent == "upravit").Click();
        cut.Find("#tx-amount").Change("41 000");
        cut.Find("form").Submit();
        Assert.Equal(41000m, state.Book.Transactions.Single(t => t.Note == "Mzda březen").Amount);
    }

    [Fact]
    public void Filtr_kategorie_a_hledani()
    {
        AddBudgetServicesWithSample();
        var cut = Render<Transactions>();
        cut.Find("input[type=search]").Input("konc");
        Assert.Equal("Koncert", cut.Find("table.transactions tbody tr td:nth-child(3)").TextContent.Trim());
        cut.Find("input[type=search]").Input("nic takového");
        Assert.Equal("Žádné transakce.", cut.Find(".empty").TextContent);
    }

    [Fact]
    public void Nastaveni_limitu_rozpoctu()
    {
        var (state, _) = AddBudgetServicesWithSample();
        var cut = Render<Budgets>();
        var food = state.Book.FindCategory("Jídlo")!;

        cut.Find("input[aria-label='Limit pro Jídlo']").Change("1 000");
        Assert.Equal(1000m, state.Book.GetBudget(food.Id));
        Assert.Contains("překročeno", cut.Markup);

        cut.Find("input[aria-label='Limit pro Jídlo']").Change("");
        Assert.Null(state.Book.GetBudget(food.Id));

        cut.Find("input[aria-label='Limit pro Zábava']").Change("moc");
        Assert.Equal("„moc“ není platná částka.", cut.Find(".form-error").TextContent);
    }

    [Fact]
    public void Import_CSV_ukaze_nahled_s_chybami_a_po_potvrzeni_prida_transakce()
    {
        var (state, _) = AddBudgetServicesWithSample();
        var cut = Render<DataPage>();
        const string csv = "Datum;Typ;Kategorie;Částka;Poznámka\n01.03.2026;Výdaj;Jídlo;-120,50;\"Trh; zelenina\"\n02.03.2026;Výdaj;Dárky;-800;\nšpatně;Výdaj;Jídlo;-1;\n";

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(csv, "data.csv"));

        var preview = cut.Find("[data-testid=import-preview]");
        Assert.Contains("2 transakcí připraveno k importu, nové kategorie: Dárky", preview.TextContent);
        Assert.Contains("řádek 4: neplatné datum „špatně“", preview.TextContent);

        cut.FindAll("button").First(b => b.TextContent == "Importovat").Click();
        Assert.Equal("Importováno 2 transakcí.", cut.Find(".success").TextContent);
        Assert.NotNull(state.Book.FindCategory("Dárky"));
        Assert.Contains(state.Book.Transactions, t => t.Note == "Trh; zelenina" && t.Amount == 120.50m);
    }

    [Fact]
    public void Export_CSV_zavola_stazeni_souboru_pres_JS()
    {
        AddBudgetServicesWithSample();
        var download = JSInterop.SetupVoid("budgetFiles.download", _ => true);
        var cut = Render<DataPage>();

        cut.FindAll("button").First(b => b.TextContent.StartsWith("Stáhnout CSV")).Click();

        var invocation = Assert.Single(download.Invocations);
        Assert.Equal("rozpocet-2026-03-18.csv", invocation.Arguments[0]);
        Assert.StartsWith("﻿Datum;Typ;Kategorie;Částka;Poznámka", (string)invocation.Arguments[1]!);
    }

    [Fact]
    public void Prvni_spusteni_nacte_ukazkova_data_a_ulozi_je_do_localStorage()
    {
        // skutečná implementace úložiště nad JS interopem bUnitu
        JSInterop.Setup<string?>("budgetStorage.load", LocalStorageBudgetStorage.Key).SetResult(null);
        var save = JSInterop.SetupVoid("budgetStorage.save", _ => true);
        Services.AddScoped<IBudgetStorage, LocalStorageBudgetStorage>();
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(2026, 3, 18, 10, 0, 0, TimeSpan.Zero)));
        Services.AddScoped<BudgetState>();

        var cut = Render<MainLayout>(p => p.Add(l => l.Body, b => b.AddMarkupContent(0, "<p id='obsah'>obsah</p>")));

        cut.WaitForElement("#obsah");
        var invocation = Assert.Single(save.Invocations);
        Assert.Equal(LocalStorageBudgetStorage.Key, invocation.Arguments[0]);
        var saved = BudgetSerializer.Deserialize((string)invocation.Arguments[1]!);
        Assert.NotNull(saved);
        Assert.NotEmpty(saved.Transactions);
        Assert.Empty(cut.FindAll(".alert"));
    }

    [Fact]
    public void Poskozena_data_v_uloZisti_ukazi_upozorneni()
    {
        var storage = new MemoryStorage("{tohle není json");
        Services.AddSingleton<IBudgetStorage>(storage);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56)));
        Services.AddSingleton<BudgetState>();

        var cut = Render<MainLayout>(p => p.Add(l => l.Body, b => b.AddMarkupContent(0, "<p>obsah</p>")));

        Assert.Contains("poškozená", cut.Find(".alert.warning").TextContent);
        Assert.NotNull(BudgetSerializer.Deserialize(storage.Json));
    }

    [Fact]
    public async Task Validacni_chyba_v_aktualizaci_vrati_data_do_puvodniho_stavu()
    {
        var (state, storage) = AddBudgetServicesWithSample();
        var before = storage.Json;
        var food = state.Book.FindCategory("Jídlo")!;

        await Assert.ThrowsAsync<BudgetValidationException>(() => state.UpdateAsync(b =>
        {
            b.AddTransaction(TestSetup.Today, 10m, food.Id, "první projde");
            b.AddTransaction(TestSetup.Today, -1m, food.Id, "druhá ne");
        }));

        Assert.DoesNotContain(state.Book.Transactions, t => t.Note == "první projde");
        Assert.Equal(before, storage.Json);
    }

    private (BudgetState State, MemoryStorage Storage) AddBudgetServicesWithSample() =>
        this.AddBudgetServices(TestSetup.SampleData());
}
