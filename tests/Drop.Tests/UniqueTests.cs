using System.Text.Json;
using System.Text.Json.Nodes;

namespace Drop.Tests;

/// <summary>What settings.json declares about uniques.</summary>
static class UniqueSettings
{
    static readonly JsonElement Settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "mods", "vaalforged-drop", "settings.json")))
        .RootElement.GetProperty("settings");

    static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "mods.json"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("mods.json");
    }

    public static Dictionary<string, double> Defaults(string group) =>
        Settings.GetProperty(group).GetProperty("default").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
    public static string[] Keys(string group) => [.. Defaults(group).Keys];
    public static double Max(string group) => Settings.GetProperty(group).GetProperty("value").GetProperty("max").GetDouble();
    public static int MaxItems(string group) => Settings.GetProperty(group).GetProperty("maxItems").GetInt32();
}

/// <summary>The Uniques group: all, the tiers, then the types under their titles, each with its uniques.</summary>
public class UniqueTests
{
    static DropEntry Tier(int n, double share) => new("uniques", $"Tier {n}", UniqueSorts.TierNames[$"Tier {n}"], share, share);
    static DropEntry Type(string name) => new("uniqueTypes", name, name, 100, 100);
    static DropEntry Unique(string name, int tier, string type) => new("uniqueItems", name, name, 100, 100, $"Tier {tier}", type);

    /// <summary>T0 20 % (two belts), T5 80 % (a belt, a jewel and two rings).</summary>
    static DropEditor Editor()
    {
        var editor = new DropEditor();
        editor.Load([Tier(0, 20), Tier(5, 80), Type(UniqueSorts.All), Type("Belts"), Type("Rings"), Type("Jewels"),
            Unique("Wurm's Molt", 5, "Belts"), Unique("Mageblood", 0, "Belts"), Unique("Headhunter", 0, "Belts"),
            Unique("Ring A", 5, "Rings"), Unique("Ring B", 5, "Rings"), Unique("Jewel", 5, "Jewels")]);
        editor.SelectGroup(Array.FindIndex(DropEditor.Groups, g => g.Id == "uniques"));
        return editor;
    }

    static DropEntry Find(DropEditor editor, string key) => editor.Entries.First(e => e.Key == key);
    static double Chance(DropEditor editor, string key) => Math.Round(editor.Chance(Find(editor, key))!.Value, 6);

    [Fact]
    public void Rows_AllThenTiersThenTypesUnderTheirTitles()
    {
        var editor = Editor();
        Assert.Equal([UniqueSorts.All, "Tier chances", "T0 Ultra rare", "T5 Most common", "Jewellery", "Belts", "Rings", "Flasks and jewels", "Jewels"],
            editor.Visible.Select(e => e.Label));
        Assert.Equal([RowKind.Plain, RowKind.Caption, RowKind.Plain, RowKind.Plain, RowKind.Caption, RowKind.Type, RowKind.Type, RowKind.Caption, RowKind.Type],
            editor.Visible.Select(DropEditor.KindOf));
        Assert.Equal(("Belts", 3), editor.NameOf(Find(editor, "Belts")));
        Assert.Equal("5 uniques", editor.Note(editor.Visible[4]));
        Assert.Equal(UniqueSorts.All, editor.Selected!.Key);
    }

    static DropEntry Own(string name, string type) => new("uniqueItems", name, name, 100, 100, UniqueSorts.OwnSource, type);

    /// <summary>The belts and jewels of <see cref="Editor"/>, a belt only a boss drops, and a unique map.</summary>
    static DropEditor WithOwn()
    {
        var editor = Editor();
        editor.Load([.. editor.Entries, Type("Maps"), Own("Boss Belt", "Belts"), Own("Cortex", "Maps")]);
        return editor;
    }

    [Fact]
    public void OwnSource_StandsUnderItsOwnTitle_AndLeavesTheOthersChances()
    {
        var (plain, editor) = (Editor(), WithOwn());
        foreach (string key in new[] { UniqueSorts.All, "Tier 0", "Belts", "Headhunter" }) Assert.Equal(Chance(plain, key), Chance(editor, key));
        foreach (string type in new[] { "Belts", "Maps" }) editor.Click(editor.Visible.ToList().FindIndex(e => e.Key == type), 1000);
        Assert.Equal(["Belts", "Headhunter", "Mageblood", "Wurm's Molt", "From a boss, league or recipe", "Boss Belt", "Rings"],
            editor.Visible.Select(e => e.Label).SkipWhile(l => l != "Belts").TakeWhile(l => l != "Flasks and jewels"));
        Assert.Equal(["Maps and the rest", "Maps", "From a boss, league or recipe", "Cortex"], editor.Visible.Select(e => e.Label).TakeLast(4));
        Assert.Equal((100, "as usual"), (Chance(editor, "Cortex"), editor.Odds(Find(editor, "Cortex"))));
        Assert.Equal((100, "as usual"), (Chance(editor, "Maps"), editor.Odds(Find(editor, "Maps"))));
        Assert.Equal(Chance(plain, "Belts"), editor.TopChances().Types, 6); // the bars measure only shares
    }

    [Theory]
    [InlineData(0, 100, 100, 0)]    // its tier is off
    [InlineData(5, 100, 100, 1)]    // rarer, not off: it stays
    [InlineData(5, 100, 0, 0)]      // all with a source of their own are off
    [InlineData(5, 100, 50, 0.5)]
    [InlineData(5, 50, 50, 0.25)]
    [InlineData(5, 50, 200, 0.5)]
    [InlineData(0, 50, 0, 0.5)]     // its own rate stands above both
    public void Kept_ByTierAndSources(double tier, double item, double sources, double kept) =>
        Assert.Equal(kept, UniqueSorts.Kept(tier, 100, item, 100, sources));

    /// <summary>A tier turned off takes its boss and league uniques along; those without a tier have a row for them all.</summary>
    [Fact]
    public void TierAndSources_TurnOffUniquesWithTheirOwnSource_AndTheTabSaysWhat()
    {
        var (plain, editor) = (Editor(), Editor());
        editor.Load([.. editor.Entries, Type(UniqueSorts.Sources), Type("Maps"), new("uniqueItems", "League Belt", "League Belt", 100, 100, "Own Tier 5", "Belts"), Own("Boss Belt", "Belts")]);
        Assert.Equal([UniqueSorts.All, UniqueSorts.Sources, "Tier chances"], editor.Visible.Take(3).Select(e => e.Label));
        Assert.Equal(RowKind.Plain, DropEditor.KindOf(Find(editor, UniqueSorts.Sources)));
        Assert.Equal((100, "as usual"), (Chance(editor, UniqueSorts.Sources), editor.Odds(Find(editor, UniqueSorts.Sources))));
        foreach (string key in new[] { UniqueSorts.All, "Tier 5", "Belts" }) Assert.Equal(Chance(plain, key), Chance(editor, key));
        Assert.Equal("T5", UniqueSorts.Short("Own Tier 5"));
        Assert.Contains(Find(editor, "League Belt"), editor.Gives(Find(editor, "Tier 5")));
        Assert.Equal(2, editor.Gives(Find(editor, UniqueSorts.Sources)).Count);

        editor.Set(Find(editor, "Tier 5"), 0);
        Assert.Equal((0, "never", "Tier 5"), (Chance(editor, "League Belt"), editor.Odds(Find(editor, "League Belt")), editor.OffBy(Find(editor, "League Belt"))));
        Assert.Equal("Tier 5", editor.OffBy(Find(editor, "Ring A")));
        Assert.Equal(100, Chance(editor, "Boss Belt"));
        Assert.Null(editor.OffBy(Find(editor, "Boss Belt")));
        Assert.Null(editor.OffBy(Find(editor, "Mageblood")));

        editor.Set(Find(editor, UniqueSorts.Sources), 0);
        Assert.Equal((0, UniqueSorts.Sources), (Chance(editor, "Boss Belt"), editor.OffBy(Find(editor, "Boss Belt"))));
        editor.Set(Find(editor, "Boss Belt"), 99);
        Assert.Equal((99, null), (Chance(editor, "Boss Belt"), editor.OffBy(Find(editor, "Boss Belt"))));
        editor.Set(Find(editor, "Boss Belt"), 0);
        Assert.Null(editor.OffBy(Find(editor, "Boss Belt"))); // off by itself
        editor.Set(Find(editor, "Belts"), 0);
        Assert.Equal("Belts", editor.OffBy(Find(editor, "Mageblood")));
    }

    [Fact]
    public void OwnSource_IsThinnedByItsOwnRate_AndTurnedOffByItsTypeOrAll()
    {
        var editor = WithOwn();
        editor.Set(Find(editor, "Belts"), 50); // rarer, not off: the boss's belt stays
        Assert.Equal(100, Chance(editor, "Boss Belt"));
        editor.Set(Find(editor, "Boss Belt"), 50);
        Assert.Equal((50, "x0.5"), (Chance(editor, "Boss Belt"), editor.Odds(Find(editor, "Boss Belt"))));
        editor.Set(Find(editor, UniqueSorts.All), 0);
        Assert.Equal(50, Chance(editor, "Boss Belt")); // its own rate
        Assert.Equal((0, "never"), (Chance(editor, "Cortex"), editor.Odds(Find(editor, "Cortex"))));
        Assert.Equal((0, "never"), (Chance(editor, "Maps"), editor.Odds(Find(editor, "Maps"))));
        editor.Set(Find(editor, "Boss Belt"), 300);
        Assert.Equal(100, Chance(editor, "Boss Belt"));
        editor.Set(Find(editor, "Boss Belt"), 0);
        Assert.Equal(0, Chance(editor, "Boss Belt"));
    }

    [Theory]
    [InlineData(100, 100, 100, 1)]
    [InlineData(50, 100, 50, 1)]
    [InlineData(0, 100, 100, 0)]
    [InlineData(100, 100, 0, 0)]
    [InlineData(0, 25, 0, 0.25)]
    [InlineData(100, 200, 100, 1)]
    [InlineData(100, 0, 100, 0)]
    public void Kept_OfAUniqueWithItsOwnSource(double type, double item, double all, double kept) => Assert.Equal(kept, UniqueSorts.Kept(1, type, item, all, 100));

    /// <summary>A unique the settings do not list by default can be set, is kept over an update and is in a preset.</summary>
    [Fact]
    public void AnUnlistedUnique_IsSetSavedAndKept()
    {
        static JsonObject Declared() => DropDefaults.Of(DropDefaults.Declared());
        var (values, defaults) = (Declared(), Declared());
        var off = DropSettings.Toggled(values, defaults, UniqueSorts.Items, "Cortex");
        Assert.Equal(0, off.Value);
        Assert.NotNull(DropSettings.Apply(values, [off]));
        Assert.NotNull(DropSettings.Apply(values, [new("currency", "Cortex", 1)], _ => true));
        Assert.Null(DropSettings.Apply(values, [off], name => name == "Cortex"));
        Assert.Equal([off], DropSettings.Differences(values, defaults));
        var upgraded = DropDefaults.Upgrade(values, Declared(), Declared());
        Assert.Equal(0, DropSettings.ValueOf(upgraded, UniqueSorts.Items, "Cortex"));
        Assert.Equal(100, DropSettings.Toggled(upgraded, defaults, UniqueSorts.Items, "Cortex").Value);
        values[UniqueSorts.Items]!["Cortex"] = 100;
        Assert.False(DropDefaults.Upgrade(values, Declared(), Declared())[UniqueSorts.Items]!.AsObject().ContainsKey("Cortex"));
    }

    [Fact]
    public void AType_OpensToItsUniquesRarestFirst_AndIsTheRowToEdit()
    {
        var editor = Editor();
        editor.Click(5, 20);
        Assert.Equal(["Headhunter", "Mageblood", "Wurm's Molt"], editor.Visible.Where(e => DropEditor.KindOf(e) == RowKind.Child).Select(e => e.Key));
        Assert.Equal("Belts", editor.Selected!.Key);
        editor.Click(5, 20);
        Assert.DoesNotContain(editor.Visible, e => DropEditor.KindOf(e) == RowKind.Child);
        Assert.Equal("Belts", editor.Selected!.Key);
    }

    [Fact]
    public void Defaults_AddUpToAll()
    {
        var editor = Editor();
        Assert.Equal(100, Chance(editor, UniqueSorts.All));
        Assert.Equal("as usual", editor.Odds(Find(editor, UniqueSorts.All)));
        Assert.Equal((20, 80), (Chance(editor, "Tier 0"), Chance(editor, "Tier 5")));
        Assert.Equal((40, 40, 20), (Chance(editor, "Belts"), Chance(editor, "Rings"), Chance(editor, "Jewels")));
        Assert.Equal((10, 20), (Chance(editor, "Mageblood"), Chance(editor, "Wurm's Molt")));
        Assert.All(editor.Entries, e => Assert.Equal(0, editor.Trend(e)));
    }

    /// <summary>The players' complaint: a type can be turned off, and nothing else gets more common for it.</summary>
    [Fact]
    public void ATypeTurnedOff_NeverDrops_AndLeavesTheOthersAsTheyAre()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Belts"), 0);
        Assert.Equal((0, 0, 0), (Chance(editor, "Belts"), Chance(editor, "Mageblood"), Chance(editor, "Wurm's Molt")));
        Assert.Equal("never", editor.Odds(Find(editor, "Mageblood")));
        Assert.Equal((40, 20, 20), (Chance(editor, "Rings"), Chance(editor, "Ring A"), Chance(editor, "Jewels")));
        Assert.Equal(60, Chance(editor, UniqueSorts.All));
        Assert.Equal("x0.6", editor.Odds(Find(editor, UniqueSorts.All)));
        Assert.Equal((-1, 0), (editor.Trend(Find(editor, "Mageblood")), editor.Trend(Find(editor, "Ring A"))));
    }

    [Fact]
    public void Rates_OfAllATierATypeAndAUnique_Multiply()
    {
        var editor = Editor();
        editor.Set(Find(editor, UniqueSorts.All), 50);
        editor.Set(Find(editor, "Tier 0"), 40);
        editor.Set(Find(editor, "Belts"), 50);
        editor.Set(Find(editor, "Mageblood"), 1000);
        Assert.Equal(10 * 0.5 * 2 * 0.5 * 10, Chance(editor, "Mageblood"));
        Assert.Equal(10 * 0.5 * 2 * 0.5, Chance(editor, "Headhunter"));
        Assert.Equal(20 * 0.5, Chance(editor, "Ring A"));
        Assert.Equal(4, editor.ChangedIn(editor.GroupIndex));
    }

    [Fact]
    public void AUniqueSetToItsOwnRate_DropsWhenItsTierTypeOrAllIsOff()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Tier 5"), 0);
        Assert.Equal(0, Chance(editor, "Wurm's Molt"));
        editor.Set(Find(editor, "Wurm's Molt"), 200);
        Assert.Equal(80 / 4.0 * 2, Chance(editor, "Wurm's Molt"));   // as if its tier were as usual
        Assert.Equal(0, Chance(editor, "Ring A"));                     // the rest of the tier stays off
        Assert.Equal(80 / 4.0 * 2, Chance(editor, "Tier 5"));
        editor.Set(Find(editor, "Belts"), 0);
        editor.Set(Find(editor, UniqueSorts.All), 0);
        Assert.Equal(80 / 4.0 * 2, Chance(editor, "Wurm's Molt"));
        Assert.Equal(0, Chance(editor, "Mageblood"));
        editor.Set(Find(editor, "Wurm's Molt"), 0);
        Assert.Equal(0, Chance(editor, "Wurm's Molt"));
    }

    [Fact]
    public void TheServersRate_AUniqueOfItsOwnBeatsAZero()
    {
        Assert.Equal(0, UniqueSorts.Rate(0, 10, 100, 100, 100));
        Assert.Equal(0.5, UniqueSorts.Rate(0, 10, 0, 50, 0), 9);
        Assert.Equal(0.25, UniqueSorts.Rate(5, 10, 100, 50, 100), 9);   // a tier set but not off still counts
        Assert.Equal(0, UniqueSorts.Rate(10, 10, 100, 0, 100));
        Assert.Equal(0, UniqueSorts.Rate(10, 10, 0, 100, 100));
    }

    [Fact]
    public void Limits_AreTheSettingsOwn()
    {
        foreach (string group in new[] { "uniques", "uniqueTypes", "uniqueItems" }) Assert.Equal(UniqueSettings.Max(group), DropEditor.MaxOf(group));
        var editor = Editor();
        editor.Set(Find(editor, "Mageblood"), 5e7);
        editor.Set(Find(editor, "Tier 0"), 500);
        Assert.Equal((1_000_000, 100), (editor.Value(Find(editor, "Mageblood")), editor.Value(Find(editor, "Tier 0"))));
    }

    [Fact]
    public void Gives_TheUniquesOfATierOrAType()
    {
        var editor = Editor();
        Assert.Equal(["Headhunter", "Mageblood"], editor.Gives(Find(editor, "Tier 0")).Select(e => e.Key));
        Assert.Equal("Wurm's Molt", editor.Gives(Find(editor, "Belts"))[0].Key);
        Assert.Empty(editor.Gives(Find(editor, "Mageblood")));
        Assert.Equal("unique", editor.ItemWord);
    }

    [Fact]
    public void Sort_OrdersTheTypesAndWhatTheyOpen()
    {
        var editor = Editor();
        editor.Click(5, 20);
        editor.Set(Find(editor, "Rings"), 1000);
        editor.Sort(DropEditor.SortColumn.Chance);
        Assert.Equal([UniqueSorts.All, "Tier chances", "T5 Most common", "T0 Ultra rare", "Jewellery", "Rings", "Belts", "Wurm's Molt"], editor.Visible.Take(8).Select(e => e.Label));
        Assert.Equal(400, editor.TopChances().Types, 6);
        Assert.Equal(80 * (20 + 400 + 20) / 80.0, editor.TopChances().Plain, 6); // the tiers only, not "All uniques"
    }

    [Fact]
    public void NoUniquesFromTheServer_ATierIsWhatItIsSetTo()
    {
        var editor = new DropEditor();
        editor.Load([Tier(0, 1), Tier(5, 99)]);
        Assert.Equal(99, Chance(editor, "Tier 5"));
        editor.SelectGroup(Array.FindIndex(DropEditor.Groups, g => g.Id == "uniques"));
        Assert.Equal(3, editor.Visible.Count);
    }

    // ---- what settings.json declares ----

    [Fact]
    public void Settings_HaveEveryTierAndTypeOnce_AndRoomToSaveThemAll()
    {
        Assert.Equal(UniqueSorts.TierNames.Keys, UniqueSettings.Keys("uniques"));
        Assert.Equal(UniqueSorts.Families.SelectMany(f => f.Types).Append(UniqueSorts.All).Append(UniqueSorts.Sources).Order(), UniqueSettings.Keys("uniqueTypes").Order());
        Assert.Equal(100, UniqueSettings.Defaults("uniques").Values.Sum(), 2);
        Assert.All(UniqueSettings.Defaults("uniqueItems").Concat(UniqueSettings.Defaults("uniqueTypes")), d => Assert.Equal(100, d.Value));
        Assert.Equal(675, UniqueSettings.Keys("uniqueItems").Length);
        foreach (string group in new[] { "uniques", "uniqueTypes", "uniqueItems" }) Assert.True(UniqueSettings.Keys(group).Length <= UniqueSettings.MaxItems(group));
    }

    [Theory]
    [InlineData("Two Hand Axe", "Axes")]
    [InlineData("Warstaff", "Staves")]
    [InlineData("Rune Dagger", "Daggers")]
    [InlineData("AbyssJewel", "Jewels")]
    [InlineData("Currency", null)]
    public void Classes_HaveTheirType(string itemClass, string? type)
    {
        Assert.Equal(type, UniqueSorts.TypeOfClass(itemClass));
        if (type is not null) Assert.Contains(type, UniqueSorts.Families.SelectMany(f => f.Types));
    }

    [Fact]
    public void Tiers_TheChaseUniquesByName_TheRestAsTheServerHasThem()
    {
        Assert.Equal("Tier 0", UniqueSorts.TierOf("Mageblood", 0));
        Assert.Equal("Tier 1", UniqueSorts.TierOf("Tidebreaker", 1));
        Assert.Equal("Tier 2", UniqueSorts.TierOf("Soul Ascension", 1));
        Assert.Equal("Tier 4", UniqueSorts.TierOf("Wurm's Molt", 4));
        Assert.Equal("T4", UniqueSorts.Short("Tier 4"));
    }

    // ---- presets and settings of 0.18.0 and before ----

    [Fact]
    public void AnOldPreset_ItsMagebloodChanceIsARateNow()
    {
        var (_, values, error) = DropPresets.Parse("[uniques]\nMageblood = 0.0055556\nTidebreaker = 0\nTier 5 = 20\nHeadhunter = 0.00055556\n");
        Assert.Null(error);
        Assert.Equal([new("uniqueItems", "Mageblood", 1000), new("uniqueItems", "Tidebreaker", 0), new("uniques", "Tier 5", 20), new DropChange("uniqueItems", "Headhunter", 100)], values);
    }

    [Fact]
    public void APresetThatSaysBoth_TheRateCounts()
    {
        var values = DropPresets.Parse("[uniques]\nMageblood = 0.0055556\n[uniqueItems]\nMageblood = 250\n").Values;
        Assert.Equal([new DropChange("uniqueItems", "Mageblood", 250)], values);
    }

    [Fact]
    public void APreset_FillsTheTable()
    {
        var editor = Editor();
        Assert.Equal((3, 0), editor.UsePreset(DropPresets.Parse("[uniqueTypes]\nBelts = 0\nAll uniques = 50\n[uniqueItems]\nRing A = 300\n").Values));
        Assert.Equal((0, 30), (Chance(editor, "Belts"), Chance(editor, "Ring A")));
    }
}

/// <summary>An update keeps the installed settings.json and adds to it, so the older version's names and defaults are in it.</summary>
public class UpgradeTests
{
    static JsonObject Own => DropDefaults.Of(DropDefaults.Declared());

    /// <summary>The upgrade of values as the server has them: read back from text.</summary>
    static JsonObject Upgrade(JsonObject values, JsonObject installed) => Read(DropDefaults.Upgrade(Read(values), Read(installed), Own));
    static JsonObject Read(JsonObject o) => JsonNode.Parse(o.ToJsonString())!.AsObject();
    static void Same(JsonObject expected, JsonObject got) => Assert.True(JsonNode.DeepEquals(Read(expected), got));

    /// <summary>The installed defaults after 0.18.0 was updated: the names are among the tiers.</summary>
    static JsonObject Merged()
    {
        var merged = Own;
        (merged["uniques"]!["Mageblood"], merged["uniques"]!["Tidebreaker"]) = (0.00055556, 0.00588235);
        merged["currency"]!["Divine Orb"] = 77;
        return merged;
    }

    [Fact]
    public void NothingSet_IsThisVersionsDefaults() =>
        Same(Own, Upgrade(Merged(), Merged()));

    [Fact]
    public void WhatThePlayerSet_Stays_AndAnOldChanceBecomesARate()
    {
        var values = Merged();
        (values["freeMode"], values["uniques"]!["Tier 5"], values["uniques"]!["Mageblood"], values["uniqueTypes"]!["Belts"], values["maps"]!["boss"]) =
            (true, 20, 0.0055556, 0, 0.5);
        var expected = Own;
        (expected["freeMode"], expected["uniques"]!["Tier 5"], expected["uniqueItems"]!["Mageblood"], expected["uniqueTypes"]!["Belts"], expected["maps"]!["boss"]) =
            (true, 20, 1000, 0, 0.5);
        Same(expected, Upgrade(values, Merged()));
    }

    [Fact]
    public void SettingsSavedBeforeThereWereTypes_AreFilledIn()
    {
        var values = Own;
        values["uniques"] = new JsonObject { ["Tier 2"] = 1, ["Tier 3"] = 8, ["Headhunter"] = 0 };
        values.Remove("uniqueTypes");
        values.Remove("uniqueItems");
        var expected = Own;
        expected["uniqueItems"]!["Headhunter"] = 0;
        Same(expected, Upgrade(values, Own));
    }
}
