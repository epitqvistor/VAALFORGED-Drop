using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The settings as the tab sees them: every number in percent, by group and key. Free of game types.</summary>
public static class DropSettings
{
    // Stored as fractions (1 is 100%), by the most each may be in percent; the other groups are stored in percent.
    static readonly Dictionary<string, double> Fractions = new(StringComparer.Ordinal) { ["maps"] = 100, ["quantity"] = 1000 };

    static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["normal"] = "Normal monster", ["magic"] = "Magic monster", ["rare"] = "Rare monster", ["unique"] = "Unique monster",
        ["boss"] = "Map boss", ["chests"] = "Maps kept from chests", ["nightmare1"] = "Nightmare, 1 Voidstone",
        ["nightmare2"] = "Nightmare, 2 Voidstones", ["nightmare3"] = "Nightmare, 3 Voidstones", ["nightmare4"] = "Nightmare, 4 Voidstones",
        ["items"] = "All items", ["rarity"] = "Item rarity", ["gold"] = "Gold", ["maps"] = "Maps", ["scarabs"] = "Scarabs",
        ["cards"] = "Divination cards", ["currency"] = "Currency share", ["equipment"] = "Equipment share", ["gems"] = "Gem share",
        ["flasks"] = "Flask share",
    };

    public static DropEntry[] Entries(JsonObject values, JsonObject defaults)
    {
        var list = new List<DropEntry>();
        foreach (var (group, node) in values)
            foreach (var (key, value) in node as JsonObject ?? [])
            {
                double now = Shown(group, value!.GetValue<double>());
                // A unique the settings do not list by default is as usual.
                double stock = defaults[group]?[key] is JsonNode d ? Shown(group, d.Deserialize<double>()) : group == UniqueSorts.Items ? 100 : now;
                list.Add(new(group, key, Fractions.ContainsKey(group) ? Labels.GetValueOrDefault(key, key)
                    : group == "cardTiers" ? DropEditor.CardTierNames.GetValueOrDefault(key, key)
                    : group == UniqueSorts.Tiers ? UniqueSorts.TierNames.GetValueOrDefault(key, key) : key, now, stock));
            }
        return [.. list];
    }

    /// <summary>What a preset of these values holds: every chance that is not at its default.</summary>
    public static DropChange[] Differences(JsonObject values, JsonObject defaults) =>
        [.. Entries(values, defaults).Where(e => e.Value != e.Default).Select(e => new DropChange(e.Group, e.Key, e.Value))];

    /// <summary>The values with the changes made, or why they are refused.</summary>
    /// <param name="unique">Whether the server knows a unique of this name: those the settings do not list yet can be set too.</param>
    public static string? Apply(JsonObject values, IReadOnlyList<DropChange>? changes, Func<string, bool>? unique = null)
    {
        if (changes is not { Count: > 0 and <= 2000 }) return "There is nothing to save.";
        foreach (var change in changes)
        {
            if (change is null || change.Group is null || change.Key is null
                || values[change.Group] is not JsonObject group
                || !group.ContainsKey(change.Key) && !(change.Group == UniqueSorts.Items && unique?.Invoke(change.Key) == true)) return "The mod does not have one of these chances; nothing was saved.";
            if (!double.IsFinite(change.Value) || change.Value < 0 || change.Value > DropEditor.MaxOf(change.Group))
                return $"{change.Key} is outside its limits; nothing was saved.";
            group[change.Key] = Fractions.ContainsKey(change.Group) ? Clean(change.Value / 100) : change.Value;
        }
        return null;
    }

    static readonly string[] ItemGroups = ["currency", "tainted", "chisels", "astrolabes", "embers", "ichors", "bosses",
        DropEditor.ScarabWeights, DropEditor.CardWeights];

    /// <summary>The setting an item has a chance of its own in; null when it has none. Every unique has one, listed or not.</summary>
    public static (string Group, string Key)? PlaceOf(JsonObject values, string name, bool unique)
    {
        if (unique) return (UniqueSorts.Items, name);
        foreach (string group in ItemGroups)
            if (values[group] is JsonObject items && items.ContainsKey(name)) return (group, name);
        return null;
    }

    /// <summary>Turns an item off, or one that is off back to its default.</summary>
    public static DropChange Toggled(JsonObject values, JsonObject defaults, string group, string key) =>
        new(group, key, ValueOf(values, group, key) > 0 ? 0 : defaults[group]?[key]?.Deserialize<double>() ?? (group == UniqueSorts.Items ? 100 : 0));

    /// <summary>A value as set; 100 for a unique the settings do not list.</summary>
    public static double ValueOf(JsonObject values, string group, string key) =>
        values[group]?[key]?.Deserialize<double>() ?? (group == UniqueSorts.Items ? 100 : 0);

    static double Shown(string group, double value) => Fractions.ContainsKey(group) ? Clean(value * 100) : value;

    // 0.016 * 100 is 1.6, not 1.6000000000000001.
    static double Clean(double v) => (double)Math.Round((decimal)v, 20);
}
