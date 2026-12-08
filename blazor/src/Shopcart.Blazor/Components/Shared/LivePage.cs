using Microsoft.AspNetCore.Components;
using Shopcart.Blazor.State;

namespace Shopcart.Blazor.Components.Shared;

/// <summary>A page that reloads its data when the realtime hub reports an order change.</summary>
public abstract class LivePage : ComponentBase, IDisposable
{
    [Inject] private LiveUpdates Live { get; set; } = default!;

    protected abstract Task ReloadAsync();

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender) Live.Changed += OnChanged;
    }

    private void OnChanged() => _ = InvokeAsync(async () =>
    {
        await ReloadAsync();
        StateHasChanged();
    });

    public void Dispose()
    {
        Live.Changed -= OnChanged;
        GC.SuppressFinalize(this);
    }
}
