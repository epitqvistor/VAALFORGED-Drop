namespace Drop.Tests;

/// <summary>What the Chance, Default and Odds columns show (spec: "Chance means the same thing on every row").</summary>
public class DropEditorChanceTests
{
    // Two tiers (75 / 25) with two scarabs each; Ambush weights 30 + 10 in Common, Abyss 50 in Rare.
    static DropEntry Tier(string key, double v, double d) => new("scarabs", key, key, v, d);
    static DropEntry Scarab(string label, string tier, double w, double d) => new(DropEditor.ScarabWeights, label, label, w, d, tier);

    static DropEditor Editor(params DropEntry[] extra)
    {
        var editor = new DropEditor();
        editor.Load([Tier("Common", 75, 75), Tier("Rare", 25, 25),
            Scarab("Ambush Scarab", "Common", 30, 30), Scarab("Ambush Scarab of Potency", "Common", 10, 10),
            Scarab("Abyss Scarab", "Rare", 50, 50), Scarab("Abyss Scarab of Edifice", "Rare", 50, 50), .. extra]);
        editor.SelectGroup(Array.FindIndex(DropEditor.Groups, g => g.Id == "scarabs"));
        return editor;
    }

    static DropEntry Find(DropEditor editor, string key) =>
        editor.Entries.First(e => e.Key == key);

    [Fact]
    public void TierRow_ChanceIsItsShareOfAllTiers() => Assert.Equal(75, Editor().Chance(Find(Editor(), "Common"))!.Value, 6);

    [Fact]
    public void ScarabRow_ChanceIsTierShareTimesWeightShare()
    {
        var editor = Editor();
        Assert.Equal(75 * 30 / 40.0, editor.Chance(Find(editor, "Ambush Scarab"))!.Value, 6);
    }

    [Theory]
    [InlineData("Abyss (5)", "Abyss", 5)]
    [InlineData("Misc. (enemy) (3)", "Misc. (enemy)", 3)]
    [InlineData("Other", "Other", 0)]
    public void TypeName_IsApartFromItsCount(string label, string name, int count) =>
        Assert.Equal((name, count), DropEditor.TypeName(new DropEntry("scarabs", "#x", label, 0, 0)));

    /// <summary>The bars: types are measured against the highest type, tiers against the highest tier.</summary>
    [Fact]
    public void TopChances_AreTheHighestTypeAndTier()
    {
        var editor = Editor();
        Assert.Equal(75, editor.TopChances().Types, 6);
        Assert.Equal(75, editor.TopChances().Plain, 6);
        editor.SelectGroup(Array.FindIndex(DropEditor.Groups, g => g.Id == "bosses"));
        Assert.Equal((0, 0), editor.TopChances());
    }

    [Fact]
    public void TypeHeader_ChanceIsTheSumOfItsScarabs()
    {
        var editor = Editor();
        var ambush = new DropEntry("scarabs", "#Ambush", "Ambush", 0, 0);
        Assert.Equal(75, editor.Chance(ambush)!.Value, 6);
    }

    [Fact]
    public void Caption_HasNoChance() => Assert.Null(Editor().Chance(Editor().Visible[0]));

    [Fact]
    public void Scarabs_TiersUnderACaption_ThenTheTypesUnderTheirs()
    {
        var editor = Editor();
        Assert.Equal(["Tier chances", "Common", "Rare", "Types", "Abyss (2)", "Ambush (2)"], editor.Visible.Select(e => e.Label));
        Assert.Equal([RowKind.Caption, RowKind.Plain, RowKind.Plain, RowKind.Caption, RowKind.Type, RowKind.Type],
            editor.Visible.Select(DropEditor.KindOf));
        Assert.Equal("total 100%", editor.Note(editor.Visible[0]));
        Assert.Equal("2 types - scarabs of the type, all tiers", editor.Note(editor.Visible[3]));
    }

    [Fact]
    public void Type_OpensAndCloses_ACaptionDoesNothing()
    {
        var editor = Editor();
        var ambush = editor.Visible.First(e => e.Key == "#Ambush");
        Assert.False(editor.IsOpen(ambush));
        editor.Select(ambush);
        Assert.True(editor.IsOpen(ambush));
        Assert.Equal(2, editor.Visible.Count(e => DropEditor.KindOf(e) == RowKind.Child));
        editor.Select(ambush);
        editor.Select(editor.Visible[0]);
        Assert.Equal(6, editor.Visible.Count);
        Assert.Equal("Common", editor.Selected!.Key);
    }

    /// <summary>"Ambush (5)" opens to exactly five rows, whatever their tiers.</summary>
    [Fact]
    public void Type_NumberInItsName_IsHowManyRowsItOpensTo()
    {
        var editor = Editor(Scarab("Ambush Scarab of Hidden Compartments", "Rare", 5, 5), Scarab("Ambush Scarab of Containment", "Rare", 0, 5),
            Scarab("Ambush Scarab of Discernment", "Common", 5, 5));
        var ambush = editor.Visible.First(e => e.Key == "#Ambush");
        Assert.Equal("Ambush (5)", ambush.Label);
        editor.Select(ambush);
        Assert.Equal(5, editor.Visible.Count(e => DropEditor.KindOf(e) == RowKind.Child));
    }

    [Fact]
    public void Groups_AreInTheFiveSectionsOfThePicker()
    {
        Assert.Equal([("Currency", 7), ("Endgame", 3), ("Items", 3), ("Cards", 2), ("Global", 1)],
            DropEditor.Sections.Select(s => (s, DropEditor.Groups.Count(g => g.Section == s))));
    }

    [Theory]
    [InlineData(55, "55")]
    [InlineData(0.05, "0.05")]
    public void NumberText_IsWhatTheBoxHolds_AndParsesBack(double value, string text)
    {
        var editor = Editor();
        var common = Find(editor, "Common");
        editor.Set(common, value);
        Assert.Equal(text, editor.NumberText(common));
        Assert.Equal(value, DropEditor.Parse(text));
    }

    [Fact]
    public void DefaultChance_UsesDefaults_WhileChanceUsesChanges()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Common"), 25);   // tiers now 25 / 25
        var ambush = Find(editor, "Ambush Scarab");
        Assert.Equal(50 * 30 / 40.0, editor.Chance(ambush)!.Value, 6);
        Assert.Equal(75 * 30 / 40.0, editor.DefaultChance(ambush)!.Value, 6);
    }

    [Fact]
    public void Trend_FollowsChanceAgainstDefault()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Common"), 25);
        Assert.Equal(-1, editor.Trend(Find(editor, "Common")));
        Assert.Equal(1, editor.Trend(Find(editor, "Rare")));
        Assert.Equal(-1, editor.Trend(Find(editor, "Ambush Scarab")));   // lowered by its tier, not by itself
        Assert.Equal(0, Editor().Trend(Find(Editor(), "Rare")));
    }

    [Fact]
    public void TierAtZero_ItsScarabsNeverDrop()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Rare"), 0);
        var abyss = Find(editor, "Abyss Scarab");
        Assert.Equal(0, editor.Chance(abyss)!.Value);
        Assert.Equal("never", editor.Odds(abyss));
    }

    [Fact]
    public void WeightsAllZero_NoNaN()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Abyss Scarab"), 0);
        editor.Set(Find(editor, "Abyss Scarab of Edifice"), 0);
        Assert.Equal(0, editor.Chance(Find(editor, "Abyss Scarab"))!.Value);
    }

    [Fact]
    public void NoPool_ShareOfAllWeights()
    {
        var editor = new DropEditor();
        editor.Load([new(DropEditor.ScarabWeights, "A", "A Scarab", 30, 10), new(DropEditor.ScarabWeights, "B", "B Scarab", 10, 10)]);
        var a = editor.Entries.First(e => e.Key == "A");
        Assert.Equal(75, editor.Chance(a)!.Value, 6);
        Assert.Equal(50, editor.DefaultChance(a)!.Value, 6);
    }

    [Fact]
    public void OtherGroups_ChanceIsTheValue_DefaultTheDefault()
    {
        var editor = new DropEditor();
        editor.Load([new("bosses", "Sirus", "Sirus", 5, 2)]);
        var sirus = editor.Entries[0];
        Assert.Equal(5, editor.Chance(sirus));
        Assert.Equal(2, editor.DefaultChance(sirus));
        Assert.Equal(1, editor.Trend(sirus));
    }

    [Fact]
    public void ChangedIn_CountsWeightsUnderScarabs()
    {
        var editor = Editor();
        editor.Set(Find(editor, "Common"), 50);
        editor.Set(Find(editor, "Abyss Scarab"), 5);
        int scarabs = Array.FindIndex(DropEditor.Groups, g => g.Id == "scarabs");
        Assert.Equal(2, editor.ChangedIn(scarabs));
        Assert.Equal(0, editor.ChangedIn(0));
    }

    [Fact]
    public void Gives_TierRow_ItsScarabs_HighestFirst()
    {
        var editor = Editor();
        Assert.Equal(["Ambush Scarab", "Ambush Scarab of Potency"], editor.Gives(Find(editor, "Common")).Select(e => e.Key));
    }

    [Fact]
    public void Gives_TypeHeader_TheTypesScarabs() =>
        Assert.Equal(2, Editor().Gives(new DropEntry("scarabs", "#Abyss", "Abyss", 0, 0)).Count);

    [Fact]
    public void Gives_ScarabRow_Nothing() => Assert.Empty(Editor().Gives(Find(Editor(), "Abyss Scarab")));

    [Fact]
    public void GoTo_ClampsToThePages()
    {
        var editor = Editor();
        editor.GoTo(99, rows: 2);
        Assert.Equal(editor.Pages(2) - 1, editor.Page);
        editor.GoTo(-3, rows: 2);
        Assert.Equal(0, editor.Page);
    }
}

public class DropPagesTests
{
    static string Shown(int page, int pages) =>
        string.Join(" ", DropPages.Slots(page, pages, 7).Select(s => s.Gap ? "..." : s.Page.ToString()));

    [Fact] public void OnePage_NoPager() => Assert.Equal("", Shown(1, 1));
    [Fact] public void FewPages_AllShown() => Assert.Equal("1 2 3", Shown(2, 3));
    [Fact] public void ManyPages_Start() => Assert.Equal("1 2 3 4 5 ... 11", Shown(1, 11));
    [Fact] public void ManyPages_Middle() => Assert.Equal("1 ... 5 6 7 ... 11", Shown(6, 11));
    [Fact] public void ManyPages_End() => Assert.Equal("1 ... 7 8 9 10 11", Shown(11, 11));
}

/// <summary>Computed chances are shown short: enough digits to tell them apart, no exponent.</summary>
public class ChanceTextTests
{
    [Theory]
    [InlineData(0, "0%")]
    [InlineData(55, "55%")]
    [InlineData(18.75, "18.8%")]
    [InlineData(4.5, "4.5%")]
    [InlineData(1.875, "1.88%")]
    [InlineData(0.0238774, "0.0239%")]
    [InlineData(0.000033, "0.000033%")]
    public void ChanceText_ThreeSignificantDigits(double value, string shown) => Assert.Equal(shown, DropEditor.ChanceText(value));
}

/// <summary>Review fixes: sorting follows the Chance column; a header is never the selected row.</summary>
public class DropEditorReviewTests
{
    [Fact]
    public void SortByChance_ScarabsOfOneTypeFromTwoTiers_FollowTheirChance()
    {
        var editor = new DropEditor();
        // Ritual Scarab A: tier 90 %, weight 10 of 10 -> 90 %. Ritual Scarab B: tier 10 %, weight 50 of 50 -> 10 %.
        editor.Load([new("scarabs", "Common", "Common", 90, 90), new("scarabs", "Rare", "Rare", 10, 10),
            new(DropEditor.ScarabWeights, "A", "Ritual Scarab of A", 10, 10, "Common"),
            new(DropEditor.ScarabWeights, "B", "Ritual Scarab of B", 50, 50, "Rare")]);
        editor.SelectGroup(Array.FindIndex(DropEditor.Groups, g => g.Id == "scarabs"));
        editor.Select(editor.Visible.First(e => e.Key == "#Ritual"));   // open the type
        editor.Sort(DropEditor.SortColumn.Chance);                       // highest first
        Assert.Equal(["A", "B"], editor.Visible.Where(e => e.Group == DropEditor.ScarabWeights).Select(e => e.Key));
    }

    [Fact]
    public void Load_WithEverySectionClosed_SelectsNoHeader()
    {
        var editor = new DropEditor();
        editor.SelectGroup(Array.FindIndex(DropEditor.Groups, g => g.Id == "cardWeights"));
        editor.Load([new(DropEditor.CardWeights, "Doctor", "The Doctor", 1, 1, "T0")]);
        Assert.True(editor.Selected is null || !DropEditor.IsHeader(editor.Selected));
    }
}
