using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>The "Vaalforged Drop" tab inside All The Commands (layout C): the group is picked above the table, the
/// table shows Chance | Default | Odds, the right panel edits the selected row and lists what a tier or type gives.
/// Finds the layout's controls, shows <see cref="DropEditor"/> in them and forwards clicks.</summary>
internal sealed class DropTab(IClientContext context)
{
    // All The Commands 2.1's palette (its src/Client/Ui/Theme.cs). Accent red is never a text colour.
    const string Heading = "rgb(255, 122, 92)", Text = "rgb(255, 246, 238)", TextMuted = "rgb(224, 207, 198)",
        TextFaint = "rgb(196, 174, 164)", Success = "rgb(182, 245, 168)", Changed = "rgb(255, 211, 107)",
        Error = "rgb(255, 179, 163)", White = "rgb(255, 255, 255)", Disabled = "rgb(150, 128, 120)";
    const float AnswerSeconds = 6f;
    const int PageButtons = 7;

    sealed record Btn(IButton? Button, ILabel? Caption, IUiControl? Highlight, string Colour);
    sealed record Row(Btn Button, ILabel? Name, ILabel? Chance, ILabel? Trend, ILabel? Default, ILabel? Odds);
    sealed record GivesRow(ILabel? Name, ILabel? Chance, ILabel? Odds);
    sealed record Pager(Btn Prev, Btn Next, Btn[] Pages);

    readonly DropEditor _editor = new();
    readonly Dictionary<string, ILabel?> _labels = [];
    readonly Dictionary<string, Btn> _buttons = [];
    readonly List<Row> _rows = [];
    readonly List<GivesRow> _gives = [];
    readonly List<PageSlot> _pageSlots = [], _givesSlots = [];
    Pager? _pager, _givesPager;
    IUiWindow? _layout;
    IComboBox? _category;
    string _categoryItems = "", _atcStatus = "";
    bool _filling;
    DropEntry? _givesFor;
    int _givesPage;
    DropChange[]? _saving;
    int _id, _stateId, _saveId;
    float _wait;
    bool _loading, _canEdit, _free, _resetArmed;
    string _status = "", _statusColour = TextMuted;

    public void Build(IUiControl page)
    {
        Closed();
        if (Load(page) is not { } loaded) return;
        var (l, kind) = loaded;
        _layout = l;
        foreach (string id in new[] { "list_title", "list_hint", "item_title", "help_1", "help_2", "item_caption", "item_value",
                     "item_default", "item_odds", "status_value", "category_count", "gives_title", "gives_name_head" })
            _labels[id] = l.Find<ILabel>(id);
        if (l.Find<IUiControl>("category_host") is { } host)
        {
            // gen_vaalforged_drop_ui.py: the host is 520 x 44 (380 in the Small layout).
            _category = context.Game.Ui.CreateComboBox(host, "vd_category");
            _category.SetPosition(0f, 0f);
            _category.SetSize(kind == "Small" ? 380f : 520f, 44f);
            _category.SelectionChanged += i =>
            {
                if (_filling || i < 0 || i == _editor.GroupIndex) return;
                Click(() => { _editor.SelectGroup(i); _givesFor = null; _givesPage = 0; });
            };
        }
        for (int i = 0; l.Find<IButton>($"row_{i}_button") is not null; i++)
        {
            int row = i;
            _rows.Add(new(Wire($"row_{i}", () => OnRow(row)), l.Find<ILabel>($"row_{i}_name"), l.Find<ILabel>($"row_{i}_chance"),
                l.Find<ILabel>($"row_{i}_trend"), l.Find<ILabel>($"row_{i}_default"), l.Find<ILabel>($"row_{i}_odds")));
        }
        for (int i = 0; l.Find<ILabel>($"gives_{i}_name") is not null; i++)
            _gives.Add(new(l.Find<ILabel>($"gives_{i}_name"), l.Find<ILabel>($"gives_{i}_chance"), l.Find<ILabel>($"gives_{i}_odds")));
        _pager = WirePager("page", _pageSlots, p => _editor.GoTo(p, _rows.Count), by => _editor.Turn(by, _rows.Count));
        if (_gives.Count > 0)
            _givesPager = WirePager("gives_page", _givesSlots, p => _givesPage = p, by => _givesPage += by);
        void Add(string name, Action click) => _buttons[name] = Wire(name, click, name == "save" ? White : Text);
        Add("sort_chance", () => _editor.Sort(DropEditor.SortColumn.Chance));
        Add("sort_default", () => _editor.Sort(DropEditor.SortColumn.Default));
        Add("sort_odds", () => _editor.Sort(DropEditor.SortColumn.Odds));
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
        _category = null;
        _categoryItems = "";
        _labels.Clear();
        _buttons.Clear();
        _rows.Clear();
        _gives.Clear();
        _pager = _givesPager = null;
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
            Say(state.Message, Changed);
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

    /// <summary>A row: a header opens or closes its type; any row (header or tier) also fills "What this gives".</summary>
    void OnRow(int row)
    {
        if (_editor.Row(row, _rows.Count) is not { } e) return;
        _editor.Select(e);
        // A scarab or card keeps the list of its tier or type; a tier or type shows its own.
        if (_editor.Gives(e).Count > 0) (_givesFor, _givesPage) = (e, 0);
        _editor.GoTo(_editor.Page, _rows.Count); // closing a type can leave fewer pages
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
            Say("This replaces all your changes with the default loot.", Changed);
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
            Say("Save or Undo your changes first.", Changed);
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
        else Say("The clipboard does not hold a number.", Changed);
    }

    void Say(string text, string colour) => (_status, _statusColour) = (text, colour);

    /// <summary>Scarab and card rows show a computed share; the rest the value as set.</summary>
    static bool Computed(DropEntry e) =>
        DropEditor.IsHeader(e) || DropEditor.IsWeight(e) || e.Group is "scarabs" or "cardTiers";

    string ChanceShown(DropEntry e) => Computed(e)
        ? _editor.Chance(e) is { } c ? DropEditor.ChanceText(c) : ""
        : DropEditor.Shown(e, _editor.Value(e));

    string DefaultShown(DropEntry e) => Computed(e)
        ? _editor.DefaultChance(e) is { } c ? DropEditor.ChanceText(c) : ""
        : DropEditor.Shown(e, e.Default);

    void Refresh()
    {
        if (_layout is null) return;
        var group = _editor.Current;
        FillCategories();
        Put("list_title", group.Title);
        Put("list_hint", group.Id switch
        {
            "scarabs" => "Chance = how many of all scarab drops are this. Click a type to open it.",
            "cardTiers" or "cardWeights" => "Chance = how many of all card drops are this.",
            _ when group.Share => "Chance = how many of these drops are this.",
            _ => group.Line1,
        });
        int changedHere = _editor.ChangedIn(_editor.GroupIndex), changedAll = _editor.PendingCount;
        Put("category_count", changedAll == 0 ? "" : changedHere == changedAll ? $"{changedAll} not saved"
            : $"{changedHere} here, {changedAll} in all not saved", Changed);
        PickSort("sort_chance", DropEditor.SortColumn.Chance);
        PickSort("sort_default", DropEditor.SortColumn.Default);
        PickSort("sort_odds", DropEditor.SortColumn.Odds);

        _editor.GoTo(_editor.Page, Math.Max(1, _rows.Count));
        for (int i = 0; i < _rows.Count; i++)
        {
            Row r = _rows[i];
            var e = _editor.Row(i, _rows.Count);
            if (r.Button.Button is { } button) button.Visible = e is not null;
            if (e is null) continue;
            bool header = DropEditor.IsHeader(e), own = _editor.Changed(e);
            int trend = _editor.Trend(e);
            if (r.Button.Highlight is { } h) h.Visible = e == _editor.Selected || header && e.Key == _givesFor?.Key && e.Group == _givesFor.Group;
            SetText(r.Name, e.Label);
            SetText(r.Chance, ChanceShown(e));
            SetText(r.Trend, trend > 0 ? "+" : trend < 0 ? "-" : "");
            SetText(r.Default, DefaultShown(e));
            SetText(r.Odds, _editor.Odds(e));
            Colour(r.Name, header ? Heading : Text);
            // Changed by the player: gold. Changed only through another change: white with a muted sign. Else plain.
            Colour(r.Chance, own ? Changed : Text);
            Colour(r.Trend, own ? Changed : TextMuted);
            Colour(r.Default, trend != 0 ? Text : TextFaint);
        }
        ShowPager(_pager, _pageSlots, _editor.Page, _editor.Pages(Math.Max(1, _rows.Count)));
        ShowSelected(group);
        ShowGives();

        bool idle = _saving is null && !_loading, unlocked = _canEdit && _free && idle, edit = unlocked && _editor.Selected is { } picked && !DropEditor.IsHeader(picked);
        foreach (string name in new[] { "div10", "div2", "minus", "plus", "mul2", "mul10", "zero", "default", "paste" }) Enable(name, edit);
        Enable("reset_all", unlocked && _editor.Loaded);
        if (_buttons.TryGetValue("reset_all", out var reset) && reset.Caption is { } resetCaption)
        {
            SetText(resetCaption, _resetArmed ? "Sure? Click again" : "Reset all");
            if (_resetArmed) resetCaption.ForegroundColor = Changed;
        }
        int n = _editor.PendingCount;
        Enable("undo", idle && n > 0);
        Enable("save", unlocked && n > 0);
        if (_buttons.TryGetValue("save", out var save)) SetText(save.Caption, n > 0 ? $"Save changes ({n})" : "Save changes");
        Enable("mode_default", _canEdit && idle);
        Enable("mode_free", _canEdit && idle);
        Pick("mode_default", _editor.Loaded && !_free);
        Pick("mode_free", _editor.Loaded && _free);
        if (_status.Length > 0) Put("status_value", _status, _statusColour);
        else if (!_free) Put("status_value", _editor.Loaded ? "Vaalforged loot is on. Switch Loot to Free to make your own." : "", TextMuted);
        else Put("status_value", n == 0 ? "Nothing changed." : n == 1 ? "1 change not saved yet." : $"{n} changes not saved yet.", n == 0 ? TextMuted : Changed);

        string line = $"Vaalforged Drop - {group.Title} - " + (n == 0 ? "nothing changed" : $"{n} changed");
        if (line != _atcStatus) AtcTabs.Status(_atcStatus = line);
    }

    /// <summary>The group list, with how many changes each holds; refilled only when that changes.</summary>
    void FillCategories()
    {
        if (_category is null) return;
        var items = DropEditor.Groups.Select((g, i) => _editor.ChangedIn(i) is var n && n > 0 ? $"{g.Title}  ({n} changed)" : g.Title).ToList();
        string joined = string.Join("\n", items);
        _filling = true;
        try
        {
            if (joined != _categoryItems)
            {
                _categoryItems = joined;
                _category.ClearItems();
                foreach (string item in items) _category.AddItem(item);
            }
            if (_category.SelectedIndex != _editor.GroupIndex) _category.SelectedIndex = _editor.GroupIndex;
        }
        finally { _filling = false; }
    }

    void ShowSelected(DropEditor.Group group)
    {
        var s = _editor.Selected;
        Put("item_title", s?.Label ?? group.Title);
        Put("help_1", group.Line1);
        Put("help_2", group.Line2);
        if (s is null)
        {
            foreach (string id in new[] { "item_value", "item_default", "item_odds" }) Put(id, "");
            return;
        }
        bool weight = DropEditor.IsWeight(s), own = _editor.Changed(s);
        Put("item_caption", weight ? "Weight" : "Chance");
        Put("item_value", DropEditor.Shown(s, _editor.Value(s)), own ? Changed : Text);
        Put("item_default", $"Default {DropEditor.Shown(s, s.Default)}");
        Put("item_odds", weight ? $"Chance {ChanceShown(s)} of all, {_editor.Odds(s)}"
            : group.Share ? $"Really {_editor.Odds(s)} of these drops" : group.Id == "quantity" ? $"Now {_editor.Odds(s)}" : $"Really {_editor.Odds(s)}");
    }

    void ShowGives()
    {
        if (_gives.Count == 0) return;
        bool cards = _editor.Current.Id is "cardTiers" or "cardWeights";
        Put("gives_name_head", cards ? "Card" : "Scarab");
        var target = _givesFor;
        var list = target is null ? [] : _editor.Gives(target);
        Put("gives_title", target is null || list.Count == 0 ? "What this gives" : $"What this gives: {target.Label.TrimStart('[', '+', '-', ']', ' ')}");
        int pages = Math.Max(1, (list.Count + _gives.Count - 1) / _gives.Count);
        _givesPage = Math.Clamp(_givesPage, 0, pages - 1);
        for (int i = 0; i < _gives.Count; i++)
        {
            var row = _gives[i];
            var e = list.ElementAtOrDefault(_givesPage * _gives.Count + i);
            if (e is null && i == 0 && list.Count == 0)
            {
                SetText(row.Name, _editor.Current.Id is "scarabs" or "cardTiers" or "cardWeights" ? "Click a tier or a type to see what it gives." : "");
                Colour(row.Name, TextFaint);
                SetText(row.Chance, "");
                SetText(row.Odds, "");
                continue;
            }
            SetText(row.Name, e?.Label ?? "");
            Colour(row.Name, e is not null && _editor.Changed(e) ? Changed : Text);
            SetText(row.Chance, e is null ? "" : ChanceShown(e));
            SetText(row.Odds, e is null ? "" : _editor.Odds(e));
        }
        ShowPager(_givesPager, _givesSlots, _givesPage, pages);
    }

    Pager? WirePager(string prefix, List<PageSlot> slots, Action<int> goTo, Action<int> turn)
    {
        if (_layout?.Find<IButton>($"{prefix}_prev_button") is null) return null;
        var pages = new Btn[PageButtons];
        for (int i = 0; i < PageButtons; i++)
        {
            int at = i;
            pages[i] = Wire($"{prefix}_{i}", () => { if (at < slots.Count && !slots[at].Gap) goTo(slots[at].Page - 1); });
        }
        return new(Wire($"{prefix}_prev", () => turn(-1)), Wire($"{prefix}_next", () => turn(1)), pages);
    }

    /// <summary>Numbered pages: hidden when everything fits one page; the current page red, a gap "...".</summary>
    static void ShowPager(Pager? pager, List<PageSlot> slots, int page, int pages)
    {
        if (pager is null) return;
        slots.Clear();
        slots.AddRange(DropPages.Slots(page + 1, pages, PageButtons));
        bool shown = slots.Count > 0;
        foreach (var arrow in new[] { pager.Prev, pager.Next })
            if (arrow.Button is { } b) b.Visible = shown;
        if (pager.Prev.Button is { } prev) prev.Enabled = page > 0;
        if (pager.Next.Button is { } next) next.Enabled = page < pages - 1;
        Colour(pager.Prev.Caption, page > 0 ? Text : Disabled);
        Colour(pager.Next.Caption, page < pages - 1 ? Text : Disabled);
        for (int i = 0; i < pager.Pages.Length; i++)
        {
            Btn b = pager.Pages[i];
            bool used = i < slots.Count;
            if (b.Button is { } button) { button.Visible = used; button.Enabled = used && !slots[i].Gap; }
            if (!used) continue;
            bool current = !slots[i].Gap && slots[i].Page == page + 1;
            SetText(b.Caption, slots[i].Gap ? "..." : slots[i].Page.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Colour(b.Caption, current ? White : Text);
            if (b.Highlight is { } h) h.Visible = current;
        }
    }

    (IUiWindow Layout, string Kind)? Load(IUiControl page)
    {
        var size = AtcTabs.PageSize();
        // 1390 x 756 is the room in All The Commands before it said how much there is.
        string kind = size is not { } s || s.Height < 1224f || s.Width < 1890f ? "Small" : s.Width < 2330f ? "Compact" : "Wide";
        string path = $"Metadata/UI/Mods/vaalforged-drop/DropTab{kind}.ui";
        IUiService ui = context.Game.Ui;
        IUiWindow direct = ui.CreateWindowInto(page, path, "vd_tab");
        if (direct.NativeHandle != nint.Zero) return (direct, kind);
        context.Logger.Warn($"Loading {path} into the tab page failed; retrying inside a plain frame.");
        IUiControl host = ui.CreateFrame(page, "vd_tab_host");
        host.SetPosition(0f, 0f);
        host.SetSize(size?.Width + 12f ?? 1424f, size?.Height + 12f ?? 820f);
        IUiWindow hosted = ui.CreateWindowInto(host, path, "vd_tab_hosted");
        if (hosted.NativeHandle != nint.Zero) return (hosted, kind);
        host.Visible = false;
        context.Logger.Error($"The game could not load {path}; see nativemods-shim.log.");
        AtcTabs.Status("Vaalforged Drop: the tab layout did not load. Waypoint's settings still work.");
        return null;
    }

    /// <summary>Runs a click: clears the last status, disarms Reset all, redraws; a failure is logged, not thrown.</summary>
    void Click(Action click, string name = "")
    {
        try
        {
            if (_saving is null && !_loading) Say("", TextMuted);
            if (name != "reset_all") _resetArmed = false;
            click();
            Refresh();
        }
        catch (Exception ex) { context.Logger.Warn($"Vaalforged Drop: {name} failed: {ex.Message}"); }
    }

    Btn Wire(string name, Action click, string colour = Text)
    {
        IButton? button = _layout?.Find<IButton>($"{name}_button");
        if (button is null) context.Logger.Warn($"Vaalforged Drop: {name}_button is missing from the layout.");
        else button.Clicked += () => Click(click, name);
        return new(button, _layout?.Find<ILabel>($"{name}_label"), _layout?.Find<IUiControl>($"{name}_highlight"), colour);
    }

    void Enable(string name, bool on)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        if (b.Button is { } button) button.Enabled = on;
        Colour(b.Caption, on ? b.Colour : Disabled);
    }

    /// <summary>One half of the Loot switch: on is red with white text.</summary>
    void Pick(string name, bool on)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        if (b.Highlight is { } highlight) highlight.Visible = on;
        if (on) Colour(b.Caption, White);
    }

    void PickSort(string name, DropEditor.SortColumn column)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        bool on = _editor.SortedBy == column;
        if (b.Highlight is { } highlight) highlight.Visible = on;
        Colour(b.Caption, on ? White : Text);
    }

    void Put(string id, string text, string? colour = null)
    {
        if (!_labels.TryGetValue(id, out var label) || label is null) return;
        SetText(label, text);
        if (colour is not null) label.ForegroundColor = colour;
    }

    static void Colour(ILabel? label, string colour)
    {
        if (label is not null) label.ForegroundColor = colour;
    }

    static void SetText(ILabel? label, string text)
    {
        if (label is not null && label.Text != text) label.Text = text;
    }
}
