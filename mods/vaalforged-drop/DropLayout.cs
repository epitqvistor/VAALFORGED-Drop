namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The sizes of a DropTab{kind}.ui that the code places controls by (tools/utilities/gen_vaalforged_drop_ui.py
/// has the same; a test compares them).</summary>
/// <param name="Columns">Widths of the Chance, Default and Odds columns.</param>
public sealed record DropLayout(float TabWidth, float TabHeight, float DetailWidth, (float Chance, float Default, float Odds) Columns,
    float RowHeight, float PickWidth)
{
    public const float Inset = 16f, PickHeight = 52f, PagerHeight = 44f, PagerFoot = 58f, PagerGap = 6f, ValueTop = 136f, ValueHeight = 52f;
    /// <summary>Where a row's name starts, the name of a type (after its arrow), and of one of its items.</summary>
    const float Near = 26f, Far = 58f, Nested = 72f;

    public static DropLayout For(string kind) => kind switch
    {
        "Wide" => new(2330, 1224, 936, (214, 190, 204), 46, 540),
        "Compact" => new(1890, 1224, 640, (206, 182, 194), 46, 540),
        _ => new(1390, 756, 460, (196, 170, 190), 34, 460),
    };

    public float ListWidth => TabWidth - DetailWidth - 14f;
    public float PanelHeight => TabHeight - 140f;
    public float RowWidth => ListWidth - 2 * Inset;
    /// <summary>A name's room in "What this gives", left of its chance and odds.</summary>
    public float GivesNameWidth => DetailWidth - 2 * Inset - (DetailWidth > 800f ? 348f : 324f);
    float ValuesLeft => RowWidth - Columns.Chance - Columns.Default - Columns.Odds;
    /// <summary>The filter's part of the detail panel: its sample label, and the room its title takes left of the filter's name.</summary>
    public const int SampleTop = 398, SampleHeight = 46;
    public float FilterCaptionWidth => 170f;

    /// <summary>The backgrounds and the borders the sample label can have (filter_fill_i, filter_edge_i), as the usual loot
    /// filters use them, and some in between. They are all in the layout, as no control changes its background while shown.</summary>
    public static readonly int[] SampleFills = [
        0x141400, 0xFFFFFF, 0x2F004A, 0xF05A23, 0x101001, 0xAF6025, 0x460014, 0x004B1E, 0x640064, 0xF99619, 0xF06400, 0xD2B287, 0x070505, 0xD59F00,
        0x212121, 0x78C8A0, 0x19644B, 0x220043, 0xB400FF, 0xC8C8C8, 0x6B6A01, 0x06003C, 0x28001E, 0x350D0D, 0xEBDCF5, 0x053804, 0x3282A5, 0x001428,
        0x146EDC, 0x421868, 0x7D4B01, 0x542424, 0x411450, 0xEBEBEB, 0x9B8A8A, 0x278DC0, 0x370000, 0xC80000, 0xA571D9, 0x050828, 0x965A46, 0x00DCF0,
        0x0014B4, 0x252453, 0x1E0505, 0x5D3861, 0x00280A, 0x826E6E, 0x000080, 0x0000FF, 0x008000, 0x008080, 0x0080FF, 0x00FF00, 0x00FF80, 0x800000,
        0x800080, 0x8000FF, 0x8080FF, 0x80FF00, 0x80FF80, 0x80FFFF, 0xFF0000, 0xFF0080, 0xFF00FF, 0xFF8080, 0xFF80FF, 0xFFFF00, 0xFFFF80],
        SampleEdges = [
        0x000000, 0x00F0BE, 0xFFFFFF, 0xF00000, 0xFF00FF, 0xF06400, 0xFF0000, 0xAF6025, 0x070505, 0xFF5555, 0x780000, 0x000078, 0xCA4444, 0x64007A,
        0x911EDC, 0x78C8A0, 0x4AE63A, 0x640064, 0xDC3200, 0x14F0F0, 0x32C87D, 0x009600, 0x3E3D3D, 0xB4B4B4, 0xC878FF, 0xB4B400, 0x963232, 0xBEB287,
        0x9600FF, 0x710000, 0x004BFA, 0x32C832, 0x278DC0, 0xFFB400, 0xFFB287, 0xDCDC00, 0xC8C8C8, 0xAE6801, 0x0000FF, 0x008CF0, 0x1E3264, 0x1EBEBE,
        0xD214D2, 0xC8C800, 0xB400FF, 0x3C64C8, 0x64321E, 0xEBC86E, 0xDC3C3C, 0xAA9E82, 0x820FFF, 0x737373, 0x323296, 0xC8643C, 0x939201, 0x007878,
        0x963296, 0xA571D9, 0x288282, 0x02AB88, 0x00FF00, 0x00FF80, 0x8080FF, 0x80FF00, 0x80FF80, 0x80FFFF, 0xFF0080, 0xFF8080, 0xFF80FF, 0xFFFF00,
        0xFFFF80];

    /// <summary>The colour of a list nearest to one of a filter, seen on the dark panel.</summary>
    public static int Nearest(int[] colours, (int R, int G, int B, int A) wanted)
    {
        double part = wanted.A / 255.0, r = wanted.R * part + 7 * (1 - part), g = wanted.G * part + 5 * (1 - part), b = wanted.B * part + 5 * (1 - part);
        double Far(int c) => Math.Pow((c >> 16) - r, 2) + Math.Pow((c >> 8 & 255) - g, 2) + Math.Pow((c & 255) - b, 2);
        return Enumerable.Range(0, colours.Length).MinBy(i => Far(colours[i]));
    }
    public float NameLeft => Near;
    public float NameWidth => ValuesLeft - 12f;
    public float NameLeftOf(RowKind kind) => kind switch { RowKind.Type => Far, RowKind.Child => Nested, _ => Near };
    /// <summary>A type's name up to the column that says how many items each type has: well over the longest name.</summary>
    public float TypeNameWidth => RowHeight > 40f ? 270f : 230f;
    /// <summary>What that column says: "5 scarabs", or just 5 where there is no room for the word.</summary>
    public string TypeCount(int count, string what) =>
        count == 0 ? "" : RowHeight > 40f ? $"{count} {what}{(count == 1 ? "" : "s")}" : $"{count}";
    /// <summary>The column of a unique's tier ("T0"), left of its chance; 0 where the names need the room.</summary>
    public float TierWidth => RowHeight > 40f ? 52f : 0f;
    public float ChanceLeft => ValuesLeft + 8f;
    public float ChanceWidth => Columns.Chance - 24f;
    /// <summary>The Chance label's width next to an arrow.</summary>
    public float ChanceWidthWithArrow => ChanceWidth - 24f;

    /// <summary>The bar under a chance (row_i_meter): its place, and its length for a share of the longest one.</summary>
    public const float MeterFoot = 8f, MeterHeight = 3f;
    public float Meter(double share) => share <= 0 ? 0f : Math.Max(2f, MathF.Round(ChanceWidth * (float)Math.Min(1, share)));

    /// <summary>The window of the players' presets, and its Name, Author and Changes columns.</summary>
    public float PresetsWidth => PanelWide ? 1100f : 880f;
    public float PresetsHeight => PanelWide ? 602f : 560f;
    public (float Name, float Author, float Changes) PresetColumns => PanelWide ? (420f, 280f, 150f) : (330f, 180f, 130f);
    bool PanelWide => TabHeight > 800f;

    public static float PagerEach(float panel) => Math.Min(56f, MathF.Floor((panel - 2 * Inset - 6 * 8) / 9));

    /// <summary>The left edge of pager button <paramref name="index"/> of <paramref name="count"/> centred in a panel.</summary>
    public static float PagerLeft(int index, int count, float panel) =>
        (panel - count * PagerEach(panel) - (count - 1) * PagerGap) / 2f + index * (PagerEach(panel) + PagerGap);
}

/// <summary>How much room a text takes: the game does not say, and a label too narrow for its text wraps it.</summary>
public static class DropText
{
    /// <summary>The room one line takes in a font of the .ui files ("NormalSC" for Fonts.NormalSC): a little more than the
    /// game draws, measured on screenshots. The same as All The Commands' TextFit.LineWidth.</summary>
    public static float Line(string text, string font) => font switch
    {
        "SmallNormalSC" => Caps(text, 13.8f),
        "NormalSC" => Caps(text, 15.3f),
        "LargeSC" => Caps(text, 22f),
        "SmallNormal" => Plain(text, 13.5f),
        _ => Plain(text, 15.3f),
    };

    static float Plain(string text, float unit) => unit * text.Sum(c => c switch
    {
        'm' or 'M' or 'W' or '%' => 1.6f,
        'w' => 1.45f,
        'i' or 'j' or 'l' or 'I' or ' ' or '.' or ',' or ':' or ';' or '\'' or '|' or '!' or '(' or ')' or '[' or ']' => 0.5f,
        'f' or 'r' or 't' or '1' or '/' or '-' => 0.7f,
        >= 'A' and <= 'Z' => 1.2f,
        'b' or 'd' or 'g' or 'h' or 'n' or 'o' or 'p' or 'q' or 'u' => 1.05f,
        _ => 1f,
    });

    static float Caps(string text, float unit) => unit * text.Sum(c => c switch
    {
        'M' or 'W' => 1.7f,
        'm' or 'w' => 1.55f,
        '%' => 1.4f,
        'i' => 0.62f,
        'I' or ' ' or '\'' or '.' or ',' or ':' or ';' or '!' or '|' or '(' or ')' or '[' or ']' => c == 'I' ? 0.6f : 0.5f,
        '/' or '-' or 'j' or '>' => 0.65f,
        '1' => 0.75f,
        >= '0' and <= '9' => 0.95f,
        'C' or 'D' or 'G' or 'H' or 'N' or 'O' or 'Q' or 'U' or 'A' => 1.25f,
        >= 'A' and <= 'Z' or '&' => 1.05f,
        'n' or 'o' or 'q' or 'u' => 1.2f,
        'h' or 'd' or 'g' or 'c' => 1.1f,
        'e' or 'f' or 'k' or 'l' or 's' or 't' or 'x' or 'z' => 0.9f,
        _ => 1f,
    });

    /// <summary>The text, cut with "..." when it is too wide.</summary>
    public static string Fit(string text, float width, string font)
    {
        if (Line(text, font) <= width) return text;
        int keep = text.Length;
        while (keep > 0 && Line(text[..keep].TrimEnd() + "...", font) > width) keep--;
        return text[..keep].TrimEnd() + "...";
    }
}
