using System.Collections.Concurrent;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>A tier table of world.db (vaalforged_scarab_tiers, vaalforged_card_tiers) and the two-stage roll: a tier by
/// its share, then the server's own pick among that tier's items by the settings' weights, drop levels and area rules.
/// Nothing to do with the rarity of the item.</summary>
public sealed class DropTiers
{
    public const string ScarabTable = "vaalforged_scarab_tiers", CardTable = "vaalforged_card_tiers";
    public static readonly string[] ScarabNames = ["Common", "Uncommon", "Rare", "Mythic", "Extreme"];
    public static readonly string[] CardNames = ["T0", "T1", "T2", "T3", "T4", "T5"];

    /// <param name="Want">The weight the settings give it.</param>
    sealed record Item(string Id, int DropLevel, double Weight, double Want, string Tier);
    sealed record Level(List<(string Tier, double Share, List<Item> Items)> Tiers, List<Item> All);

    readonly string[] _names;
    readonly List<Item> _items = [];
    readonly Dictionary<string, string> _tiers = new(StringComparer.Ordinal), _byName = new(StringComparer.Ordinal);
    readonly IReadOnlyDictionary<string, double> _shares;
    readonly ConcurrentDictionary<int, Level> _levels = new();

    /// <summary>What is wrong with the classification; with anything here the tiers are not used.</summary>
    public List<string> Errors { get; } = [];
    public int Count => _items.Count;

    /// <param name="names">The tiers, in order.</param>
    /// <param name="active">The items that can drop: id, name, drop level, weight.</param>
    /// <param name="rows">The classification: id, tier, name.</param>
    /// <param name="obtainable">Whether an item the table lists, but <paramref name="active"/> does not, drops at all.</param>
    /// <param name="wanted">The settings' weight per item id; an item they do not name keeps its own.</param>
    public DropTiers(string[] names, IEnumerable<(string Id, string Name, int DropLevel, double Weight)> active,
        IEnumerable<(string Id, string Tier, string Name)> rows, IReadOnlyDictionary<string, double> shares,
        Func<string, bool>? obtainable = null, IReadOnlyDictionary<string, double>? wanted = null)
    {
        _names = names;
        _shares = shares;
        foreach (var (id, tier, rowName) in rows)
        {
            _byName.TryAdd(rowName, id);
            string? name = names.FirstOrDefault(n => n.Equals(tier, StringComparison.OrdinalIgnoreCase));
            if (name is null) Errors.Add($"{id}: '{tier}' is not a tier");
            else if (!_tiers.TryAdd(id, name)) Errors.Add($"{id} is in two tiers");
        }
        foreach (var (id, name, level, weight) in active)
        {
            if (_tiers.TryGetValue(id, out string? tier)) _items.Add(new(id, level, weight, wanted?.GetValueOrDefault(id, weight) ?? weight, tier));
            else Errors.Add($"{name} ({id}) has no tier");
        }
        // Ruthless drops fewer items than the table lists; an item nothing drops may not be listed.
        var known = _items.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in _tiers.Keys)
            if (!known.Contains(id) && obtainable?.Invoke(id) != true) Errors.Add($"{id} does not drop");
    }

    public string? TierOf(string id) => _tiers.GetValueOrDefault(id);

    /// <summary>The tier of an item by the name the table gives it.</summary>
    public string? TierOfName(string name) => _byName.TryGetValue(name, out string? id) ? TierOf(id) : null;

    public string Summary => string.Join(", ", _names.Select(n => $"{_items.Count(s => s.Tier == n)} {n}"));

    /// <summary>The tiers that have an item at this level, in order.</summary>
    public IEnumerable<string> TiersAt(int level) => _levels.GetOrAdd(level, MakeLevel).Tiers.Select(t => t.Tier);

    /// <summary>Picks the tier of a kill's items and leaves only its items any weight. A tier with no item at this level,
    /// or that <paramref name="here"/> says cannot drop where the kill is, takes no part, so the pick always finds one.
    /// Returns the tier, null when there is none.</summary>
    /// <param name="others">Items other mods added to the pool: each keeps the chance it had in the whole pool.</param>
    public string? Roll(DropWeights weights, int level, IEnumerable<string> others, Random rng, Func<string, bool>? here = null)
    {
        if (Errors.Count > 0) return null;
        var at = _levels.GetOrAdd(level, MakeLevel);
        var open = at.Tiers.Where(t => t.Items.Any(s => s.Want > 0 && weights.Item(s.Id) > 0) && here?.Invoke(t.Tier) != false)
            .Select(t => (Value: t.Tier, Weight: t.Share)).ToList();
        if (DropMath.Pick(open, _ => true, rng) is not { } tier) return null;
        Keep(weights, tier, at, others);
        return tier;
    }

    /// <summary>Weights that leave only one tier's items, to ask the server whether any of them drops somewhere.</summary>
    public DropWeights Only(string tier, int level, IEnumerable<string> others)
    {
        var weights = new DropWeights();
        Keep(weights, tier, _levels.GetOrAdd(level, MakeLevel), others);
        foreach (string other in others)
            if (TierOf(other) is null) weights.Items[other] = 0;
        return weights;
    }

    void Keep(DropWeights weights, string tier, Level at, IEnumerable<string> others)
    {
        double all = 0, kept = 0;
        foreach (var item in at.All)
        {
            double factor = weights.Item(item.Id), weight = item.Want * factor;
            all += weight;
            if (item.Tier != tier) weights.Items[item.Id] = 0;
            else
            {
                kept += weight;
                // The server picks by its own weight times the factor: this makes it the settings' weight.
                if (item.Want != item.Weight) weights.Items[item.Id] = item.Weight > 0 ? factor * item.Want / item.Weight : 0;
            }
        }
        foreach (string other in others)
            if (TierOf(other) is null && all > 0) weights.Items[other] = weights.Item(other) * kept / all;
    }

    Level MakeLevel(int level)
    {
        var all = _items.Where(s => s.DropLevel <= level).ToList();
        return new([.. _names.Select(n => (n, _shares.GetValueOrDefault(n), all.Where(s => s.Tier == n).ToList())).Where(t => t.Item2 > 0 && t.Item3.Count > 0)], all);
    }
}
