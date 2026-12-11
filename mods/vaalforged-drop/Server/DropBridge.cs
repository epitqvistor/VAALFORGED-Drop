using System.Text.Json;
using GameServer.Core.Protocol.Instance;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The server end of the tab's channel. Every other channel's messages are left to their mods.</summary>
internal sealed class DropBridge(Func<Player, DropStateRequest, DropState> onState, Func<Player, DropSaveRequest, DropSaveResult> onSave,
    Func<Player, DropModeRequest, DropState> onMode)
{
    readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    long _sequence;

    public async Task<bool> HandleAsync(Player player, byte[] message)
    {
        byte row;
        byte[] payload;
        try { (row, payload) = InstanceRulesets.ReadAction(message); }
        catch (InvalidDataException) { return false; }
        if (row != NmodEnvelope.HostRulesetId || !NmodEnvelope.TryDecode(payload, out string channel, out string type, out string json)
            || !string.Equals(channel, DropProtocol.ChannelName, StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            if (type == nameof(DropStateRequest) && JsonSerializer.Deserialize<DropStateRequest>(json, Json) is { } state)
                await SendAsync(player, nameof(DropState), onState(player, state)).ConfigureAwait(false);
            else if (type == nameof(DropSaveRequest) && JsonSerializer.Deserialize<DropSaveRequest>(json, Json) is { } save)
                await SendAsync(player, nameof(DropSaveResult), onSave(player, save)).ConfigureAwait(false);
            else if (type == nameof(DropModeRequest) && JsonSerializer.Deserialize<DropModeRequest>(json, Json) is { } mode)
                await SendAsync(player, nameof(DropState), onMode(player, mode)).ConfigureAwait(false);
        }
        catch (JsonException) { /* a damaged request: the tab reports that no answer came */ }
        return true;
    }

    async Task SendAsync<T>(Player player, string type, T answer)
    {
        if (player.Closed || player.LeavingArea) return;
        byte[] frame = NmodEnvelope.Encode(DropProtocol.ChannelName, type, JsonSerializer.Serialize(answer, Json), Interlocked.Increment(ref _sequence));
        try { await Client.For(player).SendRuleset(NmodEnvelope.HostRulesetId, frame, $"0x02c9 vaalforged-drop {type}").ConfigureAwait(false); }
        catch (Exception) { /* the player left mid-send */ }
    }
}
