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
    /// <param name="Usual">The weight it has at the defaults.</param>
    sealed record Item(string Id, int DropLevel, double Weight, double Want, double Usual, string Tier);
    sealed record Level(List<(string Tier, double Share, List<Item> Items)> Tiers, List<Item> All);

    readonly string[] _names;
    readonly List<Item> _items = [];
    readonly Dictionary<string, string> _tiers = new(StringComparer.Ordinal), _byName = new(StringComparer.Ordinal);
    readonly IReadOnlyDictionary<string, double> _shares, _usualShares;
    readonly ConcurrentDictionary<int, Level> _levels = new();

    /// <summary>What is wrong with the classification; with anything here the tiers are not used.</summary>
    public List<string> Errors { get; } = [];
    /// <summary>Items of the table the server does not drop now (it turned them off): left out, the rest works.</summary>
    public List<string> NotDropping { get; } = [];
    /// <summary>Items the server drops that the table does not know (a newer server's): they drop by the server's weight.</summary>
    public List<string> Untiered { get; } = [];
    readonly List<(string Id, int DropLevel, double Weight)> _untiered = [];
    public int Count => _items.Count;

    /// <param name="names">The tiers, in order.</param>
    /// <param name="active">The items that can drop: id, name, drop level, weight.</param>
    /// <param name="rows">The classification: id, tier, name.</param>
    /// <param name="obtainable">Whether an item the table lists, but <paramref name="active"/> does not, drops at all.</param>
    /// <param name="wanted">The settings' weight per item id; an item they do not name keeps its own.</param>
    /// <param name="usualShares">The shares at the defaults, for <see cref="RollAlone"/>.</param>
    /// <param name="usual">The weight per item id at the defaults, for <see cref="RollAlone"/>.</param>
    public DropTiers(string[] names, IEnumerable<(string Id, string Name, int DropLevel, double Weight)> active,
        IEnumerable<(string Id, string Tier, string Name)> rows, IReadOnlyDictionary<string, double> shares,
        Func<string, bool>? obtainable = null, IReadOnlyDictionary<string, double>? wanted = null,
        IReadOnlyDictionary<string, double>? usualShares = null, IReadOnlyDictionary<string, double>? usual = null)
    {
        _names = names;
        (_shares, _usualShares) = (shares, usualShares ?? shares);
        foreach (var (id, tier, rowName) in rows)
        {
            _byName.TryAdd(rowName, id);
            string? name = names.FirstOrDefault(n => n.Equals(tier, StringComparison.OrdinalIgnoreCase));
            if (name is null) Errors.Add($"{id}: '{tier}' is not a tier");
            else if (!_tiers.TryAdd(id, name)) Errors.Add($"{id} is in two tiers");
        }
        foreach (var (id, name, level, weight) in active)
        {
            if (_tiers.TryGetValue(id, out string? tier)) _items.Add(new(id, level, weight, wanted?.GetValueOrDefault(id, weight) ?? weight,
                usual?.GetValueOrDefault(id, weight) ?? weight, tier));
            else
            {
                Untiered.Add(name);
                _untiered.Add((id, level, weight));
            }
        }
        // Ruthless drops fewer items than the table lists, and a newer server may have turned some off.
        var known = _items.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in _tiers.Keys)
            if (!known.Contains(id) && obtainable?.Invoke(id) != true) NotDropping.Add(id);
    }

    public string? TierOf(string id) => _tiers.GetValueOrDefault(id);

    /// <summary>The tier of an item by the name the table gives it.</summary>
    public string? TierOfName(string name) => _byName.TryGetValue(name, out string? id) ? TierOf(id) : null;

    public string Summary => string.Join(", ", _names.Select(n => $"{_items.Count(s => s.Tier == n)} {n}"));

    /// <summary>Picks the tier of a kill's items and leaves only its items any weight. A tier with no item at this level,
    /// takes no part, so the pick always finds one.
    /// Returns the tier, null when there is none.</summary>
    /// <param name="others">Items other mods added to the pool: each keeps the chance it had in the whole pool.</param>
    public string? Roll(DropWeights weights, int level, IEnumerable<string> others, Random rng)
    {
        if (Errors.Count > 0) return null;
        var at = _levels.GetOrAdd(level, MakeLevel);
        var open = at.Tiers.Where(t => t.Items.Any(s => s.Want > 0 && weights.Item(s.Id) > 0))
            .Select(t => (Value: t.Tier, Weight: t.Share)).ToList();
        if (DropMath.Pick(open, _ => true, rng) is not { } tier) return null;
        Keep(weights, tier, at, others.Concat(_untiered.Select(u => u.Id)).Distinct());
        return tier;
    }

    /// <summary>The items the server can drop somewhere, as it answers itself: each one it picks is taken out and it is
    /// asked again, until it has none left.</summary>
    /// <param name="ask">The server's pick with the weights given: an item's id, or null.</param>
    public HashSet<string> Here(int level, IEnumerable<string> others, Func<DropWeights, string?> ask)
    {
        var weights = new DropWeights();
        foreach (string other in others) weights.Items[other] = 0;
        var here = new HashSet<string>(StringComparer.Ordinal);
        while (ask(weights) is { } id && here.Add(id)) weights.Items[id] = 0;
        return here;
    }

    /// <summary>As <see cref="Roll"/>, but each item stands alone: its chance is its weight and its tier's share against
    /// the defaults' totals, so one made rarer or turned off leaves fewer items, not more of the others, and one made
    /// more common comes on top. The kill's number of cards is scaled to match. Returns the tier, null when there is
    /// none.</summary>
    /// <param name="here">The items that can drop where the kill is (<see cref="Here"/>).</param>
    /// <param name="others">Items other mods added to the pool, with their weights: they keep their chance too.</param>
    public string? RollAlone(DropWeights weights, int level, IReadOnlySet<string> here, IReadOnlyCollection<(string Id, double Weight)> others, Random rng)
    {
        if (Errors.Count > 0) return null;
        var all = _levels.GetOrAdd(level, MakeLevel).All;
        var tiers = _names.Select(n => (Tier: n, Items: all.Where(s => s.Tier == n && here.Contains(s.Id)).ToList())).ToList();
        double shares = tiers.Where(t => t.Items.Any(s => s.Usual > 0)).Sum(t => Math.Max(0, _usualShares.GetValueOrDefault(t.Tier)));
        double usual = all.Sum(s => s.Usual);
        // Nothing drops here at the defaults: the server's own pick stays.
        if (shares <= 0 || usual <= 0) return null;

        var chances = new List<(string Value, double Weight)>();
        foreach (var (tier, items) in tiers)
        {
            double of = items.Sum(s => s.Usual);
            // Only items that are off at the defaults: against the whole tier.
            if (of <= 0) of = all.Where(s => s.Tier == tier).Sum(s => s.Usual);
            if (of > 0) chances.Add((tier, Math.Max(0, _shares.GetValueOrDefault(tier)) / shares * items.Sum(s => s.Want * weights.Item(s.Id)) / of));
        }
        double amount = chances.Sum(c => c.Weight);
        var added = others.Where(o => TierOf(o.Id) is null).Concat(_untiered.Where(u => u.DropLevel <= level && here.Contains(u.Id)).Select(u => (u.Id, u.Weight))).ToList();
        double foreign = added.Sum(o => o.Weight * weights.Item(o.Id)) / usual;
        weights.Cards *= (amount + foreign) / (1 + foreign);
        string? picked = DropMath.Pick(chances, _ => true, rng);
        double kept = 0;
        foreach (var item in all)
        {
            double factor = weights.Item(item.Id);
            if (item.Tier == picked && here.Contains(item.Id)) kept += item.Want * factor;
            weights.Items[item.Id] = item.Tier == picked && item.Weight > 0 ? factor * item.Want / item.Weight : 0;
        }
        if (picked is not null)
            foreach (string id in added.Select(o => o.Id).Distinct()) weights.Items[id] = weights.Item(id) * kept / (amount * usual);
        return picked;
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
