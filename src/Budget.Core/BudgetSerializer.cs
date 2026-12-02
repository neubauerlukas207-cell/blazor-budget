using System.Text.Json;
using System.Text.Json.Serialization;
using Budget.Core.Model;

namespace Budget.Core;

/// <summary>JSON pro localStorage. Zdrojový generátor místo reflexe – funguje i s trimováním ve WebAssembly.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(BudgetData))]
internal sealed partial class BudgetJsonContext : JsonSerializerContext;

public static class BudgetSerializer
{
    public static string Serialize(BudgetData data) => JsonSerializer.Serialize(data, BudgetJsonContext.Default.BudgetData);

    /// <summary>Načte uložená data; poškozený JSON nebo neznámá verze vrátí null (aplikace pak začne znovu).</summary>
    public static BudgetData? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var data = JsonSerializer.Deserialize(json, BudgetJsonContext.Default.BudgetData);
            if (data is null || data.Version != BudgetData.CurrentVersion)
            {
                return null;
            }

            // odstraní osiřelé záznamy (např. ručně upravená data)
            var categories = data.Categories.Select(c => c.Id).ToHashSet();
            data.Transactions.RemoveAll(t => !categories.Contains(t.CategoryId) || t.Amount <= 0);
            data.Budgets.RemoveAll(b => !categories.Contains(b.CategoryId) || b.Limit <= 0);
            data.Recurring.RemoveAll(r => !categories.Contains(r.CategoryId) || r.Amount <= 0);
            return data;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
