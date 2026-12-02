using System.Globalization;
using Budget.Core.Model;

namespace Budget.Web.Services;

/// <summary>České formátování částek a dat (cs-CZ) – nezávisle na jazyku prohlížeče.</summary>
public static class Format
{
    public static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");

    /// <summary>„1 234,50 Kč“ (s nezlomitelnými mezerami jako cs-CZ), záporně s typografickým mínusem „−“.</summary>
    public static string Money(decimal value) =>
        value < 0 ? Minus + Math.Abs(value).ToString("C", Czech) : value.ToString("C", Czech);

    private const string Minus = "−";

    /// <summary>Částka se znaménkem podle typu: „+42 000,00 Kč“ / „−350,00 Kč“.</summary>
    public static string Signed(decimal amount, EntryKind kind) =>
        (kind == EntryKind.Income ? "+" : Minus) + Money(Math.Abs(amount));

    /// <summary>Zaokrouhleno na celé koruny – osy grafů a souhrny.</summary>
    public static string MoneyRounded(decimal value) =>
        (value < 0 ? Minus : "") + Math.Abs(value).ToString("#,##0 Kč", Czech);

    public static string Date(DateOnly date) => date.ToString("d. M. yyyy", Czech);

    /// <summary>„Prosinec 2026“.</summary>
    public static string Month(YearMonth month)
    {
        var name = Czech.DateTimeFormat.GetMonthName(month.Month);
        return $"{char.ToUpper(name[0], Czech)}{name[1..]} {month.Year}";
    }

    /// <summary>Krátký název měsíce pro osu grafu: „pro“, „led“.</summary>
    public static string MonthShort(YearMonth month) =>
        Czech.DateTimeFormat.GetAbbreviatedMonthName(month.Month).TrimEnd('.');

    public static string Percent(decimal ratio) => ratio.ToString("P0", Czech);

    public static string Kind(EntryKind kind) => kind == EntryKind.Income ? "Příjem" : "Výdaj";

    public static string Frequency(Budget.Core.Model.Frequency frequency, int interval) => (frequency, interval) switch
    {
        (Budget.Core.Model.Frequency.Weekly, 1) => "každý týden",
        (Budget.Core.Model.Frequency.Monthly, 1) => "každý měsíc",
        (Budget.Core.Model.Frequency.Yearly, 1) => "každý rok",
        (Budget.Core.Model.Frequency.Weekly, var n) => $"každé {n} týdny",
        (Budget.Core.Model.Frequency.Monthly, var n) => $"každé {n} měsíce",
        (Budget.Core.Model.Frequency.Yearly, var n) => $"každé {n} roky",
        _ => "",
    };

    /// <summary>Číslo z formulářového pole – přijme „1 234,5“ i „1234.5“.</summary>
    public static bool TryParseAmount(string? text, out decimal amount) =>
        Budget.Core.Csv.TransactionCsv.TryParseAmount(text ?? "", out amount);
}
