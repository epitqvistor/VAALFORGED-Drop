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
        string[] wanted = ["category_host", "category_count", "list_title", "list_hint", "item_title", "help_1", "help_2",
            "item_caption", "item_value", "item_default", "item_odds", "status_value", "row_0_button", "row_0_name",
            "row_0_chance", "row_0_trend", "row_0_default", "row_0_odds", "page_prev_button", "page_next_button",
            "page_0_button", "page_0_label", "page_0_highlight", "mode_default_button", "mode_free_highlight",
            .. new[] { "sort_chance", "sort_default", "sort_odds", "div10", "div2", "minus", "plus", "mul2", "mul10", "paste",
                "zero", "default", "undo", "reset_all", "save" }.Select(n => n + "_button")];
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

    /// <summary>The black-red look: none of the old gold and brown values is left.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Layout_HasNoOldColours(string kind)
    {
        string text = Layout(kind);
        foreach (string old in new[] { "226, 190, 126", "124, 98, 64", "136, 110, 76", "110, 58, 28", "96, 46, 22", "52, 45, 40" })
            Assert.DoesNotContain(old, text);
    }
}
