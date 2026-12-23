using System.Text.Json.Nodes;

namespace Drop.Tests;

/// <summary>The search over every group, hiding what never drops, and the hotkey's side of the settings.</summary>
public class SearchTests
{
    static DropEntry Row(string group, string key, double value, string? pool = null, string? type = null, double? stock = null) =>
        new(group, key, key, value, stock ?? value, pool, type);

    static DropEditor Editor(double tier5 = 60)
    {
        var editor = new DropEditor();
        editor.Load([Row("currency", "Chaos Orb", 5), Row("currency", "Orb of Transmutation", 0, stock: 20), Row("chisels", "Maven's Chisel of Avarice", 10),
            Row("quantity", "maps", 0, stock: 100),
            Row("cardTiers", "T0", 40), Row("cardTiers", "T5", tier5),
            Row("cardWeights", "Chaotic Disposition", 10, "T0"), Row("cardWeights", "The Lover", 5, "T5"), Row("cardWeights", "Rain of Chaos", 0, "T5", stock: 5),
            Row("uniques", "Tier 0", 100), Row("uniqueTypes", UniqueSorts.All, 100), Row("uniqueTypes", "Belts", 100), Row("uniqueTypes", "Rings", 100),
            Row("uniqueItems", "Headhunter", 100, "Tier 0", "Belts"), Row("uniqueItems", "Mageblood", 0, "Tier 0", "Belts", 100),
            Row("uniqueItems", "Kalandra's Touch", 0, "Tier 0", "Rings", 100)]);
        return editor;
    }

    static int Group(string id) => Array.FindIndex(DropEditor.Groups, g => g.Id == id);
    static string[] Labels(DropEditor editor) => [.. editor.Visible.Select(e => e.Label)];

    [Fact]
    public void Search_FindsInEveryGroup_UnderTheGroupsTitles()
    {
        var editor = Editor();
        editor.Seek("chao", 20);
        Assert.Equal(["Currency", "Chaos Orb", "Cards", "Chaotic Disposition", "Rain of Chaos"], Labels(editor));
        Assert.All(editor.Visible.Where(DropEditor.IsHeader), e => Assert.True(DropEditor.IsCaption(e)));
    }

    [Theory]
    [InlineData("AVARICE mavens")]
    [InlineData("  maven's   chisel ")]
    public void Search_TakesWordsInAnyOrder(string text)
    {
        var editor = Editor();
        editor.Seek(text, 20);
        Assert.Contains("Maven's Chisel of Avarice", Labels(editor));
        editor.Seek("no such thing", 20);
        Assert.Empty(editor.Visible);
    }

    [Fact]
    public void Search_AFoundRow_BringsItsGroup_AndStaysInViewAfterwards()
    {
        var editor = Editor();
        editor.Seek("lover", 2);
        editor.Click(1, 2);
        Assert.Equal(("The Lover", "cardWeights"), (editor.Selected!.Label, editor.Current.Id));
        editor.Seek("", 2);
        Assert.Contains(Enumerable.Range(0, 2), i => editor.Row(i, 2)?.Label == "The Lover");
    }

    [Fact]
    public void Search_AUniqueIsShownInItsOpenedType()
    {
        var editor = Editor();
        editor.Seek("headhunter", 20);
        editor.Click(1, 20);
        editor.Seek("", 20);
        Assert.Contains("Headhunter", Labels(editor));
    }

    [Fact]
    public void Search_LeftWithoutAClick_IsAsBefore_AndPickingAGroupEndsIt()
    {
        var editor = Editor();
        string[] before = Labels(editor);
        editor.Seek("belt", 20);
        editor.Click(1, 20); // the type opens in place, and lists no unique twice
        Assert.Equal(["Uniques", "Belts", "Headhunter", "Mageblood"], Labels(editor));
        editor.SelectGroup(Group("currency"));
        Assert.False(editor.Searching);
        Assert.Equal(before, Labels(editor));
        editor.Seek("chaos", 20);
        editor.Seek("", 20);
        Assert.Equal(before, Labels(editor));
    }

    [Fact]
    public void HideOff_LeavesOutItemsThatNeverDrop_ButTheSearchFindsThem()
    {
        var editor = Editor();
        Assert.Equal(1, editor.OffCount);
        editor.ToggleHideOff();
        Assert.Equal(["Chaos Orb"], Labels(editor));
        Assert.Equal("Show disabled (1)", editor.HideText);
        editor.Seek("transmutation", 20);
        Assert.Contains("Orb of Transmutation", Labels(editor));
        editor.Seek("", 20);
        editor.ToggleHideOff();
        Assert.Equal(2, editor.Visible.Count);
    }

    [Fact]
    public void HideOff_LeavesOutTypesWithNothingLeft_AndKeepsOtherSettings()
    {
        var editor = Editor();
        editor.ToggleHideOff();
        editor.SelectGroup(Group("uniques"));
        Assert.Contains("Belts", Labels(editor));
        Assert.DoesNotContain("Rings", Labels(editor));
        Assert.Equal(1, editor.NameOf(editor.Entries.First(e => e.Key == "Belts")).Count);
        editor.SelectGroup(Group("quantity"));
        Assert.Single(editor.Visible);
    }

    [Fact]
    public void HideOff_HidesTheCardsOfATierThatIsOff()
    {
        var editor = Editor(tier5: 0);
        editor.ToggleHideOff();
        editor.SelectGroup(Group("cardWeights"));
        Assert.Equal(["T0 Ultra rare (1)"], Labels(editor));
        editor.SelectGroup(Group("cardTiers"));
        Assert.Equal(2, editor.Visible.Count); // the tiers themselves stay
    }

    [Fact]
    public void Took_ReplacesTheValueAndAChangeNotSaved()
    {
        var editor = Editor();
        var chaos = editor.Entries.First(e => e.Key == "Chaos Orb");
        editor.Set(chaos, 9);
        editor.Took(new("currency", "Chaos Orb", 0));
        Assert.Equal((0, 0.0), (editor.PendingCount, editor.Value(editor.Entries.First(e => e.Key == "Chaos Orb"))));
    }

    static JsonObject Own => DropDefaults.Of(DropDefaults.Declared());

    [Theory]
    [InlineData("Chaos Orb", false, "currency")]
    [InlineData("House of Mirrors", false, "cardWeights")]
    [InlineData("Ritual Scarab of Wisps", false, "scarabWeights")]
    [InlineData("Orb of Dominance", false, "bosses")]
    [InlineData("Headhunter", true, "uniqueItems")]
    public void Hotkey_TurnsAnItemOff_ThenBackToItsDefault(string name, bool unique, string group)
    {
        var (values, defaults) = (Own, Own);
        Assert.Equal((group, name), DropSettings.PlaceOf(values, name, unique));
        var off = DropSettings.Toggled(values, defaults, group, name);
        Assert.Equal(0, off.Value);
        Assert.Null(DropSettings.Apply(values, [off]));
        var on = DropSettings.Toggled(values, defaults, group, name);
        Assert.Equal(defaults[group]![name]!.GetValue<double>(), on.Value);
        Assert.True(on.Value > 0);
    }

    [Fact]
    public void Hotkey_KnowsOnlyItemsWithAChanceOfTheirOwn()
    {
        Assert.Null(DropSettings.PlaceOf(Own, "Leather Belt", false));
        Assert.Null(DropSettings.PlaceOf(Own, "Headhunter", false)); // only as a unique
        Assert.Null(DropSettings.PlaceOf(Own, "items", false));      // a setting, not an item
    }
}
