using System.Text;
using Vaalytics.Mods.VaalforgedDrop.Client;

namespace Drop.Tests;

public class LootFilterTests
{
    static readonly FilterItem Chaos = new("Chaos Orb", "Stackable Currency", 12, 1, 1, true, false),
        Wisdom = new("Scroll of Wisdom", "Stackable Currency", 1, 1, 1, true, false),
        Belt = new("Heavy Belt", "Belts", 10, 2, 1, false, true), Doctor = new("The Doctor", "Divination Cards", 75, 1, 1, true, false);

    const string Text = """
        # A filter "of" mine
        Show # styles first
            Class "Currency"
            SetBorderColor 1 2 3
            Continue
        Show
            Class == "Stackable Currency"
            BaseType == "Chaos Orb"
            StackSize >= 5
            SetFontSize 45
        Show
            Class == "Stackable Currency"
            BaseType == "Chaos Orb" "Divine Orb"
            SetFontSize 40
            SetTextColor 0 0 0 255
            PlayEffect White
        Hide
            Class == "Stackable Currency"
            BaseType "Wisdom"
            SetFontSize 18
        Show
            Rarity Unique
            Corrupted True
        Hide
            Rarity <= Unique
            Class == "Belts"
            HasExplicitMod =0 "Hale" "Healthy"
        """;

    static LootFilter With(IReadOnlyList<FilterItem> items, bool? show, string text = Text) => new(new LootFilter(text).With(items, show));

    [Fact]
    public void Look_FirstRuleThatFits_WithContinuedStyles()
    {
        var look = new LootFilter(Text).Look(Chaos);
        Assert.True(look.Shown);
        Assert.Equal(11, look.Line);
        Assert.Equal((40, (1, 2, 3, 255), (0, 0, 0, 255)), (look.FontSize, look.Colour("SetBorderColor", default), look.Colour("SetTextColor", default)));
        Assert.Equal(["stack size"], look.Depends);
    }

    [Fact]
    public void Look_HidesByPartOfAName_AndByComparedRarity()
    {
        var filter = new LootFilter(Text);
        Assert.False(filter.Look(Wisdom).Shown);
        Assert.False(filter.Look(Belt).Shown);
        Assert.Equal(["corrupted"], filter.Look(Belt).Depends);
        Assert.Equal((true, 0), (filter.Look(Doctor).Shown, filter.Look(Doctor).Line));
    }

    [Theory]
    [InlineData("BaseType != \"Chaos Orb\"", false)]
    [InlineData("BaseType !== \"Chaos\"", true)]
    [InlineData("BaseType == \"chaos orb\"", true)]
    [InlineData("AreaLevel >= 68", true)]
    [InlineData("AreaLevel < 68", false)]
    [InlineData("Identified False", false)]
    [InlineData("Corrupted False", true)]
    [InlineData("Sockets >= WWW", false)]
    [InlineData("HasInfluence None", true)]
    [InlineData("HasInfluence Shaper", false)]
    [InlineData("HasExplicitMod >=2 \"Hale\"", false)]
    [InlineData("Rarity Magic Rare", false)]
    public void Look_Conditions(string condition, bool fits) =>
        Assert.Equal(!fits, new LootFilter($"Hide\n\t{condition}\n").Look(Chaos).Shown);

    [Fact]
    public void Hide_ThenShow_ThenReset_LeavesTheFilterAsItWas()
    {
        foreach (string text in new[] { Text.ReplaceLineEndings("\n"), Text.ReplaceLineEndings("\r\n"), "", "\r\n\r\nShow\r\n" })
        {
            var hidden = With([Chaos], false, text);
            Assert.Equal((false, true), (hidden.Look(Chaos).Shown, hidden.Look(Chaos).Own));
            Assert.Equal(false, hidden.Choice(Chaos));
            Assert.True(hidden.Look(Doctor).Shown);
            string both = hidden.With([Doctor], false), shown = new LootFilter(both).With([Chaos], true);
            Assert.True(new LootFilter(shown).Look(Chaos).Shown);
            Assert.False(new LootFilter(shown).Look(Doctor).Shown);
            Assert.EndsWith(text, shown);
            Assert.Equal(text, new LootFilter(new LootFilter(shown).With([Doctor], null)).With([Chaos], null));
        }
    }

    [Fact]
    public void Show_BringsTheFiltersLookAlong_AtAReadableSize()
    {
        var look = With([Chaos], true).Look(Chaos);
        Assert.Equal(("White", (0, 0, 0, 255), 40), (look.Actions["PlayEffect"], look.Colour("SetTextColor", default), look.FontSize));
        Assert.True(With([Wisdom], true).Look(Wisdom) is { Shown: true, FontSize: 38 });
    }

    /// <summary>The usual filters' colours are there as they are; a see-through one is what the panel makes of it.</summary>
    [Theory]
    [InlineData(249, 150, 25, 255, 0xF99619)]
    [InlineData(20, 20, 0, 0, 0x070505)]
    [InlineData(255, 255, 255, 255, 0xFFFFFF)]
    public void Sample_NearestColour(int r, int g, int b, int a, int colour) =>
        Assert.Equal(colour, DropLayout.SampleFills[DropLayout.Nearest(DropLayout.SampleFills, (r, g, b, a))]);

    [Fact]
    public void AUniquesRule_LeavesItsPlainBase()
    {
        var filter = With([Belt], true);
        Assert.True(filter.Look(Belt).Shown);
        Assert.Null(filter.Choice(Belt with { Unique = false }));
        Assert.False(filter.Look(Belt with { Unique = false }).Shown);
    }

    [Fact]
    public void ADamagedBlock_IsNotWrittenTo()
    {
        var filter = new LootFilter(LootFilter.BlockStart + "\nShow\n");
        Assert.True(filter.Damaged);
        Assert.Throws<InvalidOperationException>(() => filter.With([Chaos], false));
    }

    [Theory]
    [InlineData("utf-8", false)]
    [InlineData("utf-8", true)]
    [InlineData("utf-16", true)]
    [InlineData("latin1", false)]
    public void File_KeepsItsEncoding_AndACopy(string encoding, bool mark)
    {
        string folder = Directory.CreateTempSubdirectory("vd-filter").FullName;
        try
        {
            var e = Encoding.GetEncoding(encoding);
            string path = Path.Combine(folder, "My.filter");
            byte[] before = [.. mark ? e.GetPreamble() : [], .. e.GetBytes("Show # Maelström\r\n")];
            File.WriteAllBytes(path, before);
            Assert.Equal(path, LootFilterFile.Locate("", "My", folder));
            Assert.NotNull(LootFilterFile.Read(path).Write([Chaos with { Base = "Maelström Staff" }], false));
            var read = LootFilterFile.Read(path);
            Assert.False(read.Filter.Look(Chaos with { Base = "Maelström Staff" }).Shown);
            Assert.Equal(before, File.ReadAllBytes(path + ".vaalforged-backup"));
            read.Write([Chaos with { Base = "Maelström Staff" }], null);
            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Equal(2, Directory.GetFiles(folder).Length);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void File_ChangedMeanwhile_IsLeftAlone_AndAnOnlineOneIsNeverWritten()
    {
        string folder = Directory.CreateTempSubdirectory("vd-filter").FullName;
        try
        {
            string path = Path.Combine(folder, "My.filter"), online = Path.Combine(folder, "K06VYBi1");
            File.WriteAllText(path, "Show\n");
            File.WriteAllText(online, "Show\n");
            var read = LootFilterFile.Read(path);
            File.WriteAllText(path, "Hide\n");
            Assert.Throws<IOException>(() => read.Write([Chaos], false));
            Assert.Equal("Hide\n", File.ReadAllText(path));
            Assert.Throws<InvalidOperationException>(() => LootFilterFile.Read(online).Write([Chaos], false));
        }
        finally { Directory.Delete(folder, true); }
    }
}
