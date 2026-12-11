using GameServer.Core.Protocol.Instance;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The uniques that drop anywhere, by the server's own table: boss, league and encounter uniques are not in it.
/// A tier is picked first, then one of its uniques that can drop at the level.</summary>
internal sealed class UniquePool
{
    sealed record Entry(UniqueCatalog.Definition Definition, bool Atlas, double Weight);

    readonly UniqueCatalog _catalog;
    readonly ItemDrops _drops;
    readonly ItemCatalog _items;
    readonly List<Entry>[] _tiers = [.. Enumerable.Range(0, 6).Select(_ => new List<Entry>())];
    readonly double[] _shares = new double[6];
    readonly Dictionary<uint, string> _names = [];

    public int Count => _tiers.Sum(t => t.Count);
    /// <summary>The names in the settings that are not uniques that drop anywhere.</summary>
    public List<string> Unknown { get; } = [];

    /// <param name="shares">"Tier 2" to "Tier 5": the share of the whole tier; any other name: the share of that T0 or T1
    /// unique. The T0 and T1 uniques without a share of their own are Tier 2.</param>
    public UniquePool(UniqueCatalog catalog, ItemDrops drops, ItemCatalog items, IReadOnlyDictionary<string, double> shares)
    {
        (_catalog, _drops, _items) = (catalog, drops, items);
        var named = shares.Where(s => !s.Key.StartsWith("Tier ", StringComparison.Ordinal))
            .ToDictionary(s => UniqueCatalog.NameKey(s.Key), s => s.Value, StringComparer.OrdinalIgnoreCase);
        for (int tier = 2; tier <= 5; tier++) _shares[tier] = shares.GetValueOrDefault($"Tier {tier}");
        var all = _catalog.All.Where(d => !d.EncounterOnly && !d.Corrupted && !d.Name.StartsWith("Replica ", StringComparison.Ordinal)
                && _drops.UniqueWeight(d.Name) > 0 && items.Find(d.BaseTypeId) is { Supported: true } type && type.Id == d.BaseTypeId
                && type.Class is not ("Map" or "MapKey") && (ItemDrops.Droppable(type) || UniqueOnlyBases.Any(type.Id.EndsWith)))
            .GroupBy(d => UniqueCatalog.NameKey(d.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var unique in all)
        {
            string label = _drops.UniqueTierOf(unique.First().Name);
            if (label.Length != 2 || label[0] != 'T' || label[1] is < '0' or > '5') continue;
            int tier = label[1] - '0';
            bool listed = named.Remove(unique.Key, out double share);
            // A listed unique is rarer than the tiers: T0 if the server has it there, else T1.
            if (listed) _shares[tier = Math.Min(tier, 1)] += share;
            else tier = Math.Max(tier, 2);
            int bases = unique.Count();
            foreach (var d in unique)
            {
                _tiers[tier].Add(new(d, items.Find(d.BaseTypeId)!.Tags.Contains("atlas_base_type"), (listed ? share : 1) / bases));
                if (_catalog.NameWord(d) is uint word) _names[word] = unique.Key;
            }
        }
        Unknown.AddRange(named.Keys);
    }

    // Bases only uniques have: the server drops those too (ItemDrops.BuildUniqueIndex).
    static readonly string[] UniqueOnlyBases = ["/MirrorRing", "/FlaskHybrid6", "/Quiver14", "/BowM2"];

    /// <summary>The name of a unique of this pool, or null for any other item.</summary>
    public string? NameOf(Item item)
    {
        if (item.Rarity == ItemRarity.Unique)
            foreach (uint word in item.NameWords)
                if (_names.TryGetValue(word, out string? name)) return name;
        return null;
    }

    public ItemDrops.Drop? Roll(int level, int itemLevel, bool inMap, Random rng)
    {
        double at = rng.NextDouble() * _shares.Sum();
        int first = 5;
        for (int i = 0; i < 6; i++)
            if (_shares[i] > 0 && (at -= _shares[i]) < 0) { first = i; break; }
        // A tier with nothing for the level: the next more common one.
        for (int tier = first; tier < 6; tier++)
        {
            var fit = _tiers[tier].Where(e => e.Weight > 0 && (inMap || !e.Atlas) && _drops.IsDropEligibleUnique(e.Definition, level))
                .Select(e => (e, e.Weight)).ToList();
            if (DropMath.Pick(fit, _ => true, rng) is not { } chosen) continue;
            if (_catalog.Create(chosen.Definition with { ItemLevel = (byte)Math.Clamp(itemLevel, 1, 100) }, rng) is not { } item
                || _items.ByHash(item.TypeHash) is not { } type) return null;
            return new(UniqueCatalog.WithUniqueSockets(item, type, _items, rng, naturalDropSockets: true) with { Identified = false }, type);
        }
        return null;
    }
}
