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
public sealed record DropEntry(string Group, string Key, string Label, double Value, double Default);

/// <summary>Server to client: every chance, or why not.</summary>
public sealed record DropState(int Id, bool Success, bool CanEdit, string Message, DropEntry[] Entries, bool FreeMode = false);

public sealed record DropChange(string Group, string Key, double Value);

/// <summary>Client to server: use the mod's own loot, or (free mode) the player's chances. A <see cref="DropState"/> answers.</summary>
public sealed record DropModeRequest(int Id, bool FreeMode);

/// <summary>Client to server: save these chances.</summary>
public sealed record DropSaveRequest(int Id, DropChange[] Changes);

public sealed record DropSaveResult(int Id, bool Success, string Message);
