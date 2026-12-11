using System.Globalization;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>What the tab shows and the changes not saved yet; no game types.</summary>
public sealed class DropEditor
{
    public enum SortColumn { None, Chance, Odds, Default }

    /// <param name="Share">The values are shares of a pool; otherwise each is a chance of its own.</param>
    public sealed record Group(string Id, string Title, bool Share, string Line1, string Line2, double Max = 100);

    public static readonly Group[] Groups =
    [
        new("currency", "Currency", true, "Orbs from monsters, chests and strongboxes.", "Raising one makes the others a little rarer."),
        new("common", "Common currency", false, "Fewer drops of the commonest orbs and scrolls,", "some of them as stacks. The rest are single."),
        new("tainted", "Tainted", true, "Tainted currency from Beyond.", "Raising one makes the others a little rarer."),
        new("chisels", "Maven's Chisels", true, "Which chisel it is when one drops.", "Raising one makes the others a little rarer."),
        new("astrolabes", "Astrolabes", true, "Which Astrolabe it is when one drops.", "Raising one makes the others a little rarer."),
        new("embers", "Embers", true, "Which Ember The Black Star drops.", "Raising one makes the others a little rarer."),
        new("ichors", "Ichors", true, "Which Ichor The Infinite Hunger drops.", "Raising one makes the others a little rarer."),
        new("bosses", "Bosses", false, "Chance per kill of that boss.", "Replaces the server's own chance."),
        new("maps", "Maps", false, "Map chances inside maps.", "The map's item quantity counts on top."),
        new("rarities", "Item rarity", false, "What equipment is when a monster drops it.", "The rest is normal. Item rarity counts on top."),
        new("uniques", "Uniques", true, "Which unique it is when one drops.", "A whole tier, or one of the rarest."),
        new("quality", "Quality", false, "Weapons, armour and flasks that drop.", "The rest has no quality."),
        new("scarabs", "Scarabs", true, "Which tier it is when a monster drops a scarab.", "Raising one makes the others a little rarer."),
        new("quantity", "Quantity", false, "How much monsters drop. 100% is normal,", "200% is twice as much.", 1000),
    ];

    readonly Dictionary<(string, string), double> _pending = [];
    readonly Dictionary<(string, string), double> _rank = [];
    DropEntry[] _entries = [];

    public int GroupIndex { get; private set; }
    public int Page { get; private set; }
    public DropEntry? Selected { get; private set; }
    public bool Loaded => _entries.Length > 0;
    public int PendingCount => _pending.Count;
    public Group Current => Groups[GroupIndex];
    public SortColumn SortedBy { get; private set; }
    public bool LowestFirst { get; private set; }

    public IReadOnlyList<DropEntry> Visible
    {
        get
        {
            var list = _entries.Where(e => e.Group == Current.Id);
            if (SortedBy == SortColumn.None) return [.. list];
            double Rank(DropEntry e) => _rank.GetValueOrDefault((e.Group, e.Key));
            return LowestFirst ? [.. list.OrderBy(Rank)] : [.. list.OrderByDescending(Rank)];
        }
    }

    /// <summary>Highest first; again for lowest first; a third time for the usual order.</summary>
    public void Sort(SortColumn by)
    {
        if (by != SortedBy) (SortedBy, LowestFirst) = (by, false);
        else if (!LowestFirst) LowestFirst = true;
        else (SortedBy, LowestFirst) = (SortColumn.None, false);
        Page = 0;
        Reorder();
    }

    // The order is kept until the next sort, group or load, so a row stays in place while its value is being edited.
    // Odds only divide by the group's total, so they sort as the chances do.
    void Reorder()
    {
        _rank.Clear();
        foreach (var e in _entries) _rank[(e.Group, e.Key)] = SortedBy == SortColumn.Default ? e.Default : Value(e);
    }

    /// <summary>Takes the server's values; changes not saved yet stay.</summary>
    public void Load(DropEntry[] entries)
    {
        _entries = entries;
        foreach (var key in _pending.Keys.ToList())
            if (entries.FirstOrDefault(e => (e.Group, e.Key) == key) is not { } e || e.Value == _pending[key]) _pending.Remove(key);
        Reorder();
        if (Selected is { } old) Selected = entries.FirstOrDefault(e => e.Group == old.Group && e.Key == old.Key);
        Selected ??= Visible.FirstOrDefault();
    }

    public void SelectGroup(int index)
    {
        if (index < 0 || index >= Groups.Length) return;
        (GroupIndex, Page) = (index, 0);
        Reorder();
        Selected = Visible.FirstOrDefault();
    }

    public static Group Of(DropEntry e) => Groups.First(g => g.Id == e.Group);
    public int Pages(int rows) => Math.Max(1, (Visible.Count + rows - 1) / rows);
    public void Turn(int by, int rows) => Page = Math.Clamp(Page + by, 0, Pages(rows) - 1);
    public DropEntry? Row(int row, int rows) => row >= 0 && row < rows ? Visible.ElementAtOrDefault(Page * rows + row) : null;
    public void Select(DropEntry entry) => Selected = entry;

    public double Value(DropEntry e) => _pending.TryGetValue((e.Group, e.Key), out double v) ? v : e.Value;
    public bool Changed(DropEntry e) => _pending.ContainsKey((e.Group, e.Key));

    public void Set(DropEntry e, double value)
    {
        if (!double.IsFinite(value)) return;
        value = Round(Math.Clamp(value, 0, Of(e).Max));
        // The exact value is kept, so resetting or stepping back leaves nothing to save.
        if (value == Round(e.Value)) _pending.Remove((e.Group, e.Key));
        else _pending[(e.Group, e.Key)] = value;
    }

    /// <summary>Multiplies the selected chance; from 0, a raise starts at 0.001%.</summary>
    public void Multiply(double by)
    {
        if (Selected is not { } e) return;
        double now = Value(e);
        Set(e, now == 0 ? (by > 1 ? (Of(e).Max > 100 ? 1 : 0.001) : 0) : now * by);
    }

    /// <summary>Goes back to a chance's default, exactly.</summary>
    public void Reset(DropEntry e)
    {
        if (e.Default == e.Value) _pending.Remove((e.Group, e.Key));
        else _pending[(e.Group, e.Key)] = e.Default;
    }

    public void ResetAll() { foreach (var e in _entries) Reset(e); }
    public void Undo() => _pending.Clear();

    public DropChange[] Changes() => [.. _pending.Select(p => new DropChange(p.Key.Item1, p.Key.Item2, p.Value))];

    /// <summary>The server saved these: they are the values now. A chance changed again meanwhile stays to be saved.</summary>
    public void Saved(DropChange[] changes)
    {
        foreach (var c in changes)
            if (_pending.TryGetValue((c.Group, c.Key), out double v) && v == c.Value) _pending.Remove((c.Group, c.Key));
        Load([.. _entries.Select(e => changes.FirstOrDefault(c => c.Group == e.Group && c.Key == e.Key) is { } c ? e with { Value = c.Value } : e)]);
    }

    /// <summary>The real chance as one in how many, over its pool for a share.</summary>
    public string Odds(DropEntry e)
    {
        double value = Value(e);
        if (Of(e).Max > 100) return value == 100 ? "normal" : "x" + (value / 100).ToString("0.####", CultureInfo.InvariantCulture);
        if (value <= 0) return "never";
        double total = Of(e).Share ? _entries.Where(x => x.Group == e.Group).Sum(Value) : 100;
        double n = total / value;
        return n < 1.005 ? "always" : "1 in " + n.ToString(n < 10 ? "0.#" : "N0", CultureInfo.InvariantCulture);
    }

    public static string Percent(double v) => v.ToString("0.##############", CultureInfo.InvariantCulture) + "%";

    /// <summary>A number as a person writes it ("0,5 %", "0.5"), or null; <see cref="Set"/> keeps it within its group's limit.</summary>
    public static double? Parse(string? text) =>
        double.TryParse(text?.Trim().TrimEnd('%').Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)
        && v >= 0 ? v : null;

    static double Round(double v) => v == 0 ? 0 : double.Parse(v.ToString("G4", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
