using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The mod's own defaults, and the player's values on them. An update keeps the settings.json that was installed:
/// the names and defaults of the older version stay in it, so that file does not say what this version's defaults are. The
/// copy built into the mod does. Free of game types.</summary>
public static class DropDefaults
{
    /// <summary>The settings.json of this version, as built into the assembly.</summary>
    public static JsonObject Declared()
    {
        using var file = typeof(DropDefaults).Assembly.GetManifestResourceStream("settings.json")
            ?? throw new InvalidOperationException("settings.json is not built into the mod");
        return JsonNode.Parse(file)!.AsObject();
    }

    /// <summary>The defaults a settings.json declares, in the shape of the values.</summary>
    public static JsonObject Of(JsonObject declared)
    {
        var result = new JsonObject();
        foreach (var (name, d) in declared["settings"]!.AsObject())
            result[name] = d!["type"]!.GetValue<string>() == "group"
                ? new JsonObject(d["settings"]!.AsObject().Select(s => KeyValuePair.Create(s.Key, s.Value!["default"]?.DeepClone())))
                : d["default"]!.DeepClone();
        return result;
    }

    /// <summary>The values in the shape of this version: what the player set, on <paramref name="own"/> defaults. A value that
    /// is the default of the <paramref name="installed"/> file is not the player's, names this version does not have are
    /// left out (but for single uniques: the server knows more of them than the file lists), and the old chances of single uniques become their rates (<see cref="UniqueSorts.FromOld"/>).</summary>
    public static JsonObject Upgrade(JsonObject values, JsonObject installed, JsonObject own)
    {
        var result = own.DeepClone().AsObject();
        foreach (var (name, stock) in own)
        {
            if (stock is not JsonObject group) { if (Set(values[name], installed[name])) result[name] = values[name]!.DeepClone(); continue; }
            var (from, file) = (values[name] as JsonObject, installed[name] as JsonObject);
            foreach (var (key, _) in group)
                if (Set(from?[key], file?[key])) result[name]![key] = from![key]!.DeepClone();
        }
        foreach (var (key, value) in values[UniqueSorts.Items] as JsonObject ?? [])
            if (result[UniqueSorts.Items] is JsonObject uniques && !uniques.ContainsKey(key) && value is not null
                && UniqueSorts.Own(value.Deserialize<double>()) && Set(value, installed[UniqueSorts.Items]?[key])) uniques[key] = value.DeepClone();
        foreach (var (key, value) in values[UniqueSorts.Tiers] as JsonObject ?? [])
            if (Set(value, installed[UniqueSorts.Tiers]?[key]) && UniqueSorts.FromOld(UniqueSorts.Tiers, key, value!.GetValue<double>()) is { } rate
                && result[UniqueSorts.Items]?[rate.Key] is { } now && now.GetValue<double>() == 100) result[UniqueSorts.Items]![rate.Key] = rate.Value;
        return result;
    }

    static bool Set(JsonNode? value, JsonNode? stock) => value is not null && !JsonNode.DeepEquals(value, stock);
}
