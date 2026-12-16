using LocalExile.Client.Sdk;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>The client half: a tab in All The Commands when that mod is there, and nothing otherwise. It does not
/// depend on it: the tab waits in the registry All The Commands reads whenever its window opens.</summary>
public sealed class VaalforgedDropClientMod : IClientMod
{
    IClientContext? _context;
    DropTab? _tab;
    readonly List<IDisposable> _subscriptions = [];

    public void Load(IClientContext context)
    {
        _context = context;
        DropTab tab = _tab = new DropTab(context);
        _subscriptions.Add(context.Net.On<DropState>(m => OnGameThread(() => _tab?.OnState(m)), nameof(DropState)));
        _subscriptions.Add(context.Net.On<DropSaveResult>(m => OnGameThread(() => _tab?.OnSaved(m)), nameof(DropSaveResult)));
        _subscriptions.Add(context.Net.On<DropPresetAnswer>(m => OnGameThread(() => _tab?.OnPreset(m)), nameof(DropPresetAnswer)));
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
        _tab?.Closed();
        _tab = null;
        _context = null;
    }

    void OnGameThread(Action action)
    {
        if (_context is not { } context) return;
        if (context.Scheduler.IsOnGameThread) action();
        else context.Scheduler.RunOnGameThread(action);
    }
}
