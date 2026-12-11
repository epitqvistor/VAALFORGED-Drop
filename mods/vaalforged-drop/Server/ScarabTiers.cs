using System.Collections.Concurrent;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The scarab tiers (world.db, vaalforged_scarab_tiers) and the two-stage roll: a tier by its share, then the
/// server's own pick among that tier's scarabs, by their own weights, drop levels and area stats. Nothing to do with the rarity of the item.</summary>
public sealed class ScarabTiers
{
    public const string Table = "vaalforged_scarab_tiers";
    public static readonly string[] Names = ["Common", "Uncommon", "Rare", "Mythic", "Extreme"];

    sealed record Scarab(string Id, int DropLevel, double Weight, string Tier);
    sealed record Level(List<(string Tier, double Share, List<Scarab> Scarabs)> Tiers, List<Scarab> All);

    readonly List<Scarab> _scarabs = [];
    readonly Dictionary<string, string> _tiers = new(StringComparer.Ordinal);
    readonly IReadOnlyDictionary<string, double> _shares;
    readonly ConcurrentDictionary<int, Level> _levels = new();

    /// <summary>What is wrong with the classification; with anything here the tiers are not used.</summary>
    public List<string> Errors { get; } = [];
    public int Count => _scarabs.Count;

    /// <param name="active">The scarabs that can drop: id, name, drop level, weight.</param>
    /// <param name="rows">The classification: id, tier.</param>
    public ScarabTiers(IEnumerable<(string Id, string Name, int DropLevel, double Weight)> active, IEnumerable<(string Id, string Tier)> rows,
        IReadOnlyDictionary<string, double> shares, Func<string, bool>? obtainable = null)
    {
        _shares = shares;
        foreach (var (id, tier) in rows)
        {
            string? name = Names.FirstOrDefault(n => n.Equals(tier, StringComparison.OrdinalIgnoreCase));
            if (name is null) Errors.Add($"{id}: '{tier}' is not a tier");
            else if (!_tiers.TryAdd(id, name)) Errors.Add($"{id} is in two tiers");
        }
        foreach (var (id, name, level, weight) in active)
        {
            if (_tiers.TryGetValue(id, out string? tier)) _scarabs.Add(new(id, level, weight, tier));
            else Errors.Add($"{name} ({id}) has no tier");
        }
        // Ruthless drops fewer scarabs than the table lists; a scarab nothing drops may not be listed.
        var known = _scarabs.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in _tiers.Keys)
            if (!known.Contains(id) && obtainable?.Invoke(id) != true) Errors.Add($"{id} does not drop");
    }

    public string? TierOf(string id) => _tiers.GetValueOrDefault(id);

    public string Summary => string.Join(", ", Names.Select(n => $"{_scarabs.Count(s => s.Tier == n)} {n}"));

    /// <summary>Picks the tier of a kill's scarabs and leaves only its scarabs any weight. A tier with none at this level
    /// takes no part. Returns the tier, null when there is none to pick.</summary>
    /// <param name="others">Scarabs other mods added to the pool: each keeps the chance it had in the whole pool.</param>
    public string? Roll(DropWeights weights, int level, IEnumerable<string> others, Random rng)
    {
        if (Errors.Count > 0) return null;
        var at = _levels.GetOrAdd(level, MakeLevel);
        var open = at.Tiers.Where(t => t.Scarabs.Any(s => weights.Item(s.Id) > 0)).Select(t => (Value: t.Tier, Weight: t.Share)).ToList();
        if (DropMath.Pick(open, _ => true, rng) is not { } tier) return null;
        double all = 0, kept = 0;
        foreach (var scarab in at.All)
        {
            double weight = scarab.Weight * weights.Item(scarab.Id);
            all += weight;
            if (scarab.Tier == tier) kept += weight;
            else weights.Items[scarab.Id] = 0;
        }
        foreach (string other in others)
            if (TierOf(other) is null && all > 0) weights.Items[other] = weights.Item(other) * kept / all;
        return tier;
    }

    Level MakeLevel(int level)
    {
        var all = _scarabs.Where(s => s.DropLevel <= level).ToList();
        return new([.. Names.Select(n => (n, _shares.GetValueOrDefault(n), all.Where(s => s.Tier == n).ToList())).Where(t => t.Item2 > 0 && t.Item3.Count > 0)], all);
    }
}
