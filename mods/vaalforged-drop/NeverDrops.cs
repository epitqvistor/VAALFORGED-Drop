namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>Which scarabs or cards the settings turn off: by their own weight, or because their tier is off. It asks the
/// settings alone, so it holds for what the tier roll never sees (the campaign, containers, league rewards).</summary>
/// <param name="weights">The weight per item name.</param>
/// <param name="shares">The share per tier.</param>
public sealed class NeverDrops(IReadOnlyDictionary<string, double> weights, IReadOnlyDictionary<string, double> shares)
{
    /// <summary>Whether the settings name the item at all: another mod's scarab or card is none of theirs.</summary>
    public bool Lists(string name) => weights.ContainsKey(name);

    /// <param name="tier">The item's tier; null when it is not known, and then only its own weight counts.</param>
    public bool Is(string name, string? tier) => weights.TryGetValue(name, out double weight)
        && (weight <= 0 || tier is not null && shares.TryGetValue(tier, out double share) && share <= 0);

    /// <summary>The currency the settings turn off: each at 0, and a whole group (tainted, chisels) with every one at 0. One of
    /// a group at 0 is not in it: another of the group drops in its place.</summary>
    public static HashSet<T> Currency<T>(IEnumerable<(T Item, double Weight)> currency, params IEnumerable<IReadOnlyCollection<(T Item, double Weight)>> groups) =>
        [.. currency.Concat(groups.Where(g => g.All(e => e.Weight <= 0)).SelectMany(g => g)).Where(e => e.Weight <= 0).Select(e => e.Item)];
}
