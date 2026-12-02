using Microsoft.JSInterop;

namespace Budget.Web.Services;

/// <summary>Kam se ukládají data rozpočtu. V prohlížeči localStorage, v testech paměť.</summary>
public interface IBudgetStorage
{
    ValueTask<string?> LoadAsync();

    ValueTask SaveAsync(string json);
}

/// <summary>localStorage přes JS interop (funkce v wwwroot/js/interop.js).</summary>
public sealed class LocalStorageBudgetStorage(IJSRuntime js) : IBudgetStorage
{
    public const string Key = "blazor-budget/v1";

    public ValueTask<string?> LoadAsync() => js.InvokeAsync<string?>("budgetStorage.load", Key);

    public ValueTask SaveAsync(string json) => js.InvokeVoidAsync("budgetStorage.save", Key, json);
}

/// <summary>Stažení souboru vygenerovaného v aplikaci (export CSV).</summary>
public sealed class FileDownloader(IJSRuntime js)
{
    public ValueTask DownloadAsync(string fileName, string content, string mimeType) =>
        js.InvokeVoidAsync("budgetFiles.download", fileName, content, mimeType);
}
