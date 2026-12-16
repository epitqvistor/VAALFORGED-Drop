namespace Drop.Tests;

/// <summary>Presets as text files: what is written comes back, and a file written by hand or by someone else does no harm.</summary>
public sealed class DropPresetsTests : IDisposable
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "drop-presets-" + Guid.NewGuid().ToString("N"));
    readonly DropPresets _presets;
    static readonly DropChange[] Hard = [new("scarabs", "Common", 40), new("scarabs", "Rare", 0.0075), new("cardWeights", "The Wolf's Shadow", 12.5)];

    public DropPresetsTests() => _presets = new(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void SavedPreset_IsListedAndComesBack()
    {
        Assert.Empty(_presets.List());
        Assert.Null(_presets.Save("Hard mode", "Kowal", Hard, replace: false));
        Assert.Equal(new PresetInfo("Hard mode", "Kowal", 3), Assert.Single(_presets.List()));
        var (values, error) = _presets.Load("hard MODE");
        Assert.Null(error);
        Assert.Equal(Hard, values);
        Assert.True(File.Exists(Path.Combine(_folder, "Hard mode.txt")));
    }

    [Fact]
    public void TheFile_ReadsLikeAList()
    {
        _presets.Save("Hard mode", "Kowal", Hard, replace: false);
        string text = File.ReadAllText(Path.Combine(_folder, "Hard mode.txt"));
        Assert.Contains("author = Kowal\r\n", text);
        Assert.Contains("[scarabs]\r\nCommon = 40\r\nRare = 0.0075\r\n", text);
    }

    [Fact]
    public void AnExistingPreset_IsReplacedOnlyWhenAsked()
    {
        _presets.Save("Hard", "Kowal", Hard, replace: false);
        Assert.Contains("already", _presets.Save("hard", "Nowak", Hard[..1], replace: false));
        Assert.Null(_presets.Save("hard", "Nowak", Hard[..1], replace: true));
        Assert.Equal(("Nowak", 1), (_presets.List()[0].Author, _presets.List()[0].Changes));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact]
    public void Delete_TakesOnlyAPresetOfTheList()
    {
        _presets.Save("Easy", "Kowal", Hard, replace: false);
        string outside = _folder + ".txt";
        File.WriteAllText(outside, "x");
        try
        {
            Assert.NotNull(_presets.Delete("../" + Path.GetFileName(_folder)));
            Assert.NotNull(_presets.Load("../" + Path.GetFileName(_folder)).Error);
            Assert.True(File.Exists(outside));
        }
        finally { File.Delete(outside); }
        Assert.Null(_presets.Delete("Easy"));
        Assert.Empty(_presets.List());
    }

    [Theory]
    [InlineData("  Hard   mode ", "Hard mode")]
    [InlineData("../../evil", "evil")]
    [InlineData("a:b*c?", "abc")]
    [InlineData("Łatwy tryb", "Łatwy tryb")]
    [InlineData("CON", "")]
    [InlineData(" . ", "")]
    [InlineData(null, "")]
    public void Name_IsSafeAsAFileName(string? typed, string name) => Assert.Equal(name, DropPresets.CleanName(typed));

    [Fact]
    public void Name_IsNoLongerThanItsRow() => Assert.Equal(DropPresets.MaxName, DropPresets.CleanName(new string('a', 90)).Length);

    [Fact]
    public void AFileWrittenByHand_MayHaveCommentsCommasAndPercents()
    {
        var read = DropPresets.Parse("# mine\n\nauthor = Me\n[scarabs]\nCommon=40,5 %\n  Rare =  2\n");
        Assert.Null(read.Error);
        Assert.Equal("Me", read.Author);
        Assert.Equal([new("scarabs", "Common", 40.5), new("scarabs", "Rare", 2)], read.Values);
    }

    [Theory]
    [InlineData("[scarabs]\nCommon = lots", "Line 2")]
    [InlineData("Common = 4", "Line 1")]
    [InlineData("[scarabs]\nCommon = -4", "Line 2")]
    [InlineData("hello", "Line 1")]
    public void ABadLine_IsNamed(string text, string says) => Assert.StartsWith(says, DropPresets.Parse(text).Error);

    [Fact]
    public void ABrokenFile_IsListedWithItsErrorAndStopsNothing()
    {
        _presets.Save("Good", "Kowal", Hard, replace: false);
        File.WriteAllText(Path.Combine(_folder, "Bad.txt"), "hello");
        File.WriteAllText(Path.Combine(_folder, "Huge.txt"), new string('x', 300_000));
        var list = _presets.List();
        Assert.Equal(["Bad", "Good", "Huge"], list.Select(p => p.Name));
        Assert.NotNull(list[0].Error);
        Assert.Null(list[1].Error);
        Assert.NotNull(list[2].Error);
        Assert.NotNull(_presets.Load("Bad").Error);
    }

    /// <summary>The list goes in one message, which carries 64 KB; over that the tab got no answer at all. JSON writes a
    /// letter outside ASCII as six bytes.</summary>
    [Fact]
    public void AFullList_FitsInOneMessage()
    {
        Directory.CreateDirectory(_folder);
        string author = new('\u0416', DropPresets.MaxName);
        for (int i = 0; i < DropPresets.MaxListed; i++)
            File.WriteAllText(Path.Combine(_folder, $"{i:000}{new string('\u0416', 60)}.txt"), $"author = {author}\n[scarabs]\nCommon = 4");
        var list = _presets.List();
        Assert.InRange(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(list).Length, 40_000, 60_000);
        Assert.StartsWith("000", list[0].Name);
    }

    /// <summary>A preset says everything: what it does not name goes back to its default.</summary>
    [Fact]
    public void UsedInTheEditor_ItReplacesWhatWasThere()
    {
        var editor = new DropEditor();
        editor.Load([new("scarabs", "Common", "Common", 60, 75), new("scarabs", "Rare", "Rare", 25, 25), new("bosses", "X", "X", 5, 5)]);
        editor.Set(editor.Entries[2], 9);
        Assert.Equal((1, 1), editor.UsePreset([new("scarabs", "Rare", 10), new("scarabs", "Gone", 3)]));
        Assert.Equal([75d, 10d, 5d], editor.Entries.Select(editor.Value));
        Assert.Equal(2, editor.PendingCount); // Common back to 75, Rare to 10
    }
}
