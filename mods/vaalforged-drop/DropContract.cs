namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>What the two halves say to each other (LECE HostRuleset 0xA0 channel "vaalforged-drop").</summary>
public static class DropProtocol
{
    public const string ModId = "vaalforged-drop";
    public const string ChannelName = "vaalforged-drop";
}

/// <summary>Client to server: send every chance.</summary>
public sealed record DropStateRequest(int Id);

/// <summary>One chance, in percent. <paramref name="Group"/> and <paramref name="Key"/> are its place in settings.json.</summary>
/// <param name="Pool">For a scarab, a card or a unique, its tier: the chance of a scarab is its tier's chance times its share of the tier.</param>
/// <param name="Type">For a unique, its type ("Belts"). Its Pool is "Own", or "Own Tier 5", when only a source of its own drops it.</param>
public sealed record DropEntry(string Group, string Key, string Label, double Value, double Default, string? Pool = null, string? Type = null);

/// <summary>Server to client: every chance, or why not. A message may carry 64 KB at most, so a long list comes in
/// <paramref name="Parts"/> messages of the same <paramref name="Id"/>, numbered by <paramref name="Part"/> from 0.</summary>
public sealed record DropState(int Id, bool Success, bool CanEdit, string Message, DropEntry[] Entries, bool FreeMode = false,
    int Part = 0, int Parts = 1);

/// <summary>Splits a <see cref="DropState"/> into parts small enough to send, and puts them together again.</summary>
public static class DropParts
{
    /// <summary>The most JSON one part may hold: a message carries 64 KB, the envelope and the state's own fields included.</summary>
    public const int MaxBytes = 48 * 1024;

    /// <summary>The state in parts whose entries take at most <paramref name="maxBytes"/> together, as <paramref name="size"/>
    /// measures them; one part when they fit.</summary>
    public static DropState[] Split(DropState state, Func<DropEntry, int> size, int maxBytes = MaxBytes)
    {
        List<List<DropEntry>> parts = [[]];
        int used = 0;
        foreach (var entry in state.Entries)
        {
            int bytes = size(entry) + 1;
            if (used + bytes > maxBytes && parts[^1].Count > 0) (parts, used) = ([.. parts, []], 0);
            parts[^1].Add(entry);
            used += bytes;
        }
        return [.. parts.Select((p, i) => state with { Entries = [.. p], Part = i, Parts = parts.Count })];
    }

    /// <summary>Collects the parts of one answer; <see cref="Add"/> gives the whole state once the last part is in.</summary>
    public sealed class Joiner
    {
        int _id = -1;
        DropState?[] _parts = [];

        public DropState? Add(DropState part)
        {
            if (part.Parts <= 1) { _id = -1; return part; }
            if (part.Id != _id || _parts.Length != part.Parts) (_id, _parts) = (part.Id, new DropState?[part.Parts]);
            if (part.Part < 0 || part.Part >= _parts.Length) return null;
            _parts[part.Part] = part;
            if (_parts.Any(p => p is null)) return null;
            var whole = part with { Entries = [.. _parts.SelectMany(p => p!.Entries)], Part = 0, Parts = 1 };
            (_id, _parts) = (-1, []);
            return whole;
        }
    }
}

public sealed record DropChange(string Group, string Key, double Value);

/// <summary>Client to server: use the mod's own loot, or (free mode) the player's chances. A <see cref="DropState"/> answers.</summary>
public sealed record DropModeRequest(int Id, bool FreeMode);

/// <summary>Client to server: save these chances.</summary>
public sealed record DropSaveRequest(int Id, DropChange[] Changes);

public sealed record DropSaveResult(int Id, bool Success, string Message);

/// <summary>Client to server (the hotkey): this item never drops, or drops again. The server looks the item up itself, as
/// the client does not know a unique's name.</summary>
/// <param name="Held">It is on the cursor; otherwise in <paramref name="InventoryId"/>, under the mouse.</param>
/// <param name="Path">Its base item's metadata path.</param>
public sealed record DropItemRequest(int Id, bool Held, uint InventoryId, uint ItemId, string Path);

/// <summary>Server to client: what became of it, and the value it has now.</summary>
public sealed record DropItemAnswer(int Id, bool Success, string Message, DropChange? Change = null);

/// <summary>Client to server: what a loot filter goes by for this row, which the client does not know from its name.</summary>
public sealed record DropFilterRequest(int Id, string Group, string Key);

/// <summary>Server to client: the row's item, a unique once for each base it has; none for a row that is no item.</summary>
/// <param name="Others">For a unique: the other uniques of its bases, which a filter cannot tell from it.</param>
public sealed record DropFilterAnswer(int Id, string Group, string Key, FilterItem[] Items, string[] Others);

/// <summary>Client to server: what to do with the players' presets.</summary>
/// <param name="Action">One of <see cref="PresetAction"/>.</param>
/// <param name="Changes">For Save: the changes not saved yet, which go into the preset on top of the server's chances.</param>
/// <param name="Replace">For Save: the player agreed to replace a preset of that name.</param>
public sealed record DropPresetRequest(int Id, string Action, string Name = "", DropChange[]? Changes = null, bool Replace = false);

public static class PresetAction
{
    public const string List = "list", Save = "save", Load = "load", Delete = "delete";
}

/// <summary>Server to client: how it went, and the presets there are now; after Load what the preset holds instead.</summary>
public sealed record DropPresetAnswer(int Id, string Action, bool Success, string Message, string Name, PresetInfo[]? Presets, DropChange[]? Values = null);
