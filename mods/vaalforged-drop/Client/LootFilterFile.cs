using System.Text;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>A loot filter on disk. Its encoding and every byte outside the mod's block stay as they are.</summary>
internal sealed class LootFilterFile
{
    readonly byte[] _bytes;
    readonly Encoding _encoding;
    readonly int _mark;

    public string Path { get; }
    public LootFilter Filter { get; }
    string Text { get; }

    /// <summary>Only a filter of the player's own can be changed: one followed online is downloaded anew.</summary>
    public bool CanWrite => Path.EndsWith(".filter", StringComparison.OrdinalIgnoreCase);

    LootFilterFile(string path, byte[] bytes)
    {
        (Path, _bytes) = (path, bytes);
        (_encoding, _mark) = bytes is [0xEF, 0xBB, 0xBF, ..] ? (Strict, 3) : bytes is [0xFF, 0xFE, ..] ? (Encoding.Unicode, 2) : (Strict, 0);
        try { Text = _encoding.GetString(bytes, _mark, bytes.Length - _mark); }
        catch (DecoderFallbackException) { (_encoding, Text) = (Encoding.Latin1, Encoding.Latin1.GetString(bytes, _mark, bytes.Length - _mark)); }
        Filter = new(Text);
    }

    static readonly UTF8Encoding Strict = new(false, true);

    public static LootFilterFile Read(string path) => new(path, File.ReadAllBytes(path));

    /// <summary>The file of the filter the game uses, or null: the game gives a path, or a name in its folder.</summary>
    public static string? Locate(string path, string name, string folder)
    {
        if (folder.Length == 0) folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Path of Exile");
        foreach (string given in new[] { path, name })
            if (given.Trim() is { Length: > 0 } one)
                foreach (string file in new[] { one, one + ".filter" })
                    if (System.IO.Path.Combine(folder, file) is var full && File.Exists(full)) return System.IO.Path.GetFullPath(full);
        return null;
    }

    /// <summary>Writes the player's choice into the mod's block and gives the bytes written; null when nothing changes.
    /// Before the block is first added, a copy of the file is kept beside it.</summary>
    public byte[]? Write(IReadOnlyList<FilterItem> items, bool? show)
    {
        if (!CanWrite) throw new InvalidOperationException("Not a filter of the player's own.");
        string text = Filter.With(items, show);
        if (text == Text) return null;
        byte[] bytes = [.. _bytes[.._mark], .. _encoding.GetBytes(text)];
        if (!Filter.HasBlock) Backup();
        Replace(Path, _bytes, bytes);
        return bytes;
    }

    public byte[] Before => _bytes;

    /// <summary>Puts bytes in place of the file's, all or nothing, and only while it still holds what was read.</summary>
    public static void Replace(string path, byte[] expected, byte[] bytes)
    {
        if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(expected)) throw new IOException("The filter was changed meanwhile. Try again.");
        string part = path + ".vaalforged-new";
        try
        {
            File.WriteAllBytes(part, bytes);
            File.Move(part, path, overwrite: true);
        }
        finally { File.Delete(part); }
    }

    /// <summary>"My.filter.vaalforged-backup": not a .filter, so the game does not list it. An older copy is never replaced.</summary>
    void Backup()
    {
        string copy = Path + ".vaalforged-backup";
        if (File.Exists(copy) && File.ReadAllBytes(copy).AsSpan().SequenceEqual(_bytes)) return;
        if (File.Exists(copy)) copy = $"{Path}.{DateTime.Now:yyyyMMdd-HHmmss}.vaalforged-backup";
        File.Copy(Path, copy, overwrite: false);
    }
}
