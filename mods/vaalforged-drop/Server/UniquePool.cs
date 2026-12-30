using System.Collections.Concurrent;
using GameServer.Core.Protocol.Instance;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>What the settings say about uniques: the tiers' shares with their defaults, and the types' and the uniques'
/// own rates in percent of the usual.</summary>
internal sealed record UniqueChoices(IReadOnlyDictionary<string, double> Tiers, IReadOnlyDictionary<string, double> TierDefaults,
    IReadOnlyDictionary<string, double> Types, IReadOnlyDictionary<string, double> Items);

/// <summary>The uniques that drop anywhere, by the server's own table; the boss, league and encounter uniques stand beside it.
/// By the defaults a tier is picked first, then one of its uniques that can drop at the level. The settings then make
/// each of them rarer or more common on its own: what is turned off leaves fewer uniques, not more of the others.</summary>
internal sealed class UniquePool
{
    sealed record Entry(UniqueCatalog.Definition Definition, bool Atlas, double Share, double Rate);

    /// <summary>The uniques at one level with their chances per usual unique drop; <paramref name="Amount"/> is all of them
    /// together: 1 is as many uniques as usual.</summary>
    internal sealed record Table(IReadOnlyList<(UniqueCatalog.Definition Value, double Weight)> Chances, double Amount);

    readonly UniqueCatalog _catalog;
    readonly ItemDrops _drops;
    readonly ItemCatalog _items;
    readonly List<Entry>[] _tiers = [.. Enumerable.Range(0, 6).Select(_ => new List<Entry>())];
    readonly double[] _shares = new double[6];
    readonly Dictionary<uint, string> _names = [];
    // The uniques that drop only from a source of their own (a boss, a league, a recipe), by name word and by name: the tier
    // ("Own" or "Own Tier 5"), the type and how many of their drops stay.
    readonly Dictionary<uint, string> _ownNames = [];
    readonly Dictionary<string, (string Tier, string Type, double Kept)> _own = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, (string Tier, string Type, double Rate)> _sorts = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<(int Level, bool InMap), Table> _tables = [];

    public int Count => _sorts.Count;
    /// <summary>The names in the settings that are no uniques at all.</summary>
    public List<string> Unknown { get; } = [];
    /// <summary>The uniques that drop only from a source of their own.</summary>
    public int OwnCount => _own.Count;
    /// <summary>Every unique by name: those that drop anywhere, then those with a source of their own.</summary>
    public IEnumerable<string> Names => _sorts.Keys.Concat(_own.Keys);
    /// <summary>The uniques that drop but are not in the settings: they drop as their tier and type do.</summary>
    public List<string> Unlisted { get; } = [];

    public UniquePool(UniqueCatalog catalog, ItemDrops drops, ItemCatalog items, UniqueChoices choices)
    {
        (_catalog, _drops, _items) = (catalog, drops, items);
        for (int tier = 0; tier < 6; tier++) _shares[tier] = Math.Max(0, choices.TierDefaults.GetValueOrDefault($"Tier {tier}"));
        var rates = choices.Items.ToDictionary(s => UniqueCatalog.NameKey(s.Key), s => s.Value, StringComparer.OrdinalIgnoreCase);
        double all = choices.Types.GetValueOrDefault(UniqueSorts.All, 100);
        var found = _catalog.All.Where(d => !d.EncounterOnly && !d.Corrupted && !d.Name.StartsWith("Replica ", StringComparison.Ordinal)
                && _drops.UniqueWeight(d.Name) > 0 && items.Find(d.BaseTypeId) is { Supported: true } type && type.Id == d.BaseTypeId
                && type.Class is not ("Map" or "MapKey") && (ItemDrops.Droppable(type) || UniqueOnlyBases.Any(type.Id.EndsWith)))
            .GroupBy(d => UniqueCatalog.NameKey(d.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var unique in found)
        {
            string label = _drops.UniqueTierOf(unique.First().Name);
            if (label.Length != 2 || label[0] != 'T' || label[1] is < '0' or > '5') continue;
            string tier = UniqueSorts.TierOf(unique.Key, label[1] - '0'), type = TypeOf(unique.First());
            if (!rates.Remove(unique.Key, out double rate)) { rate = 100; Unlisted.Add(unique.Key); }
            double times = UniqueSorts.Rate(choices.Tiers.GetValueOrDefault(tier), choices.TierDefaults.GetValueOrDefault(tier),
                choices.Types.GetValueOrDefault(type, 100), rate, all);
            _sorts[unique.Key] = (tier, type, times);
            int at = tier[^1] - '0', bases = unique.Count();
            foreach (var d in unique)
            {
                _tiers[at].Add(new(d, items.Find(d.BaseTypeId)!.Tags.Contains("atlas_base_type"), 1.0 / bases, times));
                if (_catalog.NameWord(d) is uint word) _names[word] = unique.Key;
            }
        }
        // Every other unique the server knows, other mods' included, has a source of its own, which rolls it.
        foreach (var unique in _catalog.All.GroupBy(d => UniqueCatalog.NameKey(d.Name), StringComparer.OrdinalIgnoreCase))
        {
            if (_sorts.ContainsKey(unique.Key) || unique.FirstOrDefault(d => items.Find(d.BaseTypeId) is not null) is not { } first) continue;
            if (!rates.Remove(unique.Key, out double rate)) rate = 100;
            string type = TypeOf(first);
            string? tier = _drops.UniqueTierOf(first.Name) is ['T', >= '0' and <= '5' and var n] ? UniqueSorts.TierOf(unique.Key, n - '0') : null;
            _own[unique.Key] = (tier is null ? UniqueSorts.OwnSource : $"{UniqueSorts.OwnSource} {tier}", type,
                UniqueSorts.Kept(tier is null ? 1 : choices.Tiers.GetValueOrDefault(tier), choices.Types.GetValueOrDefault(type, 100), rate, all,
                    choices.Types.GetValueOrDefault(UniqueSorts.Sources, 100)));
            foreach (var d in unique)
                if (_catalog.NameWord(d) is uint word) _ownNames[word] = unique.Key;
        }
        Unknown.AddRange(rates.Keys);
    }

    /// <summary>How many of the drops of this item stay, whatever gives them: 0 for a unique the settings turn off, less than
    /// 1 for one with a source of its own set rarer. Those that drop anywhere are thinned where they are rolled.</summary>
    public double Kept(Item item)
    {
        if (item.Rarity != ItemRarity.Unique) return 1;
        if (NameOf(item) is { } name) return RateOf(name) <= 0 ? 0 : 1;
        return OwnNameOf(item) is { } own ? _own[own].Kept : 1;
    }

    /// <summary>The name of any unique the server knows; null for any other item.</summary>
    public string? ListedNameOf(Item item) => NameOf(item) ?? OwnNameOf(item);

    string? OwnNameOf(Item item)
    {
        if (item.Rarity == ItemRarity.Unique)
            foreach (uint word in item.NameWords)
                if (_ownNames.TryGetValue(word, out string? name)) return name;
        return null;
    }

    /// <summary>The bases a unique comes on, and the other uniques of those bases.</summary>
    public (List<ItemCatalog.BaseType> Bases, List<string> Others) BasesOf(string name)
    {
        string key = UniqueCatalog.NameKey(name);
        bool Is(UniqueCatalog.Definition d) => UniqueCatalog.NameKey(d.Name).Equals(key, StringComparison.OrdinalIgnoreCase);
        var bases = _catalog.All.Where(Is).Select(d => _items.Find(d.BaseTypeId)).OfType<ItemCatalog.BaseType>().DistinctBy(t => t.Name).ToList();
        var names = bases.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
        return (bases, [.. _catalog.All.Where(d => !Is(d) && _items.Find(d.BaseTypeId) is { } type && names.Contains(type.Name))
            .Select(d => d.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)]);
    }

    string TypeOf(UniqueCatalog.Definition d) => UniqueSorts.TypeOfClass(_items.Find(d.BaseTypeId)!.Class) ?? UniqueSorts.Other;

    // Bases only uniques have: the server drops those too (ItemDrops.BuildUniqueIndex).
    static readonly string[] UniqueOnlyBases = ["/MirrorRing", "/FlaskHybrid6", "/Quiver14", "/BowM2"];

    /// <summary>Whether the base can drop as anything but a unique.</summary>
    public static bool DropsPlain(ItemCatalog.BaseType type) => ItemDrops.Droppable(type);

    /// <summary>The tier ("Tier 3", or "Own", or "Own Tier 3": see <see cref="UniqueSorts.OwnSource"/>) and type ("Belts") of a unique; null for no unique.</summary>
    public (string Tier, string Type)? SortOf(string name) =>
        _sorts.TryGetValue(UniqueCatalog.NameKey(name), out var sort) ? (sort.Tier, sort.Type)
        : _own.TryGetValue(UniqueCatalog.NameKey(name), out var own) ? (own.Tier, own.Type) : null;

    /// <summary>How often a unique drops against the usual (1), by the settings.</summary>
    public double RateOf(string name) => _sorts.TryGetValue(name, out var sort) ? sort.Rate : 1;

    /// <summary>The name of a unique of this pool, or null for any other item.</summary>
    public string? NameOf(Item item)
    {
        if (item.Rarity == ItemRarity.Unique)
            foreach (uint word in item.NameWords)
                if (_names.TryGetValue(word, out string? name)) return name;
        return null;
    }

    /// <summary>How many uniques drop at a level, against the usual (1).</summary>
    public double Amount(int level, bool inMap) => At(level, inMap).Amount;

    Table At(int level, bool inMap) => _tables.GetOrAdd((level, inMap), at => Make(at.Level, at.InMap));

    Table Make(int level, bool inMap)
    {
        var chances = new List<(UniqueCatalog.Definition, double)>();
        double carried = 0, amount = 0, total = _shares.Sum();
        bool any = false;
        for (int tier = 0; tier < 6 && total > 0; tier++)
        {
            double share = carried + _shares[tier] / total;
            var fit = _tiers[tier].Where(e => (inMap || !e.Atlas) && _drops.IsDropEligibleUnique(e.Definition, level)).ToList();
            // A tier with nothing for the level: the next more common one drops in its place.
            if (fit.Count == 0) { carried = share; continue; }
            (carried, any) = (0, true);
            double shares = fit.Sum(e => e.Share);
            foreach (var e in fit)
            {
                double chance = share * e.Share / shares * e.Rate;
                if (chance <= 0) continue;
                chances.Add((e.Definition, chance));
                amount += chance;
            }
        }
        // At the defaults exactly 1, whatever the sums round to. Nothing for the level: the rest goes on as usual.
        return new(chances, !any || Math.Abs(amount + carried - 1) < 1e-9 ? 1 : amount);
    }

    public ItemDrops.Drop? Roll(int level, int itemLevel, bool inMap, Random rng)
    {
        if (DropMath.Pick(At(level, inMap).Chances, _ => true, rng) is not { } chosen) return null;
        if (_catalog.Create(chosen with { ItemLevel = (byte)Math.Clamp(itemLevel, 1, 100) }, rng) is not { } item
            || _items.ByHash(item.TypeHash) is not { } type) return null;
        return new(UniqueCatalog.WithUniqueSockets(item, type, _items, rng, naturalDropSockets: true) with { Identified = false }, type);
    }
}
