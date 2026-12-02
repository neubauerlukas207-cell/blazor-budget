using System.Globalization;
using System.Text;
using Budget.Core.Model;

namespace Budget.Core.Csv;

public sealed record ImportError(int Line, string Message);

/// <summary>Výsledek importu: platné transakce, kategorie, které je potřeba založit, a chyby po řádcích.</summary>
public sealed record ImportResult(
    IReadOnlyList<ImportedTransaction> Transactions,
    IReadOnlyList<string> NewCategories,
    IReadOnlyList<ImportError> Errors);

public sealed record ImportedTransaction(int Line, DateOnly Date, decimal Amount, EntryKind Kind, string Category, string Note);

/// <summary>
/// Export a import transakcí ve formátu, který otevře český Excel:
/// středník jako oddělovač, datum dd.MM.yyyy, částka s desetinnou čárkou, výdaje záporně.
/// </summary>
public static class TransactionCsv
{
    public static readonly string[] Header = ["Datum", "Typ", "Kategorie", "Částka", "Poznámka"];

    private static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");
    private static readonly string[] Currencies = ["Kč", "CZK", ",-"];
    private static readonly string[] DateFormats = ["d.M.yyyy", "d. M. yyyy", "yyyy-MM-dd", "d/M/yyyy"];

    public static string Export(BudgetBook book)
    {
        var rows = new List<IReadOnlyList<string>> { Header };
        foreach (var t in book.Transactions.OrderBy(t => t.Date).ThenBy(t => t.Note, StringComparer.Ordinal))
        {
            rows.Add(
            [
                t.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                t.Kind == EntryKind.Income ? "Příjem" : "Výdaj",
                book.FindCategory(t.CategoryId)?.Name ?? "",
                t.Signed.ToString("0.00", Czech),
                t.Note,
            ]);
        }

        // BOM, aby Excel poznal UTF-8 a nezkomolil diakritiku
        return "﻿" + CsvCodec.Write(rows, ';');
    }

    public static ImportResult Import(string text, BudgetBook book)
    {
        var errors = new List<ImportError>();
        var imported = new List<ImportedTransaction>();
        IReadOnlyList<CsvRecord> records;
        try
        {
            records = CsvCodec.Parse(text);
        }
        catch (CsvFormatException e)
        {
            return new ImportResult([], [], [new ImportError(e.Line, "neukončené nebo špatně umístěné uvozovky")]);
        }

        if (records.Count == 0)
        {
            return new ImportResult([], [], [new ImportError(1, "soubor je prázdný")]);
        }

        var columns = MapColumns(records[0].Fields);
        if (columns is null)
        {
            return new ImportResult([], [], [new ImportError(records[0].Line, "chybí hlavička se sloupci Datum a Částka")]);
        }

        var newCategories = new Dictionary<string, EntryKind>(StringComparer.CurrentCultureIgnoreCase);
        var newOrder = new List<string>();
        foreach (var record in records.Skip(1))
        {
            var error = TryParseRow(record, columns, out var row);
            if (error is null)
            {
                // typ transakce je daný kategorií – výdaj nejde zapsat do příjmové kategorie
                EntryKind? categoryKind = book.FindCategory(row!.Category)?.Kind
                    ?? (newCategories.TryGetValue(row.Category, out var k) ? k : null);
                if (categoryKind is { } expected && expected != row.Kind)
                {
                    error = $"kategorie „{row.Category}“ je {(expected == EntryKind.Expense ? "výdajová" : "příjmová")}, řádek je {(row.Kind == EntryKind.Expense ? "výdaj" : "příjem")}";
                }
                else if (categoryKind is null)
                {
                    newCategories[row.Category] = row.Kind;
                    newOrder.Add(row.Category);
                }
            }

            if (error is not null)
            {
                errors.Add(new ImportError(record.Line, error));
                continue;
            }

            imported.Add(row!);
        }

        return new ImportResult(imported, newOrder, errors);
    }

    /// <summary>Uloží výsledek importu do knihy: založí chybějící kategorie a přidá transakce.</summary>
    public static int Apply(ImportResult result, BudgetBook book, Func<EntryKind, string> colorFor)
    {
        foreach (var name in result.NewCategories)
        {
            var kind = result.Transactions.First(t => SameName(t.Category, name)).Kind;
            book.AddCategory(name, colorFor(kind), kind);
        }

        foreach (var t in result.Transactions)
        {
            book.AddTransaction(t.Date, t.Amount, book.FindCategory(t.Category)!.Id, t.Note);
        }

        return result.Transactions.Count;
    }

    /// <summary>Částka v českém i anglickém zápisu: „1 234,50“, „1234.50“, „-250 Kč“, „1.234,5“.</summary>
    public static bool TryParseAmount(string text, out decimal amount)
    {
        amount = 0;
        var trimmed = text.Trim();
        foreach (var currency in Currencies)
        {
            if (trimmed.EndsWith(currency, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed[..^currency.Length];
                break;
            }
        }

        var s = new StringBuilder();
        foreach (var c in trimmed)
        {
            if (char.IsDigit(c) || c is ',' or '.' or '-' or '+' or '−')
            {
                s.Append(c == '−' ? '-' : c);
            }
            else if (!char.IsWhiteSpace(c) && c != '\'')
            {
                // mezery, nezlomitelné mezery a apostrof oddělují tisíce; cokoli jiného je chyba
                return false;
            }
        }

        var value = s.ToString();
        if (value.Length == 0)
        {
            return false;
        }

        var lastComma = value.LastIndexOf(',');
        var lastDot = value.LastIndexOf('.');
        // desetinný oddělovač je ten, který je víc vpravo; ten druhý odděluje tisíce
        if (lastComma >= 0 && lastDot >= 0)
        {
            value = lastComma > lastDot ? value.Replace(".", "").Replace(',', '.') : value.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            value = value.Replace(',', '.');
        }

        if (value.Count(c => c == '.') > 1)
        {
            return false;
        }

        return decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
    }

    private sealed record Columns(int Date, int Amount, int? Kind, int? Category, int? Note);

    private static Columns? MapColumns(IReadOnlyList<string> header)
    {
        int? Find(params string[] names)
        {
            for (var i = 0; i < header.Count; i++)
            {
                var h = Normalize(header[i]);
                if (names.Any(n => h == n))
                {
                    return i;
                }
            }

            return null;
        }

        var date = Find("datum", "date");
        var amount = Find("castka", "amount", "suma");
        if (date is null || amount is null)
        {
            return null;
        }

        return new Columns(date.Value, amount.Value, Find("typ", "type"), Find("kategorie", "category"), Find("poznamka", "note", "popis", "description"));
    }

    private static string? TryParseRow(CsvRecord record, Columns columns, out ImportedTransaction? row)
    {
        row = null;
        string Field(int? index) => index is { } i && i < record.Fields.Count ? record.Fields[i].Trim() : "";

        var dateText = Field(columns.Date);
        if (!DateOnly.TryParseExact(dateText, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date))
        {
            return $"neplatné datum „{dateText}“";
        }

        var amountText = Field(columns.Amount);
        if (!TryParseAmount(amountText, out var signed) || signed == 0)
        {
            return $"neplatná částka „{amountText}“";
        }

        var kindText = Normalize(Field(columns.Kind));
        EntryKind kind;
        if (kindText.Length == 0)
        {
            kind = signed < 0 ? EntryKind.Expense : EntryKind.Income;
        }
        else if (kindText is "vydaj" or "expense")
        {
            kind = EntryKind.Expense;
        }
        else if (kindText is "prijem" or "income")
        {
            kind = EntryKind.Income;
        }
        else
        {
            return $"neznámý typ „{Field(columns.Kind)}“ (čekám Výdaj nebo Příjem)";
        }

        var category = Field(columns.Category);
        if (category.Length == 0)
        {
            category = "Ostatní";
        }

        row = new ImportedTransaction(record.Line, date, Math.Abs(signed), kind, category, Field(columns.Note));
        return null;
    }

    private static bool SameName(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Malá písmena bez diakritiky – „Částka“ i „CASTKA“ najdou stejný sloupec.</summary>
    private static string Normalize(string text)
    {
        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
