namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The uniques as the settings and the tab sort them: a tier says how rare one is, a type what it is. Free of
/// game types.</summary>
public static class UniqueSorts
{
    /// <summary>The settings: each tier's share, each type's rate and each unique's, the rates in percent of the usual.</summary>
    public const string Tiers = "uniques", Types = "uniqueTypes", Items = "uniqueItems";

    /// <summary>The rate of every unique at once; it is with the types.</summary>
    public const string All = "All uniques";

    /// <summary>The rate of every unique with a source of its own (<see cref="OwnSource"/>) at once; it is with the types too.</summary>
    public const string Sources = "Boss/league uniques";

    /// <summary>In place of a tier: the unique drops only from a source of its own (a boss, a league, a recipe), which rolls it
    /// itself. The settings can turn it off or make it rarer there, not more common. One the server has in a tier says it too
    /// ("Own Tier 5"): that tier turned off turns it off.</summary>
    public const string OwnSource = "Own";

    public static bool HasOwnSource(string? tier) => tier?.StartsWith(OwnSource, StringComparison.Ordinal) == true;

    /// <summary>The tier that turns a unique off: "Tier 5" of "Tier 5" and of "Own Tier 5", null for "Own".</summary>
    public static string? SwitchOf(string? tier) => !HasOwnSource(tier) ? tier : tier!.Length > OwnSource.Length ? tier[(OwnSource.Length + 1)..] : null;

    /// <summary>The types of what is no equipment: unique maps, and the rest (fragments, contracts, relics, fishing rods).</summary>
    public const string Maps = "Maps", Other = "Other";

    /// <summary>The tiers by their key in the settings, the rarest first, as the tab names them.</summary>
    public static readonly Dictionary<string, string> TierNames = new(StringComparer.Ordinal)
    {
        ["Tier 0"] = "T0 Ultra rare", ["Tier 1"] = "T1 Very rare", ["Tier 2"] = "T2 Rare",
        ["Tier 3"] = "T3 Uncommon", ["Tier 4"] = "T4 Common", ["Tier 5"] = "T5 Most common",
    };

    /// <summary>"Tier 3" as a unique's row says it: "T3"; nothing for one without a tier.</summary>
    public static string Short(string tier) => tier == OwnSource ? "" : tier.Length > 0 ? $"T{tier[^1]}" : "";

    /// <summary>The types under the titles the tab has them.</summary>
    public static readonly (string Title, string[] Types)[] Families =
    [
        ("Jewellery", ["Amulets", "Belts", "Rings"]),
        ("Armour", ["Body armours", "Boots", "Gloves", "Helmets", "Quivers", "Shields"]),
        ("Weapons", ["Axes", "Bows", "Claws", "Daggers", "Maces", "Sceptres", "Staves", "Swords", "Wands"]),
        ("Flasks and jewels", ["Flasks", "Jewels", "Tinctures"]),
        ("Maps and the rest", [Maps, Other]),
    ];

    /// <summary>The type of an item class ("Two Hand Axe" is one of the Axes), or null for a class no type has.</summary>
    public static string? TypeOfClass(string itemClass) => itemClass switch
    {
        "Amulet" => "Amulets",
        "Belt" => "Belts",
        "Ring" => "Rings",
        "Body Armour" => "Body armours",
        "Boots" => "Boots",
        "Gloves" => "Gloves",
        "Helmet" => "Helmets",
        "Quiver" => "Quivers",
        "Shield" => "Shields",
        "One Hand Axe" or "Two Hand Axe" => "Axes",
        "Bow" => "Bows",
        "Claw" => "Claws",
        "Dagger" or "Rune Dagger" => "Daggers",
        "One Hand Mace" or "Two Hand Mace" => "Maces",
        "Sceptre" => "Sceptres",
        "Staff" or "Warstaff" => "Staves",
        "One Hand Sword" or "Thrusting One Hand Sword" or "Two Hand Sword" => "Swords",
        "Wand" => "Wands",
        "LifeFlask" or "ManaFlask" or "HybridFlask" or "UtilityFlask" or "UtilityFlaskCritical" => "Flasks",
        "Jewel" or "AbyssJewel" => "Jewels",
        "Tincture" => "Tinctures",
        "Map" or "MapKey" => Maps,
        _ => null,
    };

    /// <summary>The T0 and the T1 uniques. The rest of the server's T0 and T1 count as Tier 2.</summary>
    static readonly string[]
        UltraRare = ["Mageblood", "Headhunter", "Kalandra's Touch", "Defiance of Destiny", "The Squire", "Bino's Kitchen Knife", "Bloodseeker",
            "Divinarius", "Ephemeral Edge", "Essentia Sanguis", "Jiquani's Potential", "Lioneye's Glare", "Marohi Erqi", "Rakiata's Dance",
            "Soul Taker", "Varunastra", "Voltaxic Rift"],
        VeryRare = ["Abberath's Hooves", "Arakaali's Fang", "Dialla's Malefaction", "Eclipse Solaris", "Garukhan's Flight", "Gruthkul's Pelt",
            "Kitava's Feast", "Light of Lunaris", "Martyr of Innocence", "Ralakesh's Impatience", "Ryslatha's Coil", "Shade of Solaris",
            "Sin's Rebirth", "The Brine Crown", "Tidebreaker", "Tukohama's Fortress", "Zerphi's Last Breath"];

    static readonly HashSet<string> T0 = new(UltraRare, StringComparer.OrdinalIgnoreCase), T1 = new(VeryRare, StringComparer.OrdinalIgnoreCase);

    /// <summary>The tier of a unique the server has in its tier <paramref name="serverTier"/> (0 to 5).</summary>
    public static string TierOf(string name, int serverTier) => $"Tier {(T0.Contains(name) ? 0 : T1.Contains(name) ? 1 : Math.Max(2, serverTier))}";

    /// <summary>How often a unique drops against the usual: its tier's share against that tier's default, times the rates.
    /// A unique set to a rate of its own (anything but 100) stands above a tier, a type or "All uniques" turned off
    /// (0): for it the one turned off counts as usual, so a single unique can still drop when the rest of its tier
    /// cannot. A unique set to 0 never drops.</summary>
    public static double Rate(double tierShare, double tierDefault, double type, double item, double all)
    {
        if (tierDefault <= 0 || item <= 0) return 0;
        if (Own(item))
        {
            if (tierShare <= 0) tierShare = tierDefault;
            if (type <= 0) type = 100;
            if (all <= 0) all = 100;
        }
        return tierShare / tierDefault * (type / 100) * (item / 100) * (all / 100);
    }

    /// <summary>How many of the drops of a unique with a source of its own stay (1: all). Its own rate and that of all such uniques
    /// (<paramref name="sources"/>) thin it; above 100 is as 100. Its tier, its type or "All uniques" count only when turned off
    /// (0). A rate of its own stands above everything turned off.</summary>
    /// <param name="tier">Its tier's share; anything above 0 for one without a tier.</param>
    public static double Kept(double tier, double type, double item, double all, double sources)
    {
        if (item <= 0 || !Own(item) && (tier <= 0 || type <= 0 || all <= 0 || sources <= 0)) return 0;
        return Math.Min(1, item / 100) * (sources <= 0 ? 1 : Math.Min(1, sources / 100));
    }

    /// <summary>Whether a unique's rate is its own: set to anything but the usual 100.</summary>
    public static bool Own(double item) => Math.Abs(item - 100) > 1e-9;

    /// <summary>Until 0.18.0 the T0 and T1 uniques had chances of their own among the tiers. A preset or settings from then
    /// say the same with a rate: ten times that chance is 1000%.</summary>
    public static DropChange? FromOld(string group, string key, double value)
    {
        if (group != Tiers || (T0.Contains(key) ? 0.00055556 : T1.Contains(key) ? 0.00588235 : 0) is not (> 0 and var usual)) return null;
        double rate = double.Parse((value / usual * 100).ToString("G4", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);
        return new(Items, key, Math.Clamp(rate, 0, DropEditor.MaxOf(Items)));
    }
}
