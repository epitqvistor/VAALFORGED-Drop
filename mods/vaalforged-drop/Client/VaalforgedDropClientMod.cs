using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>The client half: a tab in All The Commands when that mod is there, and nothing otherwise. It does not
/// depend on it: the tab waits in the registry All The Commands reads whenever its window opens.</summary>
public sealed class VaalforgedDropClientMod : IClientMod
{
    IClientContext? _context;
    DropTab? _tab;
    readonly List<IDisposable> _subscriptions = [];

    /// <summary>The last item sent, and whether its answer is still awaited.</summary>
    int _itemId;
    bool _asking;

    public void Load(IClientContext context)
    {
        _context = context;
        DropTab tab = _tab = new DropTab(context);
        _subscriptions.Add(context.Net.On<DropState>(m => OnGameThread(() => _tab?.OnState(m)), nameof(DropState)));
        _subscriptions.Add(context.Net.On<DropSaveResult>(m => OnGameThread(() => _tab?.OnSaved(m)), nameof(DropSaveResult)));
        _subscriptions.Add(context.Net.On<DropPresetAnswer>(m => OnGameThread(() => _tab?.OnPreset(m)), nameof(DropPresetAnswer)));
        _subscriptions.Add(context.Net.On<DropItemAnswer>(m => OnGameThread(() => OnItem(m)), nameof(DropItemAnswer)));
        _subscriptions.Add(context.Net.On<DropFilterAnswer>(m => OnGameThread(() => _tab?.OnKind(m)), nameof(DropFilterAnswer)));
        context.Game.ItemFilter.FilterReloaded += OnFilterLoaded;
        try
        {
            _subscriptions.Add(context.Game.Input.Keybinds.Register("vaalforged-drop.toggle_item", "Vaalforged Drop: item never drops / drops again",
                KeyChord.FromKey('V', KeyModifiers.Alt), ToggleItem, suppressGameInput: true)); // the game has nothing on V, and every keyboard has it
        }
        catch (Exception ex) { context.Logger.Warn($"Vaalforged Drop: no hotkey: {ex.Message}"); } // the tab does without it
        if (!AtcTabs.Register(DropProtocol.ModId, ("Vaalforged Drop", tab.Build, tab.Shown, tab.Frame, tab.Closed)))
            context.Logger.Warn("Vaalforged Drop: All The Commands' tab registry has an unexpected shape; no tab.");
    }

    public void Unload()
    {
        // The tab first, so All The Commands never calls into this unloading context.
        AtcTabs.Unregister(DropProtocol.ModId);
        foreach (IDisposable subscription in _subscriptions)
        {
            try { subscription.Dispose(); }
            catch { }
        }
        _subscriptions.Clear();
        if (_context is { } context)
            try { context.Game.ItemFilter.FilterReloaded -= OnFilterLoaded; }
            catch { }
        _tab?.Closed();
        _tab = null;
        _context = null;
    }

    /// <summary>The hotkey: turns the item on the cursor, or else under the mouse, off or on.</summary>
    void ToggleItem()
    {
        if (_context is not { } context) return;
        try
        {
            DropItemRequest request;
            if (context.Game.Hover.RefreshCursorItem() is { Mode: CursorMode.HoldingItem } held)
                request = new(_itemId + 1, true, held.SourceInventoryId, held.ItemId, held.MetadataPath);
            else if (context.Game.Hover.RefreshHoveredItem() is { ItemId: not 0 } hovered)
                request = new(_itemId + 1, false, hovered.InventoryId, hovered.ItemId, hovered.MetadataPath);
            else return;
            if (_asking) return; // one at a time: a key held down does not turn it on and off
            int id = _itemId = request.Id;
            _asking = true;
            context.Net.Send(request, nameof(DropItemRequest));
            _ = Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ => OnGameThread(() =>
            {
                if (!_asking || _itemId != id) return;
                _asking = false;
                Toast("The server did not answer. Is this version of Vaalforged Drop on it?", ToastSeverity.Error);
            }), TaskScheduler.Default);
        }
        catch (Exception ex)
        {
            _asking = false;
            context.Logger.Warn($"Vaalforged Drop: the hotkey failed: {ex.Message}");
        }
    }

    void OnFilterLoaded(ItemFilterReloadedEventArgs loaded) => OnGameThread(() => _tab?.OnFilterLoaded(loaded));

    void OnItem(DropItemAnswer answer)
    {
        if (answer.Id != _itemId) return;
        _asking = false;
        Toast(answer.Message, answer.Success ? ToastSeverity.Success : ToastSeverity.Warning);
        if (answer.Change is { } change) _tab?.OnItem(change);
    }

    void Toast(string text, ToastSeverity severity) => _context?.Game.Toasts.Show("Vaalforged Drop", text, severity);

    void OnGameThread(Action action)
    {
        if (_context is not { } context) return;
        if (context.Scheduler.IsOnGameThread) action();
        else context.Scheduler.RunOnGameThread(action);
    }
}
