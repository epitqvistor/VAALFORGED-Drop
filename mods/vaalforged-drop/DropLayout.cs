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
        "Wide" => new(2330, 1224, 936, (176, 153, 190), 46, 540),
        "Compact" => new(1890, 1224, 640, (165, 145, 180), 46, 540),
        _ => new(1390, 756, 460, (130, 110, 130), 34, 460),
    };

    public float ListWidth => TabWidth - DetailWidth - 14f;
    public float PanelHeight => TabHeight - 140f;
    public float RowWidth => ListWidth - 2 * Inset;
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
    // Units a character; generous, as All The Commands' TextFit (measured in game there).
    public const float Small = 12.5f, SmallCaps = 14f, Normal = 15f, NormalCaps = 17f, LargeCaps = 22f;

    /// <summary>About how wide a text is; narrow letters count three quarters.</summary>
    public static float Width(string text, float charWidth) =>
        text.Sum(c => "fijlrtI1.,:;'|!/[]()- ".Contains(c) ? 0.75f : 1f) * charWidth;

    /// <summary>The text, cut with "..." when it is too wide.</summary>
    public static string Fit(string text, float width, float charWidth)
    {
        if (Width(text, charWidth) <= width) return text;
        int keep = text.Length;
        while (keep > 0 && Width(text[..keep].TrimEnd() + "...", charWidth) > width) keep--;
        return text[..keep].TrimEnd() + "...";
    }
}
