namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The sizes of a DropTab{kind}.ui that the code places controls by (tools/utilities/gen_vaalforged_drop_ui.py
/// has the same; a test compares them).</summary>
/// <param name="Columns">Widths of the Chance, Default and Odds columns.</param>
public sealed record DropLayout(float TabWidth, float TabHeight, float DetailWidth, (float Chance, float Default, float Odds) Columns,
    float RowHeight, float PickWidth)
{
    public const float Inset = 16f, PickHeight = 52f, PagerHeight = 44f, PagerFoot = 58f, PagerGap = 6f, ValueTop = 136f, ValueHeight = 52f;
    /// <summary>Where a row's name starts, and the name of a type (after its arrow) or of one of its items.</summary>
    const float Near = 26f, Far = 58f;

    public static DropLayout For(string kind) => kind switch
    {
        "Wide" => new(2330, 1224, 936, (214, 190, 204), 46, 540),
        "Compact" => new(1890, 1224, 640, (212, 188, 194), 46, 540),
        _ => new(1390, 756, 460, (190, 166, 190), 34, 460),
    };

    public float ListWidth => TabWidth - DetailWidth - 14f;
    public float PanelHeight => TabHeight - 140f;
    public float RowWidth => ListWidth - 2 * Inset;
    /// <summary>A name's room in "What this gives", left of its chance and odds.</summary>
    public float GivesNameWidth => DetailWidth - 2 * Inset - (DetailWidth > 800f ? 348f : 324f);
    float ValuesLeft => RowWidth - Columns.Chance - Columns.Default - Columns.Odds;
    public float NameLeft => Near;
    public float NameWidth => ValuesLeft - 30f;
    public float NameLeftOf(RowKind kind) => kind is RowKind.Type or RowKind.Child ? Far : Near;
    public float ChanceLeft => ValuesLeft + 8f;
    public float ChanceWidth => Columns.Chance - 24f;
    /// <summary>The Chance label's width next to an arrow.</summary>
    public float ChanceWidthWithArrow => ChanceWidth - 24f;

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
        "SmallNormalSC" => Caps(text, 15f),
        "NormalSC" => Caps(text, 15.5f),
        "LargeSC" => Caps(text, 22f),
        "SmallNormal" => Plain(text, 13f),
        _ => Plain(text, 15f),
    };

    static float Plain(string text, float unit) => unit * text.Sum(c => "fijlrtI1.,:;'|!/[]()- ".Contains(c) ? 0.75f : 1f);

    static float Caps(string text, float unit) => unit * text.Sum(c => c switch
    {
        'I' => 0.6f,
        'M' or 'W' => 1.5f,
        'm' or 'w' or '%' => 1.4f,
        >= 'A' and <= 'Z' or '&' => 1.2f,
        >= '0' and <= '9' => 0.95f,
        ' ' or 'i' or '\'' or '.' or ',' or ':' or ';' or '!' or '|' or '(' or ')' or '[' or ']' => 0.5f,
        '/' or '-' or 'j' or '>' => 0.6f,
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
