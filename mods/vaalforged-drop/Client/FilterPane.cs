using System.Globalization;
using System.Text;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>"Loot filter": how the filter the game uses shows the selected item, and buttons that put a rule of the
/// player's own for it into that filter. The filter is the player's: only this mod's block in it is ever written.</summary>
internal sealed partial class DropTab
{
    readonly Dictionary<(string Group, string Key), DropFilterAnswer> _kinds = [];
    (string Group, string Key) _kindAsked;
    int _kindId;

    LootFilterFile? _filter;
    (string Path, DateTime Written, long Length) _filterSeen;
    string _filterArmed = "";
    /// <summary>The last change, until the game says whether it could load it.</summary>
    (string Path, byte[] Before, byte[] After)? _written;

    IUiControl? _sampleHost, _sample, _filterLine;
    IDisposable? _sampleFile;
    string _sampleShown = "";

    static readonly string[] FilterLabels = ["filter_caption", "filter_name", "filter_plain", "filter_state", "filter_look", "filter_note"];

    void BuildFilter(IUiWindow layout)
    {
        foreach (string id in FilterLabels) _labels[id] = layout.Find<ILabel>(id);
        _sampleHost = layout.Find<IUiControl>("filter_sample");
        _filterLine = layout.Find<IUiControl>("filter_line");
        _buttons["filter_show"] = Wire("filter_show", () => Choose("filter_show", true));
        _buttons["filter_hide"] = Wire("filter_hide", () => Choose("filter_hide", false));
        _buttons["filter_reset"] = Wire("filter_reset", () => Choose("filter_reset", null));
    }

    void ClosedFilter()
    {
        // The window goes with the layout; only its file is ours to take back.
        _sampleFile?.Dispose();
        (_sampleFile, _sampleHost, _sample, _filterLine, _sampleShown, _filterArmed) = (null, null, null, null, "", "");
    }

    /// <summary>The server said what an item is to a filter.</summary>
    public void OnKind(DropFilterAnswer answer)
    {
        _kinds[(answer.Group, answer.Key)] = answer;
        if (answer.Id == _kindId) Refresh();
    }

    /// <summary>The selected item as a filter sees it; asks the server the first time, and is null until it answers.</summary>
    DropFilterAnswer? Kind()
    {
        if (_editor.Selected is not { } e || !DropEditor.IsItem(e)) return null;
        if (_kinds.TryGetValue((e.Group, e.Key), out var known)) return known;
        if (_kindAsked != (e.Group, e.Key))
        {
            _kindAsked = (e.Group, e.Key);
            context.Net.Send(new DropFilterRequest(++_kindId, e.Group, e.Key), nameof(DropFilterRequest));
        }
        return null;
    }

    /// <summary>The filter the game uses, read again only when its file changed.</summary>
    LootFilterFile? CurrentFilter()
    {
        try
        {
            var state = context.Game.ItemFilter.GetState();
            if (LootFilterFile.Locate(state.FilterPath, state.FilterName, state.FilterFolder) is not { } path) return _filter = null;
            var info = new FileInfo(path);
            var seen = (path, info.LastWriteTimeUtc, info.Length);
            if (_filter is null || seen != _filterSeen) (_filter, _filterSeen) = (LootFilterFile.Read(path), seen);
            return _filter;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            context.Logger.Warn($"Vaalforged Drop: the loot filter could not be read: {ex.Message}");
            return _filter = null;
        }
    }

    void ShowFilter()
    {
        bool item = _editor.Selected is { } selected && DropEditor.IsItem(selected);
        foreach (string id in FilterLabels) Show(_labels.GetValueOrDefault(id), item);
        Show(_filterLine, item);
        foreach (string name in new[] { "filter_show", "filter_hide", "filter_reset" }) Show(_buttons.GetValueOrDefault(name)?.Button, item);
        if (!item) { Sample(null, ""); return; }

        var kind = Kind();
        var file = CurrentFilter();
        float room = _sizes.DetailWidth - 2 * DropLayout.Inset;
        Put("filter_name", file is null ? "" : DropText.Fit(Path.GetFileNameWithoutExtension(file.Path), room - _sizes.FilterCaptionWidth, "SmallNormal"));
        string wrong = file is null ? "The game uses no loot filter now." : kind is null ? "Waiting for the server (it needs this version too)."
            : kind.Items.Length == 0 ? "The server does not know this item." : "";
        if (wrong.Length > 0)
        {
            Sample(null, "");
            foreach (string id in new[] { "filter_plain", "filter_look", "filter_note" }) Put(id, "");
            Put("filter_state", wrong, TextMuted);
            foreach (string name in new[] { "filter_show", "filter_hide", "filter_reset" }) Enable(name, false);
            return;
        }

        var filter = file!.Filter;
        var first = kind!.Items[0];
        var look = filter.Look(first);
        bool? choice = kind.Items.Select(filter.Choice).FirstOrDefault(c => c is not null);
        Put("filter_state", (look.Shown ? "Shown" : "Hidden") + (look.Own ? " by your choice here" : look.Line > 0 ? $" by line {look.Line} of the filter" : ": no rule is about it"),
            look.Shown ? Success : Error);
        Put("filter_look", look.Shown ? DropText.Fit(LookText(look), room, "SmallNormal") : "");
        Sample(look.Shown ? look : null, first.Base);
        Put("filter_plain", look.Shown ? _sample is null ? first.Base : "" : "Not on the ground");
        Put("filter_note", DropText.Fit(NoteText(file, kind, look), room, "SmallNormal"), TextMuted);
        bool can = file.CanWrite && !filter.Damaged;
        Enable("filter_show", can && choice != true);
        Enable("filter_hide", can && choice != false);
        Enable("filter_reset", can && choice is not null);
    }

    static string LookText(FilterLook look)
    {
        string Of(string key) => look.Actions.GetValueOrDefault(key, "").Trim('"');
        List<string> parts = [$"size {look.FontSize}"];
        if ((Of("PlayAlertSound") + Of("PlayAlertSoundPositional")).Split(' ')[0] is { Length: > 0 } and not "None" and var sound) parts.Add("sound " + sound);
        if ((Of("CustomAlertSound") + Of("CustomAlertSoundOptional")).Length > 0) parts.Add("own sound");
        if (Of("PlayEffect").Split(' ')[0] is { Length: > 0 } and not "None" and var beam) parts.Add(beam.ToLowerInvariant() + " beam");
        if (Of("MinimapIcon").Split(' ') is [_, var colour, var shape, ..]) parts.Add($"{colour.ToLowerInvariant()} {shape.ToLowerInvariant()} icon");
        return string.Join(", ", parts);
    }

    /// <summary>The one thing most worth knowing before a click.</summary>
    static string NoteText(LootFilterFile file, DropFilterAnswer kind, FilterLook look) =>
        !file.CanWrite ? "An online filter: save a copy of it to change it."
        : file.Filter.Damaged ? "This mod's marker lines in the filter are damaged."
        : kind.Others.Length > 0 ? $"Same base, so the same rule: {string.Join(", ", kind.Others)}"
        : look.Depends.Count > 0 ? "Can differ by " + string.Join(", ", look.Depends)
        : file.Filter.Imports ? "The filter imports another, which is not read." : "";

    /// <summary>Show, Hide or Reset. The first rule in a filter takes a second click, as it changes the player's file.</summary>
    void Choose(string button, bool? show)
    {
        string armed = _filterArmed;
        _filterArmed = "";
        if (Kind() is not { Items.Length: > 0 } kind || CurrentFilter() is not { CanWrite: true } file || file.Filter.Damaged) return;
        string name = Path.GetFileName(file.Path), asked = $"{button} {file.Path}";
        if (!file.Filter.HasBlock && armed != asked)
        {
            _filterArmed = asked;
            Say("Click again: this adds a rule to your filter file, after making a copy.", Changed);
            return;
        }
        if (show is true && file.Filter.Choice(kind.Items[0]) is null && file.Filter.Look(kind.Items[0], own: false) is { Shown: true, Depends.Count: 0 })
        {
            Say("The filter shows it already.", TextMuted);
            return;
        }
        try
        {
            if (file.Write(kind.Items, show) is not { } bytes) return;
            _written = (file.Path, file.Before, bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The filter could not be written: {ex.Message}", Error);
            return;
        }
        string what = _editor.Selected!.Label;
        Say(show switch { true => $"{what} is shown now.", false => $"{what} is hidden now.", null => $"{what} is up to the filter again." }, Success);
        if (context.Game.ItemFilter.Reload()) return;
        _written = null;
        Say($"Saved in {name}. Reload the filter in the game's options.", Changed);
    }

    /// <summary>The game loaded a filter. When it could not load what was just written, the file goes back to what it was.</summary>
    public void OnFilterLoaded(ItemFilterReloadedEventArgs loaded)
    {
        if (_written is { } change)
        {
            _written = null;
            if (!loaded.Succeeded)
            {
                context.Logger.Warn($"Vaalforged Drop: the game refused the changed filter: {loaded.StatusMessage}");
                try
                {
                    LootFilterFile.Replace(change.Path, change.After, change.Before);
                    Say("The game refused the rule, so the filter is back as it was.", Error);
                    context.Game.ItemFilter.Reload();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Say($"The game refused the rule, and the filter could not be put back: {ex.Message}", Error);
                }
            }
        }
        Refresh();
    }

    /// <summary>The item's label in the filter's own colours. No control changes its background while it is shown, so a
    /// small layout is made for each look, in memory.</summary>
    void Sample(FilterLook? look, string name)
    {
        string text = look is null || _sampleHost is null ? "" : SampleLayout(look, name);
        if (text == _sampleShown) return;
        _sampleShown = text;
        try { _sample?.Destroy(); } catch (Exception ex) { context.Logger.Warn($"Vaalforged Drop: the filter sample stayed: {ex.Message}"); }
        _sampleFile?.Dispose();
        (_sample, _sampleFile) = (null, null);
        if (text.Length == 0) return;
        try
        {
            string path = $"Metadata/UI/Mods/vaalforged-drop/Sample{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16]}.ui";
            _sampleFile = context.Game.Files.RegisterVirtualTextFile(path, text);
            var window = context.Game.Ui.CreateWindowInto(_sampleHost!, path, "vd_sample");
            if (window.NativeHandle != nint.Zero) _sample = window;
        }
        catch (Exception ex) { context.Logger.Warn($"Vaalforged Drop: no filter sample: {ex.Message}"); } // the plain name stands there instead
    }

    string SampleLayout(FilterLook look, string name)
    {
        const int high = DropLayout.SampleHeight, edge = 2;
        string font = look.FontSize >= 40 ? "LargeSC" : look.FontSize >= 32 ? "NormalSC" : "SmallNormalSC";
        int room = (int)(_sizes.DetailWidth - 2 * DropLayout.Inset);
        if (DropText.Line(name, font) > room - 32) font = "SmallNormalSC";
        name = DropText.Fit(name.Replace("\"", ""), room - 32, font);
        int wide = Math.Min(room, (int)DropText.Line(name, font) + 32), left = (room - wide) / 2;
        var (text, border, back) = (look.Colour("SetTextColor", (200, 200, 200, 255)), look.Colour("SetBorderColor", (0, 0, 0, 0)), look.Colour("SetBackgroundColor", (0, 0, 0, 240)));
        var ui = new StringBuilder("<DEFINITIONS>\n");
        Begin("Frame", "vd_sample_root", left, 0, wide, high, back);
        foreach (var (id, x, y, w, h) in new[] { ("top", 0, 0, wide, edge), ("bottom", 0, high - edge, wide, edge), ("left", 0, edge, edge, high - 2 * edge), ("right", wide - edge, edge, edge, high - 2 * edge) })
        {
            Begin("Frame", "vd_sample_" + id, x, y, w, h, border);
            ui.Append("end\n");
        }
        Begin("Label", "vd_sample_name", 0, 0, wide, high, null);
        ui.Append(CultureInfo.InvariantCulture, $"auto_size = false;\ntext_align = MiddleCentre;\nfont = Fonts.{font};\nforeground_colour = rgb( {text.R}, {text.G}, {text.B} );\ntext = \"{name}\";\nend\nend\n");
        return ui.ToString();

        void Begin(string kind, string id, int x, int y, int w, int h, (int R, int G, int B, int A)? fill)
        {
            ui.Append(CultureInfo.InvariantCulture, $"begin {kind}\nid = {id};\nlocation = {x}, {y};\nsize = {w}, {h};\nmouse_enabled = false;\n");
            if (fill is { } c) ui.Append(CultureInfo.InvariantCulture, $"background_colour = argb( {c.A}, {c.R}, {c.G}, {c.B} );\n");
        }
    }
}
