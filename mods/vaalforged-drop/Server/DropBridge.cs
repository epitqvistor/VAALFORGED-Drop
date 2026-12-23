using System.Text;
using System.Text.Json;
using GameServer.Core.Protocol.Instance;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The server end of the tab's channel. Every other channel's messages are left to their mods.</summary>
internal sealed class DropBridge(Func<Player, DropStateRequest, DropState> onState, Func<Player, DropSaveRequest, DropSaveResult> onSave,
    Func<Player, DropModeRequest, DropState> onMode, Func<Player, DropPresetRequest, DropPresetAnswer> onPreset,
    Func<Player, DropItemRequest, DropItemAnswer> onItem, Func<Player, DropFilterRequest, DropFilterAnswer> onFilter, Action<string> onError)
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
                await SendStateAsync(player, onState(player, state)).ConfigureAwait(false);
            else if (type == nameof(DropSaveRequest) && JsonSerializer.Deserialize<DropSaveRequest>(json, Json) is { } save)
                await SendAsync(player, nameof(DropSaveResult), onSave(player, save)).ConfigureAwait(false);
            else if (type == nameof(DropModeRequest) && JsonSerializer.Deserialize<DropModeRequest>(json, Json) is { } mode)
                await SendStateAsync(player, onMode(player, mode)).ConfigureAwait(false);
            else if (type == nameof(DropPresetRequest) && JsonSerializer.Deserialize<DropPresetRequest>(json, Json) is { } preset)
                await SendAsync(player, nameof(DropPresetAnswer), onPreset(player, preset)).ConfigureAwait(false);
            else if (type == nameof(DropItemRequest) && JsonSerializer.Deserialize<DropItemRequest>(json, Json) is { } item)
                await SendAsync(player, nameof(DropItemAnswer), onItem(player, item)).ConfigureAwait(false);
            else if (type == nameof(DropFilterRequest) && JsonSerializer.Deserialize<DropFilterRequest>(json, Json) is { } filter)
                await SendAsync(player, nameof(DropFilterAnswer), onFilter(player, filter)).ConfigureAwait(false);
        }
        catch (JsonException) { /* a damaged request: the tab reports that no answer came */ }
        return true;
    }

    /// <summary>Sends the state in as many parts as a message's 64 KB needs.</summary>
    async Task SendStateAsync(Player player, DropState state)
    {
        foreach (var part in DropParts.Split(state, e => Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(e, Json))))
            await SendAsync(player, nameof(DropState), part).ConfigureAwait(false);
    }

    async Task SendAsync<T>(Player player, string type, T answer)
    {
        if (player.Closed || player.LeavingArea) return;
        byte[] frame = NmodEnvelope.Encode(DropProtocol.ChannelName, type, JsonSerializer.Serialize(answer, Json), Interlocked.Increment(ref _sequence));
        try { await Client.For(player).SendRuleset(NmodEnvelope.HostRulesetId, frame, $"0x02c9 vaalforged-drop {type}").ConfigureAwait(false); }
        catch (ArgumentOutOfRangeException ex) { onError($"the {type} answer could not be sent: {ex.Message}"); }
        catch (Exception) { /* the player left mid-send */ }
    }
}
