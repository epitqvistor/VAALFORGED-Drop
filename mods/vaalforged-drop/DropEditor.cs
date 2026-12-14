using System.Globalization;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>What the tab shows and the changes not saved yet; no game types.</summary>
public sealed class DropEditor
{
    public enum SortColumn { None, Chance, Odds, Default }

    /// <param name="Share">The values are shares of a pool; otherwise each is a chance of its own.</param>
    /// <param name="Fixed">The pool is the defaults' total, so changing one share leaves the others' chances as they are.</param>
    public sealed record Group(string Id, string Title, bool Share, string Line1, string Line2, double Max = 100, bool Fixed = false);

    public static readonly Group[] Groups =
    [
        new("currency", "Currency", true, "Orbs from monsters, chests and strongboxes.", "Changing one leaves the others as they are.", Fixed: true),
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
        new("scarabs", "Scarabs", true, "A tier first, then a scarab of it by weight.", "Click a type to open its scarabs."),
        new("cardTiers", "Card tiers", true, "Which tier it is when a monster in a map", "drops a card. T0 is the chase cards."),
        new("cardWeights", "Cards", true, "Every card by its tier: open one to change", "a card's weight. It takes only from its tier.", 10000),
        new("quantity", "Quantity", false, "How much monsters drop. 100% is normal,", "200% is twice as much.", 1000),
    ];

    /// <summary>The scarabs' weights; they show in the Scarabs group, by type.</summary>
    public const string ScarabWeights = "scarabWeights";

    /// <summary>The cards' weights; they have a group of their own, by tier.</summary>
    public const string CardWeights = "cardWeights";

    /// <summary>The card tiers as the tab names them.</summary>
    public static readonly Dictionary<string, string> CardTierNames = new(StringComparer.Ordinal)
    {
        ["T0"] = "T0 Ultra rare", ["T1"] = "T1 Very rare", ["T2"] = "T2 Rare", ["T3"] = "T3 Uncommon", ["T4"] = "T4 Common", ["T5"] = "T5 Junk",
    };

    /// <summary>A weight within a tier rather than a chance or a share.</summary>
    public static bool IsWeight(DropEntry e) => e.Group is ScarabWeights or CardWeights;

    /// <summary>A value as the tab shows it: weights as plain numbers, the rest in percent.</summary>
    public static string Shown(DropEntry e, double v) => IsWeight(e) ? v.ToString("0.##############", CultureInfo.InvariantCulture) : Percent(v);

    /// <summary>The group that holds a weight group's tier shares.</summary>
    static string TiersOf(string group) => group == CardWeights ? "cardTiers" : "scarabs";
    const string TierSection = "Tier chances", OtherSection = "Other";

    /// <summary>The types that come after the others, in this order. Misc. and Horned scarabs are split by what their
    /// map modifier changes: the monsters (enemy) or the rest of the area.</summary>
    static readonly string[] LastSections = ["Misc. (enemy)", "Misc. (area)", "Horned (enemy)", "Horned (area)", OtherSection];
    static readonly HashSet<string> AreaScarabs = new(StringComparer.Ordinal)
    {
        "Scarab of Stability", "Scarab of the Sinistral", "Scarab of the Dextral", "Scarab of Radiant Storms",
        "Horned Scarab of Preservation", "Horned Scarab of Awakening", "Horned Scarab of Glittering",
    };

    readonly HashSet<string> _open = [TierSection];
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
            var list = _entries.Where(e => GroupOf(e.Group) == Current.Id).ToList();
            double Rank(DropEntry e) => _rank.GetValueOrDefault((e.Group, e.Key));
            IEnumerable<DropEntry> Ordered(IEnumerable<DropEntry> l) =>
                SortedBy == SortColumn.None ? l : LowestFirst ? l.OrderBy(Rank) : l.OrderByDescending(Rank);
            if (!list.Any(e => SectionOf(e) is not null)) return [.. Ordered(list)];
            // Sections that open and close, each sorted inside.
            var result = new List<DropEntry>();
            foreach (var section in list.GroupBy(e => SectionOf(e) ?? OtherSection)
                .OrderBy(s => s.Key == TierSection ? -2 : Array.IndexOf(LastSections, s.Key)).ThenBy(s => s.Key, StringComparer.Ordinal))
            {
                bool open = _open.Contains(section.Key);
                result.Add(new(Current.Id, "#" + section.Key, $"{(open ? "[-]" : "[+]")} {section.Key} ({section.Count()})", 0, 0));
                if (open) result.AddRange(Ordered(section));
            }
            return result;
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
        Selected = Visible.FirstOrDefault(e => !IsHeader(e));
    }

    public static Group Of(DropEntry e) => Groups.First(g => g.Id == GroupOf(e.Group));
    static string GroupOf(string group) => group == ScarabWeights ? "scarabs" : group;

    /// <summary>A row that names a section: clicking it opens or closes the section.</summary>
    public static bool IsHeader(DropEntry e) => e.Key.StartsWith('#');

    static string? SectionOf(DropEntry e) => e.Group switch
    {
        "scarabs" => TierSection,
        ScarabWeights => TypeOf(e.Label),
        CardWeights => e.Pool is { } tier ? CardTierNames.GetValueOrDefault(tier, tier) : OtherSection,
        _ => null,
    };

    /// <summary>"Ritual Scarab of Wisps" is a Ritual one; "Scarab of Wisps" has no type.</summary>
    static string TypeOf(string name)
    {
        string kind = AreaScarabs.Contains(name) ? " (area)" : " (enemy)";
        if (name.StartsWith("Scarab of ", StringComparison.Ordinal)) return "Misc." + kind;
        if (name.StartsWith("Horned Scarab", StringComparison.Ordinal)) return "Horned" + kind;
        return name.IndexOf(" Scarab", StringComparison.Ordinal) is > 0 and var at ? name[..at] : OtherSection;
    }
    public int Pages(int rows) => Math.Max(1, (Visible.Count + rows - 1) / rows);
    public void Turn(int by, int rows) => Page = Math.Clamp(Page + by, 0, Pages(rows) - 1);
    public DropEntry? Row(int row, int rows) => row >= 0 && row < rows ? Visible.ElementAtOrDefault(Page * rows + row) : null;
    public void Select(DropEntry entry)
    {
        if (!IsHeader(entry)) Selected = entry;
        else if (!_open.Remove(entry.Key[1..])) _open.Add(entry.Key[1..]);
    }

    public double Value(DropEntry e) => _pending.TryGetValue((e.Group, e.Key), out double v) ? v : e.Value;
    public bool Changed(DropEntry e) => _pending.ContainsKey((e.Group, e.Key));

    public void Set(DropEntry e, double value)
    {
        if (!double.IsFinite(value) || IsHeader(e)) return;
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
        if (ScarabChance(e) is { } chance) return chance <= 0 ? "never" : OneIn(1 / chance);
        if (IsHeader(e)) return "";
        double value = Value(e);
        if (Of(e).Max > 100) return value == 100 ? "normal" : "x" + (value / 100).ToString("0.####", CultureInfo.InvariantCulture);
        if (value <= 0) return "never";
        double total = !Of(e).Share ? 100 : _entries.Where(x => x.Group == e.Group).Sum(x => Of(e).Fixed ? x.Default : Value(x));
        return OneIn(total / value);
    }

    static string OneIn(double n) => n < 1.005 ? "always" : "1 in " + n.ToString(n < 10 ? "0.#" : "N0", CultureInfo.InvariantCulture);

    /// <summary>The chance that a scarab or card that drops is this one (or, for a section, one of these): its tier's share
    /// of the tiers times its share of its tier. Null for anything else.</summary>
    public double? ScarabChance(DropEntry e)
    {
        if (IsHeader(e))
        {
            string group = e.Group == "scarabs" ? ScarabWeights : e.Group;
            return e.Key == "#" + TierSection || group is not (ScarabWeights or CardWeights) ? null
                : _entries.Where(x => x.Group == group && SectionOf(x) == e.Key[1..]).Sum(x => ScarabChance(x) ?? 0);
        }
        if (!IsWeight(e)) return null;
        var weights = _entries.Where(x => x.Group == e.Group && x.Pool == e.Pool).Sum(Value);
        if (weights <= 0) return 0;
        var tiers = _entries.Where(x => x.Group == TiersOf(e.Group)).ToList();
        double total = tiers.Sum(Value);
        // Without its tier (an older server): its share of all of them.
        double tier = e.Pool is null ? 1 : total <= 0 ? 0 : tiers.Where(t => t.Key == e.Pool).Sum(Value) / total;
        return tier * Value(e) / weights;
    }

    public static string Percent(double v) => v.ToString("0.##############", CultureInfo.InvariantCulture) + "%";

    /// <summary>A number as a person writes it ("0,5 %", "0.5"), or null; <see cref="Set"/> keeps it within its group's limit.</summary>
    public static double? Parse(string? text) =>
        double.TryParse(text?.Trim().TrimEnd('%').Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)
        && v >= 0 ? v : null;

    static double Round(double v) => v == 0 ? 0 : double.Parse(v.ToString("G4", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
