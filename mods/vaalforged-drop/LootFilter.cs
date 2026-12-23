using System.Globalization;
using System.Text.RegularExpressions;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>An item as a loot filter sees it.</summary>
/// <param name="Class">The class as filters name it ("Stackable Currency"); see <see cref="LootFilter.ClassNames"/>.</param>
/// <param name="Stacks">It lies on the ground in stacks.</param>
public sealed record FilterItem(string Base, string Class, int DropLevel, int Width, int Height, bool Stacks, bool Unique);

/// <summary>What a filter does with an item.</summary>
/// <param name="Line">The line of the rule that decides, from 1; 0 when no rule is about the item, which is then shown.</param>
/// <param name="Own">It is a rule of this mod's block.</param>
/// <param name="Actions">The rule's look by keyword ("SetFontSize" -> "45"), with those of the rules that continued into it.</param>
/// <param name="Depends">What can make another drop of the item look different ("stack size").</param>
public sealed record FilterLook(bool Shown, int Line, bool Own, IReadOnlyDictionary<string, string> Actions, IReadOnlyList<string> Depends)
{
    /// <summary>A colour as red, green, blue, alpha; the fallback when the rule sets none.</summary>
    public (int R, int G, int B, int A) Colour(string action, (int, int, int, int) fallback)
    {
        if (!Actions.TryGetValue(action, out string? text)) return fallback;
        int[] n = [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => int.TryParse(p, out int v) ? Math.Clamp(v, 0, 255) : -1).TakeWhile(v => v >= 0)];
        return n.Length >= 3 ? (n[0], n[1], n[2], n.Length > 3 ? n[3] : 255) : fallback;
    }

    public int FontSize => Actions.TryGetValue("SetFontSize", out string? text) && int.TryParse(text.Split(' ')[0], out int size) ? size : 32;
}

/// <summary>A loot filter's text: what it does with an item, and this mod's own block of rules at its top. No game types.
/// Rules are read from the top; the first that fits decides, unless it says Continue.</summary>
public sealed partial class LootFilter
{
    public const string BlockStart = "# >>> vaalforged-drop (LocalExile mod): your Show / Hide choices >>>",
        BlockEnd = "# <<< vaalforged-drop <<<";

    sealed record Condition(string Key, string Op, int? Count, string[] Values);
    sealed record Rule(bool Show, int Line, bool Continue, List<Condition> Conditions, List<(string Key, string Text)> Actions);

    readonly string _text;
    readonly List<Rule> _rules = [];
    readonly int _blockFrom = -1, _blockTo = -1;

    /// <summary>The filter takes rules from another file, which is not read.</summary>
    public bool Imports { get; }
    /// <summary>The block's marker lines are damaged: it must not be written to.</summary>
    public bool Damaged { get; }
    public bool HasBlock => _blockFrom >= 0 && !Damaged;

    public LootFilter(string text)
    {
        _text = text;
        string[] lines = text.Split('\n');
        int starts = 0, ends = 0;
        Rule? rule = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string whole = lines[i].Trim();
            if (whole == BlockStart) { starts++; _blockFrom = i; }
            else if (whole == BlockEnd) { ends++; _blockTo = i; }
            string line = Uncommented(whole);
            if (line.Length == 0) continue;
            int space = line.IndexOfAny([' ', '\t']);
            string key = space < 0 ? line : line[..space], rest = space < 0 ? "" : line[space..].Trim();
            switch (key)
            {
                case "Show" or "Hide" or "Minimal":
                    _rules.Add(rule = new(key != "Hide", i, false, [], []));
                    break;
                case "Import": Imports = true; break;
                case "Continue" when rule is not null:
                    rule = _rules[^1] = rule with { Continue = true };
                    break;
                default:
                    if (rule is null) break;
                    if (IsAction(key)) rule.Actions.Add((key, rest));
                    else rule.Conditions.Add(ConditionOf(key, rest));
                    break;
            }
        }
        Damaged = starts > 1 || ends > 1 || starts != ends || _blockTo < _blockFrom;
    }

    static bool IsAction(string key) => key.StartsWith("Set", StringComparison.Ordinal) || key.StartsWith("Play", StringComparison.Ordinal)
        || key.StartsWith("CustomAlertSound", StringComparison.Ordinal) || key is "MinimapIcon" or "DisableDropSound" or "EnableDropSound"
            or "DisableDropSoundIfAlertSound" or "EnableDropSoundIfAlertSound";

    /// <summary>The line without its comment; a # inside quotes is no comment.</summary>
    static string Uncommented(string line)
    {
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
            if (line[i] == '"') quoted = !quoted;
            else if (line[i] == '#' && !quoted) return line[..i].TrimEnd();
        return line;
    }

    [GeneratedRegex("^(!==|!=|!|==|<=|>=|=|<|>)\\s*(\\d+(?=\\s+\"))?")]
    private static partial Regex Operator();
    [GeneratedRegex("\"([^\"]*)\"|(\\S+)")]
    private static partial Regex Word();

    static Condition ConditionOf(string key, string rest)
    {
        string op = "";
        int? count = null;
        if (Operator().Match(rest) is { Success: true } found)
        {
            op = found.Groups[1].Value;
            if (found.Groups[2].Success) count = int.Parse(found.Groups[2].Value, CultureInfo.InvariantCulture);
            rest = rest[found.Length..];
        }
        return new(key, op, count, [.. Word().Matches(rest).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)]);
    }

    /// <summary>What differs from one drop of an item to the next, as a person says it.</summary>
    static readonly Dictionary<string, string> Varies = new(StringComparer.Ordinal)
    {
        ["AreaLevel"] = "area level", ["ItemLevel"] = "item level", ["StackSize"] = "stack size", ["Quality"] = "quality",
        ["Sockets"] = "sockets", ["LinkedSockets"] = "sockets", ["SocketGroup"] = "sockets", ["Corrupted"] = "corrupted",
        ["Identified"] = "identified", ["Foulborn"] = "foulborn",
    };

    static bool VariesFor(FilterItem item, string key) => key is "AreaLevel" or "ItemLevel" || Varies.ContainsKey(key) && (key == "StackSize" ? item.Stacks : item.Unique);

    /// <summary>The usual drop: one of it, in a high map, with nothing special about it; a unique is not identified.</summary>
    const int Level = 83;

    static bool Fits(FilterItem item, Condition c)
    {
        switch (c.Key)
        {
            case "Class": return Names(item.Class, c);
            case "BaseType": return Names(item.Base, c);
            case "Rarity":
                int rarity = item.Unique ? 3 : 0;
                int[] wanted = [.. c.Values.Select(v => Array.FindIndex(Rarities, r => r.Equals(v, StringComparison.OrdinalIgnoreCase)))];
                return c.Op is "" or "=" or "==" ? wanted.Contains(rarity) : c.Op.StartsWith('!') ? !wanted.Contains(rarity)
                    : wanted.Length > 0 && Compare(rarity, c.Op, wanted[0]);
        }
        // A list of names the item could have (mods, influences, passives): it has none of them.
        if (c.Count is { } count) return Compare(0, c.Op, count);
        if (c.Values.Length == 0) return false;
        if (bool.TryParse(c.Values[0], out bool yes)) return (c.Key == "Identified" && !item.Unique) == yes != c.Op.StartsWith('!');
        if (!c.Values.All(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
            return c.Op.StartsWith('!') || c.Values.Contains("None", StringComparer.OrdinalIgnoreCase);
        double value = c.Key switch
        {
            "ItemLevel" or "AreaLevel" => Level,
            "DropLevel" => item.DropLevel,
            "Width" => item.Width,
            "Height" => item.Height,
            "StackSize" => 1,
            _ => 0,
        };
        var numbers = c.Values.Select(v => double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture));
        return c.Op.StartsWith('!') ? numbers.All(n => n != value) : numbers.Any(n => Compare(value, c.Op, n));
    }

    static readonly string[] Rarities = ["Normal", "Magic", "Rare", "Unique"];

    /// <summary>== is the whole name; without it a part is enough.</summary>
    static bool Names(string name, Condition c)
    {
        bool found = c.Values.Any(v => c.Op is "==" or "!==" ? name.Equals(v, StringComparison.OrdinalIgnoreCase)
            : v.Length > 0 && name.Contains(v, StringComparison.OrdinalIgnoreCase));
        return found != c.Op.StartsWith('!');
    }

    static bool Compare(double a, string op, double b) => op switch { "<" => a < b, "<=" => a <= b, ">" => a > b, ">=" => a >= b, "!" or "!=" or "!==" => a != b, _ => a == b };

    /// <summary>What the filter does with the usual drop of an item.</summary>
    /// <param name="own">Count this mod's own rules; without them it is what the player's filter says.</param>
    public FilterLook Look(FilterItem item, bool own = true)
    {
        var actions = new Dictionary<string, string>(StringComparer.Ordinal);
        var depends = new List<string>();
        Rule? last = null;
        foreach (var rule in _rules)
        {
            if (!own && IsOwn(rule)) continue;
            // A rule that only what varies can keep from fitting: another drop of the item may fit it, or not.
            var varying = rule.Conditions.Where(c => VariesFor(item, c.Key)).ToList();
            if (varying.Count > 0 && rule.Conditions.Except(varying).All(c => Fits(item, c)))
                foreach (string what in varying.Select(c => Varies[c.Key]))
                    if (!depends.Contains(what)) depends.Add(what);
            if (!rule.Conditions.All(c => Fits(item, c))) continue;
            foreach (var (key, text) in rule.Actions) actions[key] = text;
            last = rule;
            if (!rule.Continue) break;
        }
        return new(last?.Show ?? true, last is null ? 0 : last.Line + 1, last is not null && IsOwn(last), actions, depends);
    }

    bool IsOwn(Rule rule) => HasBlock && rule.Line > _blockFrom && rule.Line < _blockTo;

    /// <summary>The player's own choice for the item: show, hide, or null for none.</summary>
    public bool? Choice(FilterItem item) => _rules.FirstOrDefault(r => IsOwn(r) && IsFor(r, item))?.Show;

    static bool IsFor(Rule rule, FilterItem item) =>
        rule.Conditions.Any(c => c.Key == "BaseType" && c.Values.Contains(item.Base, StringComparer.OrdinalIgnoreCase))
        && rule.Conditions.Any(c => c.Key == "Rarity") == item.Unique;

    /// <summary>The filter's text with the player's choice for the items in this mod's block: true shows them, false hides them,
    /// null takes the choice back. Everything outside the block stays as it is; a block with no rules left goes.</summary>
    public string With(IReadOnlyList<FilterItem> items, bool? show)
    {
        if (Damaged) throw new InvalidOperationException("The filter's vaalforged-drop block is damaged.");
        string end = _text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        List<string> lines = [.. _text.Split('\n')], block = [];
        if (HasBlock)
        {
            var own = _rules.Where(IsOwn).ToList();
            for (int i = _blockFrom + 1; i < _blockTo; i++)
                if (own.LastOrDefault(r => r.Line <= i) is not { } rule || !items.Any(item => IsFor(rule, item))) block.Add(lines[i].TrimEnd('\r'));
        }
        if (show is { } shown) block.InsertRange(0, items.DistinctBy(i => i.Base).SelectMany(i => RuleFor(i, shown)));
        int from = HasBlock ? _blockFrom : 0, to = HasBlock ? _blockTo + 1 : 0;
        // The blank line that parts the block from the rest comes and goes with it.
        if (HasBlock && to < lines.Count - 1 && lines[to].Trim().Length == 0) to++;
        string before = string.Concat(lines.Take(from).Select(l => l + "\n")), after = string.Join('\n', lines.Skip(to));
        return block.All(l => l.Trim().Length == 0) ? before + after
            : before + string.Concat(new[] { BlockStart }.Concat(block).Append(BlockEnd).Append("").Select(l => l + end)) + after;
    }

    IEnumerable<string> RuleFor(FilterItem item, bool show)
    {
        yield return $"{(show ? "Show" : "Hide")} # {item.Base}{(item.Unique ? ", unique" : "")}";
        yield return $"\tBaseType == \"{item.Base}\"";
        if (item.Unique) yield return "\tRarity Unique";
        if (!show) yield break;
        // The first rule that fits decides alone, so the look the filter has for the item comes along.
        var look = Look(item, own: false);
        yield return $"\tSetFontSize {Math.Max(look.FontSize, 38)}";
        foreach (var (key, text) in look.Actions)
            if (key is not ("SetFontSize" or "DisableDropSound")) yield return $"\t{key} {text}".TrimEnd();
    }

    /// <summary>The names filters have for item classes, by the class's id, for what can be in the tab.</summary>
    public static readonly IReadOnlyDictionary<string, string> ClassNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["StackableCurrency"] = "Stackable Currency", ["MapFragment"] = "Map Fragments", ["DivinationCard"] = "Divination Cards",
        ["Currency"] = "Currency", ["MiscMapItem"] = "Misc Map Items", ["Map"] = "Maps", ["MapKey"] = "Maps", ["Jewel"] = "Jewels", ["AbyssJewel"] = "Abyss Jewels",
        ["LifeFlask"] = "Life Flasks", ["ManaFlask"] = "Mana Flasks", ["HybridFlask"] = "Hybrid Flasks", ["UtilityFlask"] = "Utility Flasks",
        ["UtilityFlaskCritical"] = "Critical Utility Flasks", ["Tincture"] = "Tinctures", ["AnimalCharm"] = "Charms",
        ["Amulet"] = "Amulets", ["Ring"] = "Rings", ["Belt"] = "Belts", ["Quiver"] = "Quivers", ["Shield"] = "Shields", ["Trinket"] = "Trinkets",
        ["Helmet"] = "Helmets", ["Gloves"] = "Gloves", ["Boots"] = "Boots", ["Body Armour"] = "Body Armours",
        ["Claw"] = "Claws", ["Dagger"] = "Daggers", ["Rune Dagger"] = "Rune Daggers", ["Wand"] = "Wands", ["Sceptre"] = "Sceptres", ["Bow"] = "Bows",
        ["Staff"] = "Staves", ["Warstaff"] = "Warstaves", ["FishingRod"] = "Fishing Rods",
        ["One Hand Sword"] = "One Hand Swords", ["Thrusting One Hand Sword"] = "Thrusting One Hand Swords", ["One Hand Axe"] = "One Hand Axes",
        ["One Hand Mace"] = "One Hand Maces", ["Two Hand Sword"] = "Two Hand Swords", ["Two Hand Axe"] = "Two Hand Axes", ["Two Hand Mace"] = "Two Hand Maces",
    };
}
