using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>A preset as the list shows it. <paramref name="Error"/>: why its file cannot be used.</summary>
/// <param name="Name">Its file's name without ".txt".</param>
/// <param name="Changes">How many chances differ from the mod's own loot.</param>
public sealed record PresetInfo(string Name, string Author, int Changes, string? Error = null);

/// <summary>
/// The players' loot presets: one text file each, so they can be read, edited and sent to others. A file put in the
/// folder is in the list. It names only what differs from the mod's own loot. Free of game types.
/// </summary>
public sealed class DropPresets(string folder)
{
    public const int MaxName = 32, MaxListed = 200;
    const int MaxBytes = 256 * 1024, MaxListBytes = 56 * 1024;
    readonly Lock _files = new();

    /// <summary>What a name may have besides letters and digits; none of it means anything in a path.</summary>
    const string NameMarks = " -_'+&!,()%";
    static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>The name as it can be a file's; empty when nothing of it can.</summary>
    public static string CleanName(string? typed)
    {
        string kept = string.Concat((typed ?? "").Where(c => char.IsLetterOrDigit(c) || NameMarks.Contains(c)));
        string name = string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name.Length > MaxName) name = name[..MaxName].TrimEnd();
        return Reserved.Contains(name) ? "" : name;
    }

    /// <summary>The presets by name, as many as one 64 KB message to the tab can carry.</summary>
    public PresetInfo[] List()
    {
        int bytes = 0;
        lock (_files)
            return [.. Files().OrderBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase).Take(MaxListed).Select(file =>
            {
                var read = Read(file);
                return new PresetInfo(Path.GetFileNameWithoutExtension(file), read.Author, read.Values.Length, read.Error);
            }).TakeWhile(p => (bytes += JsonSerializer.SerializeToUtf8Bytes(p).Length + 1) <= MaxListBytes)];
    }

    /// <summary>Writes a preset; gives why not when it did not.</summary>
    public string? Save(string? typed, string author, IReadOnlyList<DropChange> values, bool replace)
    {
        string name = CleanName(typed);
        if (name.Length == 0) return "Type a name for the preset first.";
        if (values.Count == 0) return "Nothing differs from the Vaalforged loot yet: change a chance first.";
        lock (_files)
        {
            string? old = Find(name);
            if (old is not null && !replace) return $"There is already a preset called {name}.";
            if (old is null && Files().Count() >= MaxListed) return $"There are {MaxListed} presets already: delete one first.";
            Directory.CreateDirectory(folder);
            string file = old ?? Path.Combine(folder, name + ".txt"), half = file + ".tmp";
            File.WriteAllText(half, Write(author, values), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            File.Move(half, file, overwrite: true);
        }
        return null;
    }

    public (DropChange[] Values, string? Error) Load(string? name)
    {
        lock (_files)
        {
            if (Find(name) is not { } file) return ([], "That preset is not there any more.");
            var read = Read(file);
            return (read.Values, read.Error);
        }
    }

    public string? Delete(string? name)
    {
        lock (_files)
        {
            if (Find(name) is not { } file) return "That preset is not there any more.";
            File.Delete(file);
            return null;
        }
    }

    IEnumerable<string> Files() => Directory.Exists(folder)
        ? Directory.EnumerateFiles(folder).Where(f => Path.GetExtension(f).Equals(".txt", StringComparison.OrdinalIgnoreCase)) : [];

    // Only a file that is in the folder: a name is never made into a path.
    string? Find(string? name) => Files().FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Equals(name, StringComparison.OrdinalIgnoreCase));

    static (string Author, DropChange[] Values, string? Error) Read(string file)
    {
        try
        {
            return new FileInfo(file).Length > MaxBytes ? ("", [], "The file is too big for a preset.") : Parse(File.ReadAllText(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ("", [], "The file cannot be read."); }
    }

    static string Write(string author, IReadOnlyList<DropChange> values)
    {
        var text = new StringBuilder();
        void Line(string line = "") => text.Append(line).Append("\r\n");
        Line("# A Vaalforged Drop preset. To use it, put this file in data\\mods\\vaalforged-drop\\presets of your LocalExile.");
        Line("# Chances are in percent; scarabWeights and cardWeights are weights, uniqueTypes and uniqueItems percent of the usual. What is not here is as in the Vaalforged loot.");
        Line($"author = {CleanAuthor(author)}");
        foreach (var group in values.GroupBy(v => v.Group))
        {
            Line();
            Line($"[{group.Key}]");
            foreach (var v in group) Line($"{v.Key} = {v.Value.ToString("0.####################", CultureInfo.InvariantCulture)}");
        }
        return text.ToString();
    }

    /// <summary>Reads a preset's text. A line that says nothing known stops it, by its number: half a preset is not loaded.</summary>
    public static (string Author, DropChange[] Values, string? Error) Parse(string text)
    {
        string author = "", group = "";
        var values = new Dictionary<(string, string), double>();
        int number = 0;
        foreach (string raw in text.Split('\n'))
        {
            number++;
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';') continue;
            if (line[0] == '[' && line[^1] == ']') { group = line[1..^1].Trim(); continue; }
            int at = line.LastIndexOf('=');
            if (at <= 0) return (author, [], $"Line {number} is not \"name = number\".");
            string key = line[..at].Trim(), value = line[(at + 1)..].Trim();
            if (group.Length == 0)
            {
                if (key.Equals("author", StringComparison.OrdinalIgnoreCase)) { author = CleanAuthor(value); continue; }
                return (author, [], $"Line {number} is under no [group].");
            }
            if (DropEditor.Parse(value) is not { } v || !double.IsFinite(v)) return (author, [], $"Line {number}: \"{Short(value)}\" is not a number.");
            values[(group, key)] = v;
        }
        // A rate said outright counts over one an old chance stands for.
        return (author, [.. values.Select(v => UniqueSorts.FromOld(v.Key.Item1, v.Key.Item2, v.Value) ?? new DropChange(v.Key.Item1, v.Key.Item2, v.Value))
            .GroupBy(c => (c.Group, c.Key)).Select(g => g.Count() == 1 ? g.First() : new(g.Key.Group, g.Key.Key, values[g.Key]))], null);
    }

    static string CleanAuthor(string author)
    {
        string kept = string.Concat(author.Where(c => char.IsLetterOrDigit(c) || NameMarks.Contains(c))).Trim();
        return kept.Length > MaxName ? kept[..MaxName] : kept;
    }

    static string Short(string text) => text.Length > 20 ? text[..20] + "..." : text;
}
