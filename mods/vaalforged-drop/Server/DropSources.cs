/// <summary>Which bosses each boss currency of settings.json comes from (MonsterVarieties ids, exact).</summary>
static class DropSources
{
    const string M = "Metadata/Monsters/";
    const string Shaper = M + "AtlasBosses/TheShaperBoss";
    const string Elder = M + "AtlasBosses/TheElder/TheElder", UberElder = M + "AtlasBosses/TheElder/TheElderUber";
    const string Maven = M + "MavenBoss/MavenBrainBoss";
    const string Catarina1 = M + "LeagueBetrayal/BetrayalCatarina1", Catarina2 = M + "LeagueBetrayal/BetrayalCatarina2";
    const string Exarch = M + "AtlasInvaders/CleansingMonsters/CleansingBoss", Eater = M + "AtlasInvaders/ConsumeMonsters/ConsumeBoss";
    public const string BlackStar = M + "AtlasInvaders/BlackStarMonsters/BlackStarBoss", InfiniteHunger = M + "AtlasInvaders/DoomMonsters/DoomBoss_";

    /// <summary>Global drops the server's currency table lacks, by BaseItemTypes id, with the area level they start at.
    /// The mod adds them to the currency pool.</summary>
    public static readonly Dictionary<string, int> AddedCurrency = new(StringComparer.Ordinal)
    {
        [ScryingOrb] = 78,
        [PantheonCatalog.CurrencyDivineVesselId] = 68,
        ["Metadata/Items/Currency/ReflectiveMist"] = 68,
        ["Metadata/Items/Currency/HarvestSeedFaridun"] = 68,
        ["Metadata/Items/Currency/CurrencyDuplicateShattered"] = 68,
    };
    public const string ScryingOrb = "Metadata/Items/Currency/CurrencyScryingOrb";

    /// <summary>Added currency the server also drops from monsters on its own (world.db drop_currency_sources, GlobalRare),
    /// about one in 2,000 currency drops for Reflecting Mist: the mod takes those away and gives it its own chance.</summary>
    public static readonly HashSet<string> OwnedCurrency = new(StringComparer.Ordinal) { "Metadata/Items/Currency/ReflectiveMist" };
    public const string StackedDeck = "Metadata/Items/DivinationCards/DivinationCardDeck";

    static string[] Conqueror(string id, string first) =>
        [M + "AtlasExiles/" + first, M + $"AtlasExiles/{id}Apparition", M + $"AtlasExiles/{id}ApparitionUber"];

    /// <summary>By item name. Exclusive: no other monster's own drops contain it.</summary>
    public static readonly (string Item, string[] Bosses, bool Exclusive)[] Bosses =
    [
        ("Veiled Exalted Orb", [Catarina1, Catarina2], false),
        ("Veiled Chaos Orb", [Catarina1, Catarina2], false),
        ("Shaper's Exalted Orb", [Shaper, UberElder], false),
        ("Elder's Exalted Orb", [Elder, UberElder], false),
        ("Crusader's Exalted Orb", Conqueror("AtlasExile1", "AtlasExile1"), false),
        ("Redeemer's Exalted Orb", Conqueror("AtlasExile2", "AtlasExile2_"), false),
        ("Hunter's Exalted Orb", Conqueror("AtlasExile3", "AtlasExile3"), false),
        ("Warlord's Exalted Orb", Conqueror("AtlasExile4", "AtlasExile4"), false),
        ("Awakener's Orb", [M + "AtlasExiles/AtlasExile5"], false),
        ("Orb of Dominance", [Maven], false),
        ("Refracting Fog", [Maven], false),
        ("Exceptional Eldritch Ember", [Exarch], false),
        ("Exceptional Eldritch Ichor", [Eater], false),
        ("Orb of Conflict", [BlackStar, InfiniteHunger], true),
        ("Eldritch Chaos Orb", [Exarch, Eater, BlackStar, InfiniteHunger], false),
        ("Eldritch Exalted Orb", [Exarch, Eater, BlackStar, InfiniteHunger], false),
        ("Eldritch Orb of Annulment", [Exarch, Eater, BlackStar, InfiniteHunger], false),
        ("Orb of Remembrance", [M + "AtlasMemory/IgnoranceBoss/IgnoranceBoss", M + "AtlasMemory/IgnoranceBoss/IgnoranceBossUBER"], false),
        ("Orb of Unravelling", [M + "AtlasMemory/BenevolenceBoss", M + "AtlasMemory/BenevolenceBossUBER"], false),
        ("Orb of Intention", [M + "AtlasMemory/AngerBoss", M + "AtlasMemory/AngerBossUBER"], false),
    ];
}
