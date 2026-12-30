using System.Text;

namespace Drop.Tests;

/// <summary>Static checks of the tab's three .ui files: the game rejects a whole window for one bad line.</summary>
public class DropLayoutTests
{
    static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "mods.json"))) dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException("mods.json");
        }
    }

    static string Layout(string kind)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(Root, "mods", "vaalforged-drop", "client-assets", "Metadata", "UI", "Mods",
            "vaalforged-drop", $"DropTab{kind}.ui"));
        Assert.True(bytes.Length > 2 && bytes[0] == 0xFF && bytes[1] == 0xFE, "UTF-16LE with BOM");
        return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
    }

    public static TheoryData<string> Kinds => new("Wide", "Compact", "Small");

    static string[] Ids(string kind) =>
        [.. Layout(kind).Split("\r\n").Select(l => l.Trim()).Where(l => l.StartsWith("id = ")).Select(l => l[5..^1])];

    /// <summary>Every control DropTab looks up by a fixed id (rows and gives rows are counted, not named).</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Layout_HasEveryControlTheCodeLooksFor(string kind)
    {
        string[] ids = Ids(kind);
        string[] wanted = ["pick_button", "pick_value", "pick_dot", "pick_count", "pick_popup", "list_title", "list_hint", "item_title", "help",
            "item_caption", "item_value", "item_line", "search_box", "search_box_edge", "search_hint", "search_clear_button", "hide_off_button", "hide_off_label", "number_box", "number_box_edge", "number_hint", "status_value", "row_0_button", "row_0_name",
            "row_0_note", "row_0_line", "row_0_closed", "row_0_open", "row_0_up_own", "row_0_down_own", "row_0_up", "row_0_down",
            "row_0_rule_1", "row_0_rule_2", "row_0_chance", "row_0_default", "row_0_odds", "page_prev_button", "page_next_button",
            "page_0_button", "page_0_label", "page_0_highlight", "mode_default_button", "mode_free_highlight",
            "presets_button", "presets_popup", "presets_close_button", "preset_name", "preset_save_button", "preset_save_label", "preset_message",
            "preset_0_row", "preset_0_name", "preset_0_author", "preset_0_changes", "preset_0_load_button", "preset_0_delete_button",
            "preset_0_delete_label", "presets_page_prev_button", "presets_page_0_button",
            .. new[] { "sort_chance", "sort_default", "sort_odds", "div10", "div2", "minus", "plus", "mul2", "mul10", "paste",
                "zero", "default", "undo", "reset_all", "save" }.Select(n => n + "_button"),
            "filter_caption", "filter_name", "filter_sample", "filter_plain", "filter_state", "filter_look", "filter_note",
            "filter_show_button", "filter_hide_button", "filter_reset_button"];
        Assert.Empty(wanted.Except(ids));
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Layout_EveryControl_IsInsideItsParent(string kind)
    {
        var sizes = new Stack<(float W, float H)>();
        float[] at = [];
        string id = "";
        static float[] Pair(string l) => [.. l[(l.IndexOf('=') + 1)..^1].Split(',').Select(float.Parse)];
        foreach (string l in Layout(kind).Split("\r\n").Select(l => l.Trim()))
        {
            if (l.StartsWith("id = ")) id = l[5..^1];
            else if (l.StartsWith("location = ")) at = Pair(l);
            else if (l.StartsWith("size = "))
            {
                float[] size = Pair(l);
                if (sizes.TryPeek(out var parent))
                    Assert.True(at[0] >= 0 && at[1] >= 0 && at[0] + size[0] <= parent.W && at[1] + size[1] <= parent.H, id);
                sizes.Push((size[0], size[1]));
            }
            else if (l == "end") sizes.Pop();
        }
    }

    /// <summary>The picker lists every group, under its section.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Picker_NamesEveryGroup(string kind)
    {
        string text = Layout(kind);
        string Caption(string id)
        {
            int at = text.IndexOf($"id = {id};", StringComparison.Ordinal);
            Assert.True(at >= 0, id);
            int from = text.IndexOf("text = \"", at, StringComparison.Ordinal) + 8;
            return text[from..text.IndexOf('"', from)];
        }
        Assert.Equal(DropEditor.Groups.Select(g => g.Title), DropEditor.Groups.Select((_, i) => Caption($"pick_{i}_label")));
        Assert.Equal(DropEditor.Sections, DropEditor.Sections.Select((_, i) => Caption($"pick_head_{i}")));
    }

    /// <summary>The sizes the code places things with are the layout's own.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void DropLayout_HasTheFilesSizes(string kind)
    {
        string[] lines = [.. Layout(kind).Split("\r\n").Select(l => l.Trim())];
        float[] Of(string id, string what)
        {
            int at = Array.IndexOf(lines, $"id = {id};");
            string line = lines.Skip(at).First(l => l.StartsWith(what + " = ", StringComparison.Ordinal));
            return [.. line[(what.Length + 3)..^1].Split(',').Select(float.Parse)];
        }
        var l = DropLayout.For(kind);
        Assert.Equal([l.RowWidth, l.RowHeight], Of("row_0_button", "size"));
        Assert.Equal([l.NameLeft, 0f], Of("row_0_name", "location"));
        Assert.Equal([l.NameWidth, l.RowHeight], Of("row_0_name", "size"));
        Assert.Equal([l.ChanceLeft, 0f], Of("row_0_chance", "location"));
        Assert.Equal([l.ChanceWidth, l.RowHeight], Of("row_0_chance", "size"));
        Assert.Equal([l.ChanceLeft, l.RowHeight - DropLayout.MeterFoot], Of("row_0_meter", "location"));
        Assert.Equal([l.ChanceWidth, DropLayout.MeterHeight], Of("row_0_meter", "size"));
        Assert.Equal([l.DetailWidth, DropLayout.ValueHeight], [Of("detail_panel", "size")[0], Of("item_value", "size")[1]]);
        Assert.Equal([DropLayout.Inset, DropLayout.ValueTop], Of("item_value", "location"));
        Assert.Equal([l.PickWidth, DropLayout.PickHeight], Of("pick_button", "size"));
        Assert.Equal(l.PanelHeight, Of("detail_panel", "size")[1]);
        Assert.Equal([DropLayout.PagerEach(l.ListWidth), DropLayout.PagerHeight], Of("page_0_button", "size"));
        Assert.Equal([DropLayout.Inset, DropLayout.SampleTop], Of("filter_sample", "location"));
        Assert.Equal([l.DetailWidth - 2 * DropLayout.Inset, DropLayout.SampleHeight], Of("filter_sample", "size"));
        foreach (var (name, colours) in new[] { ("fill", DropLayout.SampleFills), ("edge", DropLayout.SampleEdges) })
        {
            Assert.DoesNotContain($"id = filter_{name}_{colours.Length};", lines);
            for (int i = 0; i < colours.Length; i++)
                Assert.Contains($"background_colour = argb( 255, {colours[i] >> 16}, {colours[i] >> 8 & 255}, {colours[i] & 255} );",
                    lines.Skip(Array.IndexOf(lines, $"id = filter_{name}_{i};")).TakeWhile(x => x != "end"));
        }
        Assert.Equal(l.FilterCaptionWidth, Of("filter_caption", "size")[0]);
        // The Small layout has no room for "What this gives".
        if (kind != "Small") Assert.Equal(DropLayout.PagerEach(l.DetailWidth), Of("gives_page_prev_button", "size")[0]);
        Assert.Equal([l.PresetsWidth, l.PresetsHeight], Of("presets_popup", "size"));
        Assert.Equal([l.PresetColumns.Name - 16f, l.PresetColumns.Author - 8f, l.PresetColumns.Changes - 8f],
            [Of("preset_0_name", "size")[0], Of("preset_0_author", "size")[0], Of("preset_0_changes", "size")[0]]);
        // Left of the detail panel, whose text box it must not cover.
        Assert.True(Of("presets_popup", "location")[0] + l.PresetsWidth <= l.ListWidth);
        Assert.Equal(l.PanelHeight - DropLayout.PagerFoot, Of("page_0_button", "location")[1]);
        Assert.Equal(l.ListWidth, Of("list_panel", "size")[0]);
        if (kind != "Small") Assert.Equal(l.GivesNameWidth, Of("gives_0_name", "size")[0]);
    }

    /// <summary>A type, its scarabs and a plain row start at different places, so a list of them is not one block.</summary>
    [Fact]
    public void Names_AreIndentedByKind()
    {
        var l = DropLayout.For("Wide");
        Assert.True(l.NameLeftOf(RowKind.Plain) < l.NameLeftOf(RowKind.Type) && l.NameLeftOf(RowKind.Type) < l.NameLeftOf(RowKind.Child));
    }

    /// <summary>0.17.0 gave a type's name just the room it was thought to need, and the game broke "Domination" and
    /// "T3 Uncommon" in two: every name now has the same column, with a quarter to spare.</summary>
    [Theory]
    [InlineData("Wide")]
    [InlineData("Compact")]
    [InlineData("Small")]
    public void TypeNames_FitTheirColumnWithRoomToSpare(string kind)
    {
        var l = DropLayout.For(kind);
        foreach (string name in DropEditor.CardTierNames.Values.Concat(["Domination", "Influencing", "Cartography", "Misc. (enemy)", "Horned (enemy)"]))
            Assert.True(DropText.Line(name, "NormalSC") * (kind == "Small" ? 1f : 1.2f) <= l.TypeNameWidth, $"{name}: {DropText.Line(name, "NormalSC")}");
        // The count fits before the chance.
        Assert.True(l.NameLeftOf(RowKind.Type) + l.TypeNameWidth + DropText.Line(l.TypeCount(192, "scarab"), "SmallNormalSC") <= l.ChanceLeft);
    }

    /// <summary>The longest scarab names fit next to their chance, indented.</summary>
    [Theory]
    [InlineData("Wide")]
    [InlineData("Compact")]
    public void ScarabNames_FitTheirColumn(string kind)
    {
        var l = DropLayout.For(kind);
        const string longest = "Ambush Scarab of Hidden Compartments";
        Assert.True(DropText.Line(longest, "NormalSC") <= l.NameLeft + l.NameWidth - l.NameLeftOf(RowKind.Child), $"{DropText.Line(longest, "NormalSC")}");
    }

    /// <summary>The longest unique names fit between their indent and the column of their tier.</summary>
    [Theory]
    [InlineData("Wide")]
    [InlineData("Compact")]
    public void UniqueNames_FitTheirColumn(string kind)
    {
        var l = DropLayout.For(kind);
        Assert.All(UniqueSettings.Keys("uniqueItems"), n => Assert.True(
            DropText.Line(n, "NormalSC") <= l.NameLeft + l.NameWidth - l.NameLeftOf(RowKind.Child) - l.TierWidth, n));
        Assert.True(DropText.Line("T0", "SmallNormalSC") <= l.TierWidth);
    }

    /// <summary>What a row is fits the two lines it has in the panel.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void UniqueHelp_FitsTwoLines(string kind)
    {
        var group = DropEditor.Groups.First(g => g.Id == "uniques");
        DropEntry[] rows = [new("uniques", "Tier 0", "", 1, 1), new("uniqueTypes", UniqueSorts.All, "", 100, 100), new("uniqueTypes", "Belts", "Belts", 100, 100),
            new("uniqueItems", "Headhunter", "Headhunter", 100, 100, "Tier 0", "Belts"), new("uniqueItems", "Cortex", "Cortex", 100, 100, UniqueSorts.OwnSource, "Maps"),
            new("uniqueTypes", UniqueSorts.Sources, "", 100, 100)];
        float room = 2 * (DropLayout.For(kind).DetailWidth - 2 * DropLayout.Inset) * 0.93f; // a line ends at a word
        Assert.All(rows, r => Assert.True(DropText.Line(DropEditor.Help(group, r), "SmallNormal") <= room, $"{DropEditor.Help(group, r)}: {DropText.Line(DropEditor.Help(group, r), "SmallNormal")} in {room}"));
    }

    /// <summary>What turned a unique off fits beside "Off", and the advice under it its two lines.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void OffLine_Fits(string kind)
    {
        var l = DropLayout.For(kind);
        float inner = l.DetailWidth - 2 * DropLayout.Inset, room = inner - DropText.Line("Off", "LargeSC") - 14f;
        Assert.All(UniqueSettings.Keys("uniqueTypes").Concat(UniqueSettings.Keys("uniques")), by => Assert.True(DropText.Line(DropEditor.OffLine(by), "SmallNormal") <= room, by));
        Assert.True(DropText.Line(DropEditor.OffHelp, "SmallNormal") <= 2 * inner * 0.93f);
        Assert.True(DropText.Line(UniqueSorts.Sources, "NormalSC") <= l.NameLeft + l.NameWidth - l.NameLeftOf(RowKind.Plain), $"{DropText.Line(UniqueSorts.Sources, "NormalSC")} in {l.NameLeft + l.NameWidth - l.NameLeftOf(RowKind.Plain)}");
    }

    [Fact]
    public void Meter_IsFullForTheHighestAndSeenForTheLowest()
    {
        var l = DropLayout.For("Wide");
        Assert.Equal(l.ChanceWidth, l.Meter(1));
        Assert.Equal(2f, l.Meter(0.000001));
        Assert.Equal(0f, l.Meter(0));
    }

    [Fact]
    public void Pager_IsCentred()
    {
        var l = DropLayout.For("Wide");
        float first = DropLayout.PagerLeft(0, 6, l.ListWidth), end = DropLayout.PagerLeft(5, 6, l.ListWidth) + DropLayout.PagerEach(l.ListWidth);
        Assert.Equal(l.ListWidth / 2, (first + end) / 2);
    }

    [Fact]
    public void Fit_CutsOnlyWhatDoesNotFit()
    {
        Assert.Equal("Abyss Scarab", DropText.Fit("Abyss Scarab", 300f, "Normal"));
        string cut = DropText.Fit("Ambush Scarab of Hidden Compartments", 300f, "Normal");
        Assert.EndsWith("...", cut);
        Assert.True(DropText.Line(cut, "Normal") <= 300f);
    }

    /// <summary>A control has one of the mod's images or a colour, and every image is in mod.json's sprite list.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Layout_ImagesAreTheModsOwnSprites(string kind)
    {
        string manifest = File.ReadAllText(Path.Combine(Root, "mods", "vaalforged-drop", "mod.json"));
        var names = System.Text.RegularExpressions.Regex.Matches(Layout(kind), "\"(Art/[^\"]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.Contains($"\"name\": \"{n}\"", manifest));
    }

    /// <summary>The black-red look: none of the old gold and brown values is left.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Layout_HasNoOldColours(string kind)
    {
        string text = Layout(kind);
        foreach (string old in new[] { "226, 190, 126", "124, 98, 64", "136, 110, 76", "110, 58, 28", "96, 46, 22", "52, 45, 40" })
            Assert.DoesNotContain(old, text);
    }

    /// <summary>Every label with its width, font and text.</summary>
    static IEnumerable<(string Id, float Width, string Font, string Text)> Labels(string kind)
    {
        foreach (string part in Layout(kind).Split("begin Label").Skip(1))
        {
            string Value(string what) => System.Text.RegularExpressions.Regex.Match(part, $@"\b{what} = (.*?);\r").Groups[1].Value;
            yield return (Value("id"), float.Parse(Value("size").Split(',')[0]), Value("font")["Fonts.".Length..], Value("text").Trim('"'));
        }
    }

    /// <summary>A label too narrow for its text wraps it: "0.0000951 / %" in 0.15.0.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Captions_FitOnTheirLine(string kind) => Assert.Empty(Labels(kind)
        .Where(l => l.Text.Length > 0 && DropText.Line(l.Text, l.Font) > l.Width).Select(l => $"{l.Id}: {l.Text}"));

    /// <summary>The smallest chance shown (ChanceText keeps 8 decimals) and the odds of a rare card, in every column.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Values_FitTheirColumns(string kind)
    {
        const string chance = "0.00000951%", odds = "1 in 4,378,238";
        var labels = Labels(kind).ToDictionary(l => l.Id);
        void Fits(string id, string text, float spare = 0f)
        {
            if (!labels.TryGetValue(id, out var l)) return; // Small has no "What this gives"
            Assert.True(DropText.Line(text, l.Font) + spare <= l.Width, $"{id}: {DropText.Line(text, l.Font)} in {l.Width}");
        }
        Fits("row_0_chance", chance, 24f); // the arrow
        Fits("row_0_default", chance);
        Fits("hide_off_label", "Show disabled (456)");
        Fits("search_hint", "Search needs All The Commands 2.5");
        Fits("row_0_odds", odds);
        Fits("gives_0_chance", chance);
        Fits("gives_0_odds", odds, 12f); // a gap between the two
    }

    [Theory]
    [InlineData("0.0000951%", "NormalSC", 134f)]
    [InlineData("0.000267%", "NormalSC", 120f)]
    [InlineData("0.000542%", "Normal", 127f)]
    [InlineData("Summon Skeletons cannot Summon", "Normal", 456f)]
    [InlineData("T0 Ultra rare", "NormalSC", 177f)]
    [InlineData("T1 Very rare", "NormalSC", 159f)]
    [InlineData("Uncommon", "NormalSC", 149f)]
    [InlineData("T4 Common", "NormalSC", 153f)]
    [InlineData("T5 Junk", "NormalSC", 97f)]
    [InlineData("Divination", "NormalSC", 144f)]
    [InlineData("Cartography", "NormalSC", 168f)]
    [InlineData("Influencing", "NormalSC", 160f)]
    [InlineData("Incursion", "NormalSC", 131f)]
    [InlineData("106 cards", "SmallNormalSC", 110f)]
    [InlineData("1 in 4,378,238", "SmallNormalSC", 147f)]
    public void LineWidth_IsWhatTheGameDraws(string text, string font, float measured) =>
        Assert.InRange(DropText.Line(text, font), measured, measured * 1.2f);
}
