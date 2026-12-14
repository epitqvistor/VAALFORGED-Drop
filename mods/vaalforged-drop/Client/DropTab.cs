using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>The "Vaalforged Drop" tab inside All The Commands: finds the layout's controls, shows
/// <see cref="DropEditor"/> in them and forwards clicks.</summary>
internal sealed class DropTab(IClientContext context)
{
    // All The Commands' palette (its src/Client/Ui/Theme.cs).
    const string Gold = "rgb(226, 190, 126)", Text = "rgb(232, 225, 210)", TextMuted = "rgb(182, 171, 150)",
        TextFaint = "rgb(152, 143, 126)", Success = "rgb(164, 212, 130)", Warning = "rgb(236, 188, 104)",
        Error = "rgb(236, 112, 92)", ButtonText = "rgb(230, 216, 186)", PrimaryText = "rgb(255, 236, 200)";
    const float AnswerSeconds = 6f;

    sealed record Btn(IButton? Button, ILabel? Caption, IUiControl? Highlight, string Colour);
    sealed record Row(Btn Button, ILabel? Name, ILabel? Chance, ILabel? Odds, ILabel? Default);

    readonly DropEditor _editor = new();
    readonly Dictionary<string, ILabel?> _labels = [];
    readonly Dictionary<string, Btn> _buttons = [];
    readonly List<Btn> _groups = [];
    readonly List<Row> _rows = [];
    IUiWindow? _layout;
    DropChange[]? _saving;
    int _id, _stateId, _saveId;
    float _wait;
    bool _loading, _canEdit, _free, _resetArmed;
    string _status = "", _statusColour = TextMuted;

    public void Build(IUiControl page)
    {
        Closed();
        if (Load(page) is not { } l) return;
        _layout = l;
        foreach (string id in new[] { "list_title", "page_value", "item_title", "help_1", "help_2", "item_value", "item_odds", "item_default", "status_value" })
            _labels[id] = l.Find<ILabel>(id);
        for (int i = 0; i < DropEditor.Groups.Length; i++)
        {
            int group = i;
            _groups.Add(Wire($"group_{i}", () => _editor.SelectGroup(group)));
            SetText(_groups[i].Caption, DropEditor.Groups[i].Title);
        }
        for (int i = 0; l.Find<IButton>($"row_{i}_button") is not null; i++)
        {
            int row = i;
            _rows.Add(new(Wire($"row_{i}", () => { if (_editor.Row(row, _rows.Count) is { } e) _editor.Select(e); }),
                l.Find<ILabel>($"row_{i}_name"), l.Find<ILabel>($"row_{i}_chance"), l.Find<ILabel>($"row_{i}_odds"), l.Find<ILabel>($"row_{i}_default")));
        }
        void Add(string name, Action click) => _buttons[name] = Wire(name, click, name == "save" ? PrimaryText : ButtonText);
        Add("sort_chance", () => _editor.Sort(DropEditor.SortColumn.Chance));
        Add("sort_odds", () => _editor.Sort(DropEditor.SortColumn.Odds));
        Add("sort_default", () => _editor.Sort(DropEditor.SortColumn.Default));
        Add("prev", () => _editor.Turn(-1, _rows.Count));
        Add("next", () => _editor.Turn(1, _rows.Count));
        Add("div10", () => _editor.Multiply(0.1));
        Add("div2", () => _editor.Multiply(0.5));
        Add("minus", () => _editor.Multiply(0.9));
        Add("plus", () => _editor.Multiply(1.1));
        Add("mul2", () => _editor.Multiply(2));
        Add("mul10", () => _editor.Multiply(10));
        Add("zero", () => { if (_editor.Selected is { } e) _editor.Set(e, 0); });
        Add("default", () => { if (_editor.Selected is { } e) _editor.Reset(e); });
        Add("paste", Paste);
        Add("undo", _editor.Undo);
        Add("reset_all", ResetAll);
        Add("save", Save);
        Add("mode_default", () => SetMode(false));
        Add("mode_free", () => SetMode(true));
        Refresh();
    }

    public void Shown()
    {
        _resetArmed = false;
        if (_saving is null)
        {
            _loading = true;
            _wait = AnswerSeconds;
            if (!_editor.Loaded) Say("Asking the server for the drop chances...", TextMuted);
            context.Net.Send(new DropStateRequest(_stateId = ++_id), nameof(DropStateRequest));
        }
        Refresh();
    }

    public void Frame(float deltaSeconds)
    {
        if (!_loading && _saving is null || (_wait -= deltaSeconds) > 0) return;
        Say(_saving is not null ? "The server did not confirm the save; open the tab again to see what it has."
            : "The server did not answer. Is Vaalforged Drop enabled on it?", Error);
        _loading = false;
        _saving = null;
        Refresh();
    }

    public void Closed()
    {
        _layout = null;
        _labels.Clear();
        _buttons.Clear();
        _groups.Clear();
        _rows.Clear();
    }

    readonly DropParts.Joiner _parts = new();

    public void OnState(DropState part)
    {
        if (part.Id != _stateId || _parts.Add(part) is not { } state) return;
        _loading = false;
        if (state.Success)
        {
            _canEdit = state.CanEdit;
            _free = state.FreeMode;
            if (!_free) _editor.Undo(); // Vaalforged loot cannot be edited
            _editor.Load(state.Entries);
            Say(state.Message, Warning);
        }
        else Say(state.Message, Error);
        Refresh();
    }

    public void OnSaved(DropSaveResult result)
    {
        if (result.Id != _saveId) return;
        if (result.Success && _saving is { } saved) _editor.Saved(saved);
        _saving = null;
        Say(result.Message, result.Success ? Success : Error);
        AtcTabs.Status($"Vaalforged Drop: {result.Message}");
        Refresh();
    }

    void Save()
    {
        if (_saving is not null || _editor.PendingCount == 0) return;
        _saving = _editor.Changes();
        _wait = AnswerSeconds;
        Say("Saving...", TextMuted);
        context.Net.Send(new DropSaveRequest(_saveId = ++_id, _saving), nameof(DropSaveRequest));
    }

    /// <summary>Two clicks: the second puts every chance and amount back to the mod's own and saves at once.</summary>
    void ResetAll()
    {
        _resetArmed = !_resetArmed;
        if (_resetArmed)
        {
            Say("This replaces all your changes with the default loot.", Warning);
            return;
        }
        _editor.ResetAll();
        if (_editor.PendingCount == 0) Say("Everything is at its default already.", TextMuted);
        else Save();
    }

    void SetMode(bool free)
    {
        if (_loading || _saving is not null || free == _free) return;
        if (!free && _editor.PendingCount > 0)
        {
            Say("Save or Undo your changes first.", Warning);
            return;
        }
        _loading = true;
        _wait = AnswerSeconds;
        Say("Switching...", TextMuted);
        context.Net.Send(new DropModeRequest(_stateId = ++_id, free), nameof(DropModeRequest));
    }

    void Paste()
    {
        if (_editor.Selected is not { } e) return;
        if (DropEditor.Parse(context.Game.Clipboard.GetText()) is { } value) _editor.Set(e, value);
        else Say("The clipboard does not hold a number.", Warning);
    }

    void Say(string text, string colour) => (_status, _statusColour) = (text, colour);

    void Refresh()
    {
        if (_layout is null) return;
        var group = _editor.Current;
        for (int i = 0; i < _groups.Count; i++)
        {
            bool on = i == _editor.GroupIndex;
            if (_groups[i].Highlight is { } h) h.Visible = on;
            if (_groups[i].Caption is { } c) c.ForegroundColor = on ? Gold : ButtonText;
        }
        Put("list_title", group.Title);
        PickSort("sort_chance", DropEditor.SortColumn.Chance);
        PickSort("sort_odds", DropEditor.SortColumn.Odds);
        PickSort("sort_default", DropEditor.SortColumn.Default);
        int pages = _rows.Count == 0 ? 1 : _editor.Pages(_rows.Count);
        Put("page_value", pages > 1 ? $"Page {_editor.Page + 1} of {pages}" : "");
        for (int i = 0; i < _rows.Count; i++)
        {
            Row r = _rows[i];
            var e = _editor.Row(i, _rows.Count);
            if (r.Button.Button is { } button) button.Visible = e is not null;
            if (e is null) continue;
            bool changed = _editor.Changed(e), header = DropEditor.IsHeader(e);
            if (r.Button.Highlight is { } h) h.Visible = e == _editor.Selected;
            if (header)
            {
                SetText(r.Name, e.Label);
                SetText(r.Chance, "");
                SetText(r.Odds, _editor.Odds(e));
                SetText(r.Default, "");
                if (r.Name is not null) r.Name.ForegroundColor = Gold;
                continue;
            }
            SetText(r.Name, changed ? e.Label + " *" : e.Label);
            SetText(r.Chance, DropEditor.Shown(e, _editor.Value(e)));
            SetText(r.Odds, _editor.Odds(e));
            SetText(r.Default, DropEditor.Shown(e, e.Default));
            foreach (var label in new[] { r.Name, r.Chance })
                if (label is not null) label.ForegroundColor = changed ? Warning : Text;
        }

        var s = _editor.Selected;
        Put("item_title", s?.Label ?? group.Title);
        Put("help_1", group.Line1);
        Put("help_2", group.Line2);
        Put("item_value", s is null ? "" : DropEditor.Shown(s, _editor.Value(s)), s is not null && _editor.Changed(s) ? Warning : Text);
        Put("item_odds", s is null ? "" : group.Share ? $"Really {_editor.Odds(s)} of these drops" : group.Id == "quantity" ? $"Now {_editor.Odds(s)}" : $"Really {_editor.Odds(s)}");
        Put("item_default", s is null ? "" : $"Default {DropEditor.Shown(s, s.Default)}");

        bool idle = _saving is null && !_loading, unlocked = _canEdit && _free && idle, edit = unlocked && s is not null;
        foreach (string name in new[] { "div10", "div2", "minus", "plus", "mul2", "mul10", "zero", "default", "paste" }) Enable(name, edit);
        Enable("prev", _editor.Page > 0);
        Enable("next", _editor.Page < pages - 1);
        Enable("reset_all", unlocked && _editor.Loaded);
        if (_buttons.TryGetValue("reset_all", out var reset) && reset.Caption is { } resetCaption)
        {
            SetText(resetCaption, _resetArmed ? "Sure? Click again" : "Reset");
            if (_resetArmed) resetCaption.ForegroundColor = Warning;
        }
        Enable("undo", idle && _editor.PendingCount > 0);
        Enable("save", unlocked && _editor.PendingCount > 0);
        Enable("mode_default", _canEdit && idle);
        Enable("mode_free", _canEdit && idle);
        Pick("mode_default", _editor.Loaded && !_free);
        Pick("mode_free", _editor.Loaded && _free);
        int n = _editor.PendingCount;
        if (_status.Length > 0) Put("status_value", _status, _statusColour);
        else if (!_free) Put("status_value", _editor.Loaded ? "Vaalforged loot is on. Press Free mode to make your own." : "", TextMuted);
        else Put("status_value", n == 0 ? "Nothing changed." : n == 1 ? "1 change not saved yet." : $"{n} changes not saved yet.", n == 0 ? TextMuted : Warning);
    }

    IUiWindow? Load(IUiControl page)
    {
        var size = AtcTabs.PageSize();
        // 1390 x 756 is the room in All The Commands before it said how much there is.
        string kind = size is not { } s || s.Height < 1224f || s.Width < 1890f ? "Small" : s.Width < 2330f ? "Compact" : "Wide";
        string path = $"Metadata/UI/Mods/vaalforged-drop/DropTab{kind}.ui";
        IUiService ui = context.Game.Ui;
        IUiWindow direct = ui.CreateWindowInto(page, path, "vd_tab");
        if (direct.NativeHandle != nint.Zero) return direct;
        context.Logger.Warn($"Loading {path} into the tab page failed; retrying inside a plain frame.");
        IUiControl host = ui.CreateFrame(page, "vd_tab_host");
        host.SetPosition(0f, 0f);
        host.SetSize(size?.Width + 12f ?? 1424f, size?.Height + 12f ?? 820f);
        IUiWindow hosted = ui.CreateWindowInto(host, path, "vd_tab_hosted");
        if (hosted.NativeHandle != nint.Zero) return hosted;
        host.Visible = false;
        context.Logger.Error($"The game could not load {path}; see nativemods-shim.log.");
        AtcTabs.Status("Vaalforged Drop: the tab layout did not load. Waypoint's settings still work.");
        return null;
    }

    Btn Wire(string name, Action click, string colour = ButtonText)
    {
        IButton? button = _layout?.Find<IButton>($"{name}_button");
        if (button is null) context.Logger.Warn($"Vaalforged Drop: {name}_button is missing from the layout.");
        else
            button.Clicked += () =>
            {
                try
                {
                    if (_saving is null && !_loading) Say("", TextMuted);
                    if (name != "reset_all") _resetArmed = false;
                    click();
                    Refresh();
                }
                catch (Exception ex) { context.Logger.Warn($"Vaalforged Drop: {name} failed: {ex.Message}"); }
            };
        return new(button, _layout?.Find<ILabel>($"{name}_label"), _layout?.Find<IUiControl>($"{name}_highlight"), colour);
    }

    void Enable(string name, bool on)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        if (b.Button is { } button) button.Enabled = on;
        if (b.Caption is { } caption) caption.ForegroundColor = on ? b.Colour : TextFaint;
    }

    void Pick(string name, bool on)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        if (b.Highlight is { } highlight) highlight.Visible = on;
        if (on && b.Caption is { } caption) caption.ForegroundColor = Gold;
    }

    void PickSort(string name, DropEditor.SortColumn column)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        bool on = _editor.SortedBy == column;
        if (b.Highlight is { } highlight) highlight.Visible = on;
        if (b.Caption is { } caption) caption.ForegroundColor = on ? Gold : ButtonText;
    }

    void Put(string id, string text, string? colour = null)
    {
        if (!_labels.TryGetValue(id, out var label) || label is null) return;
        SetText(label, text);
        if (colour is not null) label.ForegroundColor = colour;
    }

    static void SetText(ILabel? label, string text)
    {
        if (label is not null && label.Text != text) label.Text = text;
    }
}
