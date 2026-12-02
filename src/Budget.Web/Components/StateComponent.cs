using Budget.Core;
using Budget.Web.Services;
using Microsoft.AspNetCore.Components;

namespace Budget.Web.Components;

/// <summary>Základ stránek: překreslí se při každé změně sdíleného stavu.</summary>
public abstract class StateComponent : ComponentBase, IDisposable
{
    [Inject]
    protected BudgetState State { get; set; } = default!;

    protected BudgetBook Book => State.Book;

    protected override void OnInitialized() => State.Changed += OnStateChanged;

    public void Dispose()
    {
        State.Changed -= OnStateChanged;
        GC.SuppressFinalize(this);
    }

    private void OnStateChanged() => _ = InvokeAsync(StateHasChanged);
}
