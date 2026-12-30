using System.Globalization;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>A row of the table: a title over some rows, a type that opens, one of its scarabs or cards, or any other.</summary>
public enum RowKind { Caption, Type, Child, Plain }

/// <summary>What the tab shows and the changes not saved yet; no game types.</summary>
public sealed class DropEditor
{
    public enum SortColumn { None, Chance, Odds, Default }

    /// <param name="Section">The part of the group list it is under.</param>
    /// <param name="Share">The values are shares of a pool; otherwise each is a chance of its own.</param>
    /// <param name="Fixed">The pool is the defaults' total, so changing one share leaves the others' chances as they are.</param>
    public sealed record Group(string Id, string Section, string Title, bool Share, string Line1, string Line2, double Max = 100, bool Fixed = false);

    public static readonly string[] Sections = ["Currency", "Endgame", "Items", "Cards", "Global"];

    public static readonly Group[] Groups =
    [
        new("currency", "Currency", "Currency", true, "Orbs from monsters, chests and strongboxes.", "Changing one leaves the others as they are.", Fixed: true),
        new("common", "Currency", "Common currency", false, "Fewer drops of the commonest orbs and scrolls,", "some of them as stacks. The rest are single."),
        new("tainted", "Currency", "Tainted", true, "Tainted currency from Beyond.", "Raising one makes the others a little rarer."),
        new("chisels", "Currency", "Maven's Chisels", true, "Which chisel it is when one drops.", "Raising one makes the others a little rarer."),
        new("astrolabes", "Currency", "Astrolabes", true, "Which Astrolabe it is when one drops.", "Raising one makes the others a little rarer."),
        new("embers", "Currency", "Embers", true, "Which Ember The Black Star drops.", "Raising one makes the others a little rarer."),
        new("ichors", "Currency", "Ichors", true, "Which Ichor The Infinite Hunger drops.", "Raising one makes the others a little rarer."),
        new("bosses", "Endgame", "Bosses", false, "Chance per kill of that boss.", "Replaces the server's own chance."),
        new("maps", "Endgame", "Maps", false, "Map chances inside maps.", "The map's item quantity counts on top."),
        new("rarities", "Items", "Item rarity", false, "What equipment is when a monster drops it.", "The rest is normal. Item rarity counts on top."),
        new("uniques", "Items", "Uniques", true, "How often uniques drop: all, a tier, a type or one.", "Changing one leaves the others as they are.", Fixed: true),
        new("quality", "Items", "Quality", false, "Weapons, armour and flasks that drop.", "The rest has no quality."),
        new("scarabs", "Endgame", "Scarabs", true, "A tier first, then a scarab of it by weight.", "Click a type to open its scarabs."),
        new("cardTiers", "Cards", "Card tiers", true, "How often each tier drops in maps. T0: chase cards.", "Changing one leaves the others as they are.", Fixed: true),
        new("cardWeights", "Cards", "Cards", true, "Every card by its tier: open one to change.", "Changing one leaves the others as they are.", 10000, Fixed: true),
        new("quantity", "Global", "Quantity", false, "How much monsters drop. 100% is normal,", "200% is twice as much.", 1000),
    ];

    /// <summary>The scarabs' weights; they show in the Scarabs group, by type.</summary>
    public const string ScarabWeights = "scarabWeights";

    /// <summary>The cards' weights; they have a group of their own, by tier.</summary>
    public const string CardWeights = "cardWeights";

    /// <summary>The highest value a chance, a weight or a rate of a settings group may have.</summary>
    public static double MaxOf(string group) => group switch
    {
        UniqueSorts.Types => 10_000,
        UniqueSorts.Items => 1_000_000,
        _ => Groups.FirstOrDefault(g => g.Id == group)?.Max ?? 100,
    };

    /// <summary>A rate in percent of the usual: of a type of uniques, of one unique, or of all.</summary>
    public static bool IsRate(DropEntry e) => e.Group is UniqueSorts.Types or UniqueSorts.Items;

    /// <summary>A unique only a source of its own drops (a boss, a league, a recipe): its row says how many of those drops stay.</summary>
    static bool HasOwnSource(DropEntry e) => e.Group == UniqueSorts.Items && UniqueSorts.HasOwnSource(e.Pool);

    /// <summary>The row shows how much is left of the usual, not a share of the unique drops: such a unique, or a type that has
    /// no others (maps).</summary>
    public bool OfItsUsual(DropEntry e) => HasOwnSource(e) || IsSources(e) || IsUniqueType(e) && UniquesOf(e) is { Count: > 0 } all && all.All(HasOwnSource);

    /// <summary>The title over those uniques in an open type.</summary>
    const string OwnSection = "From a boss, league or recipe";

    static bool IsUniqueType(DropEntry e) => e.Group == UniqueSorts.Types && e.Key is not (UniqueSorts.All or UniqueSorts.Sources);
    static bool IsSources(DropEntry e) => e.Group == UniqueSorts.Types && e.Key == UniqueSorts.Sources;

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
    const string TierSection = "Tier chances", TypeSection = "Types", OtherSection = "Other";

    /// <summary>The types that come after the others, in this order. Misc. and Horned scarabs are split by what their
    /// map modifier changes: the monsters (enemy) or the rest of the area.</summary>
    static readonly string[] LastSections = ["Misc. (enemy)", "Misc. (area)", "Horned (enemy)", "Horned (area)", OtherSection];
    static readonly HashSet<string> AreaScarabs = new(StringComparer.Ordinal)
    {
        "Scarab of Stability", "Scarab of the Sinistral", "Scarab of the Dextral", "Scarab of Radiant Storms",
        "Horned Scarab of Preservation", "Horned Scarab of Awakening", "Horned Scarab of Glittering",
    };

    readonly HashSet<string> _open = [];
    readonly Dictionary<(string, string), double> _pending = [];
    readonly Dictionary<(string, string), double> _rank = [];
    DropEntry[] _entries = [];

    // The uniques, by tier and by type, and the tiers' and types' own rows: each unique's chance is made of these.
    List<DropEntry> _uniques = [];
    Dictionary<string, List<DropEntry>> _byTier = [], _byType = [];
    Dictionary<(string Group, string Key), DropEntry> _rates = [];
    double _tierTotal;

    // The defaults' totals: the card weights of each tier, and the card tiers.
    Dictionary<string, double> _cardTotals = [];
    double _cardShares;

    public int GroupIndex { get; private set; }
    public int Page { get; private set; }

    // From page _slidFrom on, the pages start _slid rows later, so a type opened at the foot of one is whole on it.
    int _slid, _slidFrom;

    /// <summary>There is something before what the page shows: a page, or rows that made way for an opened type.</summary>
    public bool CanTurnBack => Page > 0 || _slid > 0;
    public DropEntry? Selected { get; private set; }
    public bool Loaded => _entries.Length > 0;
    public int PendingCount => _pending.Count;
    public IReadOnlyList<DropEntry> Entries => _entries;
    public Group Current => Groups[GroupIndex];
    public SortColumn SortedBy { get; private set; }
    public bool LowestFirst { get; private set; }

    /// <summary>What is searched for, in every group at once; empty shows the picked group.</summary>
    public string Search { get; private set; } = "";
    public bool Searching => Search.Length > 0;
    DropEntry? _before;

    /// <summary>Items that never drop are left out of the list. A search still finds them, so they can be brought back.</summary>
    public bool HideOff { get; private set; }

    public void ToggleHideOff()
    {
        HideOff = !HideOff;
        (Page, _slid) = (0, 0);
    }

    /// <summary>How many items of the picked group never drop.</summary>
    public int OffCount => _entries.Count(e => GroupOf(e.Group) == Current.Id && IsItem(e) && IsOff(e));

    /// <summary>What the button that hides them says.</summary>
    public string HideText => HideOff ? $"Show disabled ({OffCount})" : "Hide disabled";

    /// <summary>An item: not a tier, a map chance or another setting, which stay where they are.</summary>
    public static bool IsItem(DropEntry e) => e.Group is "currency" or "tainted" or "chisels" or "astrolabes" or "embers" or "ichors" or "bosses"
        or ScarabWeights or CardWeights or UniqueSorts.Items;

    /// <summary>It never drops: by its own value, or because its tier or type is off.</summary>
    bool IsOff(DropEntry e) => e.Group == UniqueSorts.Items ? UniqueChance(e, Value) is 0
        : Value(e) <= 0 || IsWeight(e) && e.Pool is { } tier && _rates.TryGetValue((TiersOf(e.Group), tier), out var t) && Value(t) <= 0;

    bool Listed(DropEntry e) => !HideOff || !(IsItem(e) && IsOff(e));

    /// <summary>Searches every group for names with all of these words; empty goes back to the picked group, or to the
    /// place of the row picked meanwhile.</summary>
    public void Seek(string text, int rows)
    {
        text = text.Trim();
        if (text == Search) return;
        if (!Searching) _before = Selected;
        Search = text;
        (Page, _slid) = (0, 0);
        if (Searching || Selected is not { } found || found == _before) return;
        _open.Add(found.Group == UniqueSorts.Items ? "unique " + found.Type : SectionOf(found) ?? "");
        GoTo(Math.Max(0, Visible.ToList().IndexOf(found)) / Math.Max(1, rows), rows);
    }

    /// <summary>What the search found, under the title of each group.</summary>
    List<DropEntry> Found()
    {
        string[] words = Bare(Search).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rows = new List<DropEntry>();
        foreach (var group in _entries.Where(e => Bare(e.Label) is var name && words.All(w => name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .GroupBy(e => GroupOf(e.Group)).OrderBy(g => Array.FindIndex(Groups, x => x.Id == g.Key)))
        {
            rows.Add(new(group.Key, "##" + Of(group.First()).Title, Of(group.First()).Title, 0, 0));
            // A type of uniques opens here too; what it lists is not listed again.
            var types = Ordered(group.Where(IsUniqueType)).ToList();
            foreach (var type in types)
            {
                rows.Add(type);
                if (IsOpen(type)) rows.AddRange(Opened(type, _ => true));
            }
            rows.AddRange(Ordered(group.Where(e => !IsUniqueType(e) && !types.Any(t => e.Group == UniqueSorts.Items && t.Key == e.Type && IsOpen(t)))));
        }
        return rows;
    }

    /// <summary>"Maven's" is found as "mavens" too.</summary>
    static string Bare(string text) => text.Replace("'", "").Replace("\u2019", "");

    public IReadOnlyList<DropEntry> Visible
    {
        get
        {
            if (Searching) return Found();
            if (Current.Id == UniqueSorts.Tiers) return _entries.Length == 0 ? [] : UniqueRows();
            var list = _entries.Where(e => GroupOf(e.Group) == Current.Id && Listed(e)).ToList();
            if (!list.Any(e => SectionOf(e) is not null)) return [.. Ordered(list)];
            // Sections that open and close, each sorted inside.
            var result = new List<DropEntry>();
            foreach (var section in list.GroupBy(e => SectionOf(e) ?? OtherSection)
                .OrderBy(s => s.Key == TierSection ? -2 : Array.IndexOf(LastSections, s.Key)).ThenBy(s => s.Key, StringComparer.Ordinal))
            {
                if (section.Key == TierSection)
                {
                    result.Add(Caption(TierSection));
                    result.AddRange(Ordered(section));
                    continue;
                }
                if (Current.Id == "scarabs" && result.All(e => e.Label != TypeSection)) result.Add(Caption(TypeSection));
                DropEntry type = new(Current.Id, "#" + section.Key, $"{section.Key} ({section.Count()})", 0, 0);
                result.Add(type);
                if (IsOpen(type)) result.AddRange(Ordered(section));
            }
            return result;
        }
    }

    double Rank(DropEntry e) => _rank.GetValueOrDefault((e.Group, e.Key));
    IEnumerable<DropEntry> Ordered(IEnumerable<DropEntry> l) =>
        SortedBy == SortColumn.None ? l : LowestFirst ? l.OrderBy(Rank) : l.OrderByDescending(Rank);

    /// <summary>The uniques: all of them, the tiers, then the types under their titles. A type opens to its uniques, the
    /// rarest tier first.</summary>
    List<DropEntry> UniqueRows()
    {
        List<DropEntry> rows = [.. _entries.Where(e => e.Group == UniqueSorts.Types && !IsUniqueType(e)), Caption(TierSection),
            .. Ordered(_entries.Where(e => e.Group == UniqueSorts.Tiers))];
        foreach (var (title, types) in UniqueSorts.Families)
        {
            var found = types.Select(t => _entries.FirstOrDefault(e => e.Group == UniqueSorts.Types && e.Key == t)).OfType<DropEntry>().ToList();
            if (HideOff) found.RemoveAll(t => !UniquesOf(t).Any(Listed));
            if (found.Count == 0) continue;
            rows.Add(Caption(title));
            foreach (var type in Ordered(found))
            {
                rows.Add(type);
                if (IsOpen(type)) rows.AddRange(Opened(type, Listed));
            }
        }
        return rows;
    }

    /// <summary>What an open type of uniques lists: those that drop anywhere, then the others under a title of their own.</summary>
    IEnumerable<DropEntry> Opened(DropEntry type, Func<DropEntry, bool> listed)
    {
        var uniques = UniquesOf(type).Where(listed).ToList();
        var own = uniques.Where(HasOwnSource).ToList();
        return Ordered(uniques.Where(e => !HasOwnSource(e))).Concat(own.Count > 0 ? Ordered(own).Prepend(Caption(OwnSection)) : []);
    }

    /// <summary>The uniques of a type, of a tier, or all of them.</summary>
    IReadOnlyList<DropEntry> UniquesOf(DropEntry e) => e.Key == UniqueSorts.All ? _uniques
        : IsSources(e) ? [.. _uniques.Where(HasOwnSource)]
        : e.Group == UniqueSorts.Tiers ? [.. _uniques.Where(u => UniqueSorts.SwitchOf(u.Pool) == e.Key)]
        : _byType.GetValueOrDefault(e.Key) ?? [];

    DropEntry Caption(string text) => new(Current.Id, "##" + text, text, 0, 0);

    public static RowKind KindOf(DropEntry e) => IsCaption(e) ? RowKind.Caption : IsHeader(e) || IsUniqueType(e) ? RowKind.Type
        : IsWeight(e) || e.Group == UniqueSorts.Items ? RowKind.Child : RowKind.Plain;

    /// <summary>A type's name, and how many items it has.</summary>
    public (string Name, int Count) NameOf(DropEntry type) => IsUniqueType(type) ? (type.Label, UniquesOf(type).Count(e => Searching || Listed(e))) : TypeName(type);

    /// <summary>What the items of the group are called, one of them.</summary>
    public string ItemWord => WordOf(Current.Id);

    public static string WordOf(string group) => GroupOf(group) switch { "cardTiers" or "cardWeights" => "card", UniqueSorts.Tiers => "unique", _ => "scarab" };

    /// <summary>A type's name without the number of its items, and that number ("Abyss (5)" is "Abyss" and 5).</summary>
    public static (string Name, int Count) TypeName(DropEntry type)
    {
        int at = type.Label.LastIndexOf(" (", StringComparison.Ordinal);
        return at > 0 && int.TryParse(type.Label[(at + 2)..].TrimEnd(')'), out int count) ? (type.Label[..at], count) : (type.Label, 0);
    }

    /// <summary>The highest chance shown for a type and for a plain row: the longest bars. A type's items are measured
    /// against the types, so their bars add up to its own. 0 in a group whose chances are not shares.</summary>
    public (double Types, double Plain) TopChances()
    {
        if (!Current.Share || Searching) return (0, 0);
        double types = 0, plain = 0;
        foreach (var e in Visible)
            if (OfItsUsual(e)) continue;
            else if (KindOf(e) == RowKind.Type) types = Math.Max(types, Chance(e) ?? 0);
            else if (KindOf(e) == RowKind.Plain && !IsRate(e)) plain = Math.Max(plain, Chance(e) ?? 0);
        return (types, plain);
    }

    /// <summary>What stands after a caption.</summary>
    public string Note(DropEntry caption) => Searching ? "" : caption.Label switch
    {
        TierSection when caption.Group == UniqueSorts.Tiers => "how rare a unique is",
        TierSection => $"total {ChanceText(_entries.Where(e => e.Group == caption.Group).Sum(Value))}",
        OwnSection => "100% is as usual",
        TypeSection => $"{Visible.Count(e => KindOf(e) == RowKind.Type)} types - scarabs of the type, all tiers",
        _ => UniqueSorts.Families.FirstOrDefault(f => f.Title == caption.Label) is { Types: { } types }
            ? $"{types.Sum(t => _byType.GetValueOrDefault(t)?.Count(Listed) ?? 0)} uniques" : "",
    };

    public bool IsOpen(DropEntry type) => _open.Contains(OpenKey(type));
    static string OpenKey(DropEntry type) => IsHeader(type) ? type.Key[1..] : "unique " + type.Key;

    /// <summary>Highest first; again for lowest first; a third time for the usual order.</summary>
    public void Sort(SortColumn by)
    {
        if (by != SortedBy) (SortedBy, LowestFirst) = (by, false);
        else if (!LowestFirst) LowestFirst = true;
        else (SortedBy, LowestFirst) = (SortColumn.None, false);
        (Page, _slid) = (0, 0);
        Reorder();
    }

    // The order is kept until the next sort, group or load, so a row stays in place while its value is being edited.
    // Odds only divide by the group's total, so they sort as the chances do.
    void Reorder()
    {
        _rank.Clear();
        // By what the columns show: for scarabs and cards their chance, not the raw weight (a type mixes tiers).
        foreach (var e in _entries)
            _rank[(e.Group, e.Key)] = SortedBy == SortColumn.Default ? DefaultChance(e) ?? e.Default : Chance(e) ?? Value(e);
    }

    /// <summary>Takes the server's values; changes not saved yet stay.</summary>
    public void Load(DropEntry[] entries)
    {
        _entries = entries;
        _uniques = [.. entries.Where(e => e.Group == UniqueSorts.Items).OrderBy(HasOwnSource).ThenBy(e => e.Pool, StringComparer.Ordinal).ThenBy(e => e.Label, StringComparer.OrdinalIgnoreCase)];
        _byTier = _uniques.GroupBy(e => e.Pool ?? "").ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        _byType = _uniques.GroupBy(e => e.Type ?? "").ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        _rates = entries.Where(e => e.Group is UniqueSorts.Tiers or UniqueSorts.Types or "scarabs" or "cardTiers").GroupBy(e => (e.Group, e.Key)).ToDictionary(g => g.Key, g => g.First());
        _cardTotals = entries.Where(e => e.Group == CardWeights).GroupBy(e => e.Pool ?? "").ToDictionary(g => g.Key, g => g.Sum(e => e.Default), StringComparer.Ordinal);
        _cardShares = entries.Where(e => e.Group == "cardTiers").Sum(e => e.Default);
        _tierTotal = _rates.Values.Where(e => e.Group == UniqueSorts.Tiers).Sum(e => e.Default);
        foreach (var key in _pending.Keys.ToList())
            if (entries.FirstOrDefault(e => (e.Group, e.Key) == key) is not { } e || e.Value == _pending[key]) _pending.Remove(key);
        Reorder();
        if (Selected is { } old) Selected = entries.FirstOrDefault(e => e.Group == old.Group && e.Key == old.Key);
        Selected ??= Visible.FirstOrDefault(e => !IsHeader(e));
    }

    public void SelectGroup(int index)
    {
        if (index < 0 || index >= Groups.Length) return;
        Search = "";
        (GroupIndex, Page, _slid) = (index, 0, 0);
        Reorder();
        Selected = Visible.FirstOrDefault(e => !IsHeader(e));
    }

    public static Group Of(DropEntry e) => Groups.First(g => g.Id == GroupOf(e.Group));
    static string GroupOf(string group) => group switch
    {
        ScarabWeights => "scarabs",
        UniqueSorts.Types or UniqueSorts.Items => UniqueSorts.Tiers,
        _ => group,
    };

    /// <summary>A row that stands for others: a type, which a click opens or closes, or a caption.</summary>
    public static bool IsHeader(DropEntry e) => e.Key.StartsWith('#');

    /// <summary>A title over rows that are always there.</summary>
    public static bool IsCaption(DropEntry e) => e.Key.StartsWith("##", StringComparison.Ordinal);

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
    public int Pages(int rows) => Math.Max(1, (Visible.Count - _slid + rows - 1) / rows);

    public void GoTo(int page, int rows)
    {
        Page = Math.Clamp(page, 0, Pages(rows) - 1);
        if (Page < _slidFrom || _slid >= Visible.Count) _slid = 0;
    }

    /// <summary>Back from a page that made way for an opened type first shows the rows that went off its top.</summary>
    public void Turn(int by, int rows)
    {
        if (by < 0 && _slid > 0 && Page == _slidFrom) _slid = 0;
        else GoTo(Page + by, rows);
    }

    public DropEntry? Row(int row, int rows) => row >= 0 && row < rows ? Visible.ElementAtOrDefault(Page * rows + _slid + row) : null;

    /// <summary>Selects a row of the page. A type opens on the page it is on: where its rows do not fit under it, the page
    /// moves up by as many as are missing. One taller than the page starts at the top. Closed, the page is as it was.</summary>
    public void Click(int row, int rows)
    {
        if (Row(row, rows) is not { } entry) return;
        Select(entry);
        if (KindOf(entry) != RowKind.Type) return;
        var all = Visible;
        int usual = Page * rows, at = usual + _slid + row, last = at;
        bool open = IsOpen(entry);
        while (open && last + 1 < all.Count && KindOf(all[last + 1]) == RowKind.Child) last++;
        int start = open ? usual + _slid : usual;
        if (last >= start + rows) start = Math.Min(at, last - rows + 1);
        (_slid, _slidFrom) = (start - usual, Page);
        GoTo(Page, rows); // closing a type can leave fewer pages
    }

    public void Select(DropEntry entry)
    {
        if (IsCaption(entry)) return;
        if (!IsHeader(entry)) Selected = entry;
        // A row found by a search: the panel beside it, and the list after the search, are its group's.
        if (Searching) GroupIndex = Array.FindIndex(Groups, g => g.Id == GroupOf(entry.Group));
        if (KindOf(entry) == RowKind.Type && !_open.Remove(OpenKey(entry))) _open.Add(OpenKey(entry));
    }

    public double Value(DropEntry e) => _pending.TryGetValue((e.Group, e.Key), out double v) ? v : e.Value;
    public bool Changed(DropEntry e) => _pending.ContainsKey((e.Group, e.Key));

    public void Set(DropEntry e, double value)
    {
        if (!double.IsFinite(value) || IsHeader(e)) return;
        value = Round(Math.Clamp(value, 0, MaxOf(e.Group)));
        // The exact value is kept, so resetting or stepping back leaves nothing to save.
        if (value == Round(e.Value)) _pending.Remove((e.Group, e.Key));
        else _pending[(e.Group, e.Key)] = value;
    }

    /// <summary>Multiplies the selected chance; from 0, a raise starts at 0.001%.</summary>
    public void Multiply(double by)
    {
        if (Selected is not { } e) return;
        double now = Value(e);
        Set(e, now == 0 ? (by > 1 ? (MaxOf(e.Group) > 100 ? 1 : 0.001) : 0) : now * by);
    }

    /// <summary>Goes back to a chance's default, exactly.</summary>
    public void Reset(DropEntry e)
    {
        if (e.Default == e.Value) _pending.Remove((e.Group, e.Key));
        else _pending[(e.Group, e.Key)] = e.Default;
    }

    /// <summary>Puts a preset in place of everything, to be looked at and then saved: what it does not name goes back to
    /// its default. Gives how many of its chances the mod has, and how many it does not.</summary>
    public (int Used, int Unknown) UsePreset(IReadOnlyList<DropChange> values)
    {
        ResetAll();
        var mine = _entries.ToDictionary(e => (e.Group, e.Key));
        int used = 0;
        foreach (var v in values)
            if (mine.TryGetValue((v.Group, v.Key), out var e)) { Set(e, v.Value); used++; }
        return (used, values.Count - used);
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

    /// <summary>The server changed this one outside the tab (the hotkey): it replaces a change not saved yet.</summary>
    public void Took(DropChange change)
    {
        _pending.Remove((change.Group, change.Key));
        if (Loaded) Saved([change]);
    }

    /// <summary>The real chance as one in how many, over its pool for a share.</summary>
    public string Odds(DropEntry e)
    {
        if (ScarabChance(e) is { } chance) return chance <= 0 ? "never" : OneIn(1 / chance);
        if (IsHeader(e)) return "";
        if (e.Group == "cardTiers") return Chance(e) is > 0 and var card ? OneIn(100 / card) : "never";
        if (OfItsUsual(e))
            return UniqueChance(e, Value) switch { 0 => "never", 1 => "as usual", var kept => $"x{kept!.Value.ToString("0.####", CultureInfo.InvariantCulture)}" };
        if (UniqueChance(e, Value) is { } unique)
            return unique <= 0 ? "never" : e.Key != UniqueSorts.All ? OneIn(1 / unique)
                : Math.Abs(unique - 1) < 0.0005 ? "as usual" : "x" + ChanceText(unique).TrimEnd('%');
        double value = Value(e);
        if (Of(e).Max > 100) return value == 100 ? "normal" : "x" + (value / 100).ToString("0.####", CultureInfo.InvariantCulture);
        if (value <= 0) return "never";
        double total = !Of(e).Share ? 100 : _entries.Where(x => x.Group == e.Group).Sum(x => Of(e).Fixed ? x.Default : Value(x));
        return OneIn(total / value);
    }

    static string OneIn(double n) => n < 1.005 ? "always" : "1 in " + n.ToString(n < 10 ? "0.#" : "N0", CultureInfo.InvariantCulture);

    /// <summary>The chance that a scarab or card that drops is this one (or, for a section, one of these): its tier's share
    /// of the tiers times its share of its tier. Cards are measured against the defaults' totals, as the uniques: each
    /// stands alone, so one changed leaves the others as they are. Null for anything else.</summary>
    public double? ScarabChance(DropEntry e) => ScarabChance(e, Value);

    double? ScarabChance(DropEntry e, Func<DropEntry, double> value)
    {
        if (IsHeader(e))
        {
            string group = WeightsOf(e.Group);
            return IsCaption(e) || group is not (ScarabWeights or CardWeights) ? null
                : _entries.Where(x => x.Group == group && SectionOf(x) == e.Key[1..]).Sum(x => ScarabChance(x, value) ?? 0);
        }
        if (!IsWeight(e)) return null;
        if (e.Group == CardWeights)
            return CardTier(e.Pool, value) * (_cardTotals.GetValueOrDefault(e.Pool ?? "") is > 0 and var usual ? value(e) / usual : 0);
        var weights = _entries.Where(x => x.Group == e.Group && x.Pool == e.Pool).Sum(value);
        if (weights <= 0) return 0;
        var tiers = _entries.Where(x => x.Group == TiersOf(e.Group)).ToList();
        double total = tiers.Sum(value);
        // Without its tier (an older server): its share of all of them.
        double tier = e.Pool is null ? 1 : total <= 0 ? 0 : tiers.Where(t => t.Key == e.Pool).Sum(value) / total;
        return tier * value(e) / weights;
    }

    /// <summary>A card tier's share of the usual card drops; 1 for cards without a tier (an older server).</summary>
    double CardTier(string? tier, Func<DropEntry, double> value) =>
        tier is null ? 1 : _cardShares <= 0 ? 0 : _entries.Where(x => x.Group == "cardTiers" && x.Key == tier).Sum(value) / _cardShares;

    /// <summary>How many of the usual unique drops are this unique, or of this tier or type, or any: the tier's share times
    /// the rates. Each stands alone, so one set rarer leaves fewer uniques and not more of the others. Null for what is
    /// no unique.</summary>
    double? UniqueChance(DropEntry e, Func<DropEntry, double> value)
    {
        if (IsHeader(e) || GroupOf(e.Group) != UniqueSorts.Tiers) return null;
        // One with a source of its own, or a type of only such: how many of the usual drops stay.
        if (OfItsUsual(e))
            return HasOwnSource(e) ? UniqueSorts.Kept(UniqueSorts.SwitchOf(e.Pool) is { } own && _rates.TryGetValue((UniqueSorts.Tiers, own), out var t) ? value(t) : 1,
                    Rate(e.Type ?? "") * 100, value(e), Rate(UniqueSorts.All) * 100, Rate(UniqueSorts.Sources) * 100)
                : IsSources(e) ? Rate(UniqueSorts.All) <= 0 ? 0 : Math.Min(1, value(e) / 100)
                : value(e) <= 0 || Rate(UniqueSorts.All) <= 0 ? 0 : 1;
        if (e.Group == UniqueSorts.Items) return One(e);
        // Without its uniques (none reached the tab) a tier is what it is set to.
        return _uniques.Count == 0 ? value(e) / 100 : UniquesOf(e).Where(u => !HasOwnSource(u)).Sum(One);

        double Rate(string key) => _rates.TryGetValue((UniqueSorts.Types, key), out var r) ? value(r) / 100 : 1;

        double One(DropEntry u)
        {
            return _tierTotal <= 0 || !_rates.TryGetValue((UniqueSorts.Tiers, u.Pool ?? ""), out var tier) ? 0
                : tier.Default / _tierTotal / _byTier[u.Pool!].Count
                    * UniqueSorts.Rate(value(tier), tier.Default, Rate(u.Type ?? "") * 100, value(u), Rate(UniqueSorts.All) * 100);
        }
    }

    /// <summary>What turns a unique off that is not turned off itself: its tier, its type or one of the rows for many; null for a
    /// unique that drops, or that is itself set to 0.</summary>
    public string? OffBy(DropEntry e)
    {
        if (e.Group != UniqueSorts.Items || Value(e) <= 0 || !IsOff(e)) return null;
        bool Zero(string group, string? key) => key is not null && _rates.TryGetValue((group, key), out var r) && Value(r) <= 0;
        return Zero(UniqueSorts.Tiers, UniqueSorts.SwitchOf(e.Pool)) ? UniqueSorts.SwitchOf(e.Pool)
            : new[] { e.Type, HasOwnSource(e) ? UniqueSorts.Sources : null, UniqueSorts.All }.FirstOrDefault(key => Zero(UniqueSorts.Types, key));
    }

    /// <summary>The panel's line for a unique something else turns off, and how to keep it.</summary>
    public static string OffLine(string by) => by == UniqueSorts.Sources ? "by Boss/league (0%)" : $"by {by} (0%)";
    public const string OffHelp = "To keep only this one, set its own rate, e.g. 99%.";

    /// <summary>Rows that show a computed chance, not the value as set.</summary>
    public static bool Computed(DropEntry e) =>
        IsHeader(e) || IsWeight(e) || e.Group is "scarabs" or "cardTiers" || GroupOf(e.Group) == UniqueSorts.Tiers;

    /// <summary>The weight group whose tiers a group holds ("scarabs" -> scarab weights), or the group itself.</summary>
    static string WeightsOf(string group) => group switch { "scarabs" => ScarabWeights, "cardTiers" => CardWeights, _ => group };

    /// <summary>What the Chance column shows, in percent. For scarabs and cards it is the same on every row: the share
    /// of all of them that drop (a tier's share; a type's or one scarab's chance). Elsewhere the value itself.</summary>
    public double? Chance(DropEntry e) => ChanceOf(e, Value);

    /// <summary><see cref="Chance"/> with every value at its default.</summary>
    public double? DefaultChance(DropEntry e) => ChanceOf(e, x => x.Default);

    double? ChanceOf(DropEntry e, Func<DropEntry, double> value)
    {
        if (ScarabChance(e, value) is { } share) return share * 100;
        if (IsHeader(e)) return null;
        if (UniqueChance(e, value) is { } unique) return unique * 100;
        // A card tier is what its cards are; without its cards (none reached the tab), what it is set to.
        if (e.Group == "cardTiers")
            return CardTier(e.Key, value) * 100 * (_cardTotals.GetValueOrDefault(e.Key) is > 0 and var usual
                ? _entries.Where(x => x.Group == CardWeights && x.Pool == e.Key).Sum(value) / usual : 1);
        if (e.Group == "scarabs")
        {
            double total = _entries.Where(x => x.Group == e.Group).Sum(value);
            return total <= 0 ? 0 : value(e) / total * 100;
        }
        return value(e);
    }

    /// <summary>+1 when the chance is above its default, -1 below, 0 the same (or no chance).</summary>
    public int Trend(DropEntry e)
    {
        if (Chance(e) is not { } now || DefaultChance(e) is not { } then) return 0;
        double gap = now - then;
        return Math.Abs(gap) <= 1e-9 * Math.Max(1, Math.Abs(then)) ? 0 : Math.Sign(gap);
    }

    /// <summary>Changes not saved yet in a group (Scarabs counts the scarabs' weights too).</summary>
    public int ChangedIn(int groupIndex) =>
        groupIndex < 0 || groupIndex >= Groups.Length ? 0 : _pending.Keys.Count(k => GroupOf(k.Item1) == Groups[groupIndex].Id);

    /// <summary>The scarabs or cards a tier row or a type's header stands for, highest chance first; nothing for others.</summary>
    public IReadOnlyList<DropEntry> Gives(DropEntry e)
    {
        IEnumerable<DropEntry> found;
        if (IsHeader(e))
        {
            if (IsCaption(e)) return [];
            string group = WeightsOf(e.Group);
            found = _entries.Where(x => x.Group == group && SectionOf(x) == e.Key[1..]);
        }
        else if (e.Group is "scarabs" or "cardTiers")
            found = _entries.Where(x => x.Group == WeightsOf(e.Group) && x.Pool == e.Key);
        else return IsUniqueType(e) || IsSources(e) || e.Group == UniqueSorts.Tiers ? [.. UniquesOf(e).OrderBy(HasOwnSource).ThenByDescending(x => UniqueChance(x, Value) ?? 0)] : [];
        return [.. found.OrderByDescending(x => ScarabChance(x) ?? 0)];
    }

    /// <summary>A computed chance, short: three significant digits (two at most after a whole number), no exponent.</summary>
    public static string ChanceText(double v)
    {
        if (v <= 0 || !double.IsFinite(v)) return "0%";
        int decimals = Math.Clamp(2 - (int)Math.Floor(Math.Log10(v)), 0, 8);
        if (v >= 1) decimals = Math.Min(decimals, 2);
        double rounded = Math.Round(v, decimals, MidpointRounding.AwayFromZero);
        return rounded.ToString("0." + new string('#', Math.Max(decimals, 1)), CultureInfo.InvariantCulture) + "%";
    }

    public static string Percent(double v) => v.ToString("0.##############", CultureInfo.InvariantCulture) + "%";

    /// <summary>The current value as the number box holds it.</summary>
    public string NumberText(DropEntry e) => Value(e).ToString("0.##############", CultureInfo.InvariantCulture);

    /// <summary>What a row is, for the panel that edits it.</summary>
    public static string Help(Group group, DropEntry? e) => e?.Group switch
    {
        "scarabs" => "Scarab tier. A tier is rolled first, then a scarab of that tier by weight.",
        ScarabWeights => $"A scarab of the {e.Pool ?? "same"} tier. Raising its weight takes from the others of that tier.",
        UniqueSorts.Tiers => "How many of the usual uniques are of this tier. 0% turns off all of it.",
        UniqueSorts.Types when e.Key == UniqueSorts.All => "How many uniques drop in all. 100% is as usual, 0% is none.",
        UniqueSorts.Types when IsSources(e) => "Only from a boss, league or recipe. 50% keeps half, 0% none.",
        UniqueSorts.Types => "How often they drop: 100% is as usual. Never drop turns them all off.",
        UniqueSorts.Items when HasOwnSource(e) => "Only from a boss, league or recipe. 50% keeps half, 0% none.",
        UniqueSorts.Items => $"{UniqueSorts.Short(e.Pool ?? "")} unique. 100% is as usual, 200% is twice as often, 0% is never.",
        "cardTiers" => "How many of the usual cards are of this tier. The others stay.",
        _ => $"{group.Line1} {group.Line2}",
    };

    /// <summary>A number as a person writes it ("0,5 %", "0.5"), or null; <see cref="Set"/> keeps it within its group's limit.</summary>
    public static double? Parse(string? text) =>
        double.TryParse(text?.Trim().TrimEnd('%').Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)
        && v >= 0 ? v : null;

    static double Round(double v) => v == 0 ? 0 : double.Parse(v.ToString("G4", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}

/// <summary>One button of a numbered pager: a page (1-based), or a gap ("...") where pages are skipped.</summary>
public readonly record struct PageSlot(int Page, bool Gap);

/// <summary>Which page numbers a pager with a fixed number of buttons shows (as All The Commands' PageStrip): the first,
/// the last, the current page and its neighbours, and a gap wherever pages are skipped. One page: no pager.</summary>
public static class DropPages
{
    public static IReadOnlyList<PageSlot> Slots(int page, int pages, int buttons)
    {
        if (pages <= 1) return [];
        page = Math.Clamp(page, 1, pages);
        if (pages <= buttons || buttons < 5) return [.. Enumerable.Range(1, Math.Min(pages, Math.Max(buttons, 1))).Select(Number)];
        var slots = new List<PageSlot>(buttons);
        if (page <= buttons - 3)
        {
            slots.AddRange(Enumerable.Range(1, buttons - 2).Select(Number));
            slots.Add(Gap);
            slots.Add(Number(pages));
        }
        else if (page >= pages - (buttons - 4))
        {
            slots.Add(Number(1));
            slots.Add(Gap);
            slots.AddRange(Enumerable.Range(pages - (buttons - 3), buttons - 2).Select(Number));
        }
        else
        {
            int around = (buttons - 5) / 2;
            slots.Add(Number(1));
            slots.Add(Gap);
            slots.AddRange(Enumerable.Range(page - around, 2 * around + 1).Select(Number));
            slots.Add(Gap);
            slots.Add(Number(pages));
        }
        return slots;
    }

    static PageSlot Number(int page) => new(page, false);
    static readonly PageSlot Gap = new(0, true);
}
