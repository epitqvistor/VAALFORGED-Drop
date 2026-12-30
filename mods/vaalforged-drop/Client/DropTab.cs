using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>The "Vaalforged Drop" tab inside All The Commands: the group is picked above the table, the
/// table shows Chance | Default | Odds, the right panel edits the selected row and lists what a tier or type gives.
/// Finds the layout's controls, shows <see cref="DropEditor"/> in them and forwards clicks.</summary>
internal sealed partial class DropTab(IClientContext context)
{
    // All The Commands' palette (its src/Client/Ui/Theme.cs); Same is for a default the chance still equals. Accent red is never a text colour.
    const string Heading = "rgb(255, 122, 92)", Text = "rgb(255, 246, 238)", TextMuted = "rgb(224, 207, 198)",
        Same = "rgb(154, 135, 128)", Success = "rgb(182, 245, 168)", Changed = "rgb(255, 211, 107)",
        Error = "rgb(255, 179, 163)", White = "rgb(255, 255, 255)", Disabled = "rgb(150, 128, 120)";
    const float AnswerSeconds = 6f;
    const int PageButtons = 7;

    sealed record Btn(IButton? Button, ILabel? Caption, IUiControl? Highlight, string Colour);
    sealed record Row(Btn Button, ILabel? Name, ILabel? Note, ILabel? Chance, ILabel? Default, ILabel? Odds,
        IUiControl? Stripe, IUiControl? Line, IUiControl?[] Rules, IUiControl? Closed, IUiControl? Open,
        IUiControl? UpOwn, IUiControl? DownOwn, IUiControl? Up, IUiControl? Down,
        IUiControl? Band, IUiControl? Nest, IUiControl? Rail, IUiControl? Track, IUiControl? Meter);
    sealed record GivesRow(IUiControl? Root, ILabel? Name, ILabel? Chance, ILabel? Odds);
    sealed record Pager(Btn Prev, Btn Next, Btn[] Pages);

    readonly DropEditor _editor = new();
    readonly Dictionary<string, ILabel?> _labels = [];
    readonly Dictionary<string, Btn> _buttons = [];
    readonly List<Row> _rows = [];
    readonly List<GivesRow> _gives = [];
    readonly List<(Btn Button, ILabel? Count)> _picks = [];
    readonly List<PageSlot> _pageSlots = [], _givesSlots = [];
    Pager? _pager, _givesPager;
    IUiWindow? _layout;
    DropLayout _sizes = DropLayout.For("Wide");
    IUiControl? _popup, _dot, _givesLine, _numberEdge, _searchEdge;
    bool _picking;
    // The number box, what it held when last read, and the row that was for.
    ITextBox? _number, _search;
    (Func<ITextBox, string> Read, Action<ITextBox, string> Write)? _text;
    string _searchSeen = "", _numberSeen = "", _numberFor = "", _atcStatus = "";
    bool _canType, _typing;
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
        _sizes = DropLayout.For(kind);
        foreach (string id in new[] { "list_title", "list_hint", "item_title", "help", "item_caption", "item_value",
                     "item_line", "number_hint", "status_value", "search_hint", "pick_value", "pick_count", "gives_title", "gives_count", "gives_name_head",
                     "gives_chance_head", "gives_odds_head" })
            _labels[id] = l.Find<ILabel>(id);
        for (int i = 0; l.Find<IButton>($"row_{i}_button") is not null; i++)
        {
            int row = i;
            _rows.Add(new(Wire($"row_{i}", () => OnRow(row)), l.Find<ILabel>($"row_{i}_name"), l.Find<ILabel>($"row_{i}_note"), l.Find<ILabel>($"row_{i}_chance"),
                l.Find<ILabel>($"row_{i}_default"), l.Find<ILabel>($"row_{i}_odds"), Part("stripe"), Part("line"),
                [Part("rule_1"), Part("rule_2")], Part("closed"), Part("open"), Part("up_own"), Part("down_own"), Part("up"), Part("down"),
                Part("band"), Part("nest"), Part("rail"), Part("track"), Part("meter")));
            IUiControl? Part(string name) => l.Find<IUiControl>($"row_{row}_{name}");
        }
        for (int i = 0; l.Find<ILabel>($"gives_{i}_name") is not null; i++)
            _gives.Add(new(l.Find<IUiControl>($"gives_{i}_row"), l.Find<ILabel>($"gives_{i}_name"), l.Find<ILabel>($"gives_{i}_chance"), l.Find<ILabel>($"gives_{i}_odds")));
        _givesLine = l.Find<IUiControl>("gives_head_line");
        // A native ComboBox drops down only a few rows and scrolls the rest, so the groups are in a panel of their own.
        _popup = l.Find<IUiControl>("pick_popup");
        _dot = l.Find<IUiControl>("pick_dot");
        if (l.Find<IButton>("pick_button") is { } pick) pick.Clicked += () => Click(() => _picking = !_picking, "pick");
        for (int i = 0; i < DropEditor.Groups.Length; i++)
        {
            int group = i;
            _picks.Add((Wire($"pick_{i}", () =>
            {
                if (group == _editor.GroupIndex && !_editor.Searching) return;
                ClearSearch();
                _editor.SelectGroup(group);
                (_givesFor, _givesPage) = (null, 0);
            }), l.Find<ILabel>($"pick_{i}_count")));
        }
        _number = l.Find<ITextBox>("number_box");
        _numberEdge = l.Find<IUiControl>("number_box_edge");
        if (_number is not null) _number.MaxLength = 16;
        _search = l.Find<ITextBox>("search_box");
        _searchEdge = l.Find<IUiControl>("search_box_edge");
        if (_search is not null) _search.MaxLength = 40;
        _editor.Seek("", _rows.Count); // the box of a new window is empty
        _text = AtcTabs.TextBoxes();
        BuildPresets(l);
        BuildFilter(l);
        _pager = WirePager("page", _pageSlots, p => _editor.GoTo(p, _rows.Count), by => _editor.Turn(by, _rows.Count));
        if (_gives.Count > 0)
            _givesPager = WirePager("gives_page", _givesSlots, p => _givesPage = p, by => _givesPage += by);
        void Add(string name, Action click) => _buttons[name] = Wire(name, click, name == "save" ? White : Text);
        Add("search_clear", ClearSearch);
        Add("hide_off", _editor.ToggleHideOff);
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
        _resetArmed = _picking = _presetsOpen = false;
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
        ReadNumber();
        ReadSearch();
        PresetFrame(deltaSeconds);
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
        _popup = _dot = _givesLine = _numberEdge = _searchEdge = null;
        _number = _search = null;
        _text = null;
        (_searchSeen, _numberSeen, _numberFor, _picking) = ("", "", "", false);
        _picks.Clear();
        _labels.Clear();
        _buttons.Clear();
        _rows.Clear();
        _gives.Clear();
        _pager = _givesPager = null;
        ClosedPresets();
        ClosedFilter();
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

    /// <summary>The hotkey turned an item off or on.</summary>
    public void OnItem(DropChange change)
    {
        _editor.Took(change);
        Refresh();
    }

    /// <summary>A row: a header opens or closes its type; any row (header or tier) also fills "What this gives".</summary>
    void OnRow(int row)
    {
        if (_editor.Row(row, _rows.Count) is not { } e || DropEditor.IsCaption(e)) return;
        int group = _editor.GroupIndex;
        _editor.Click(row, _rows.Count);
        if (group != _editor.GroupIndex) (_givesFor, _givesPage) = (null, 0); // found by a search, in another group
        // A scarab or card keeps the list of its tier or type; a tier or type shows its own.
        if (_editor.Gives(e).Count > 0) (_givesFor, _givesPage) = (e, 0);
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

    /// <summary>Scarab, card and unique rows show a computed share; the rest the value as set.</summary>
    static bool Computed(DropEntry e) => DropEditor.Computed(e);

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
        ShowPicker(group);
        ShowSearch();
        Put("list_title", _editor.Searching ? "Found" : group.Title);
        Put("list_hint", _editor.Searching ? _editor.Visible.Count(e => !DropEditor.IsHeader(e)) switch
        {
            0 => "Nothing has this in its name",
            var found => $"{found} found in every group, those that never drop too",
        }
        : group.Id switch
        {
            "scarabs" => "Chance = how many of all scarab drops are this",
            "cardTiers" or "cardWeights" => "Chance = how many of the usual card drops are this",
            UniqueSorts.Tiers => "Chance = how many of the usual unique drops are this",
            _ when group.Share => "Chance = how many of these drops are this",
            _ => group.Line1,
        });
        PickSort("sort_chance", DropEditor.SortColumn.Chance);
        PickSort("sort_default", DropEditor.SortColumn.Default);
        PickSort("sort_odds", DropEditor.SortColumn.Odds);

        _editor.GoTo(_editor.Page, Math.Max(1, _rows.Count));
        _top = _editor.TopChances();
        for (int i = 0; i < _rows.Count; i++) ShowRow(_rows[i], _editor.Row(i, _rows.Count), i % 2 == 1);
        ShowPager(_pager, _pageSlots, _editor.Page, _editor.Pages(Math.Max(1, _rows.Count)), _sizes.ListWidth, _sizes.PanelHeight, _editor.CanTurnBack);
        ShowSelected(group);
        ShowFilter();
        ShowGives();
        ShowPresets();

        bool idle = _saving is null && !_loading, unlocked = _canEdit && _free && idle;
        _canType = unlocked && _editor.Selected is not null;
        foreach (string name in new[] { "div10", "div2", "minus", "plus", "mul2", "mul10", "zero", "default", "paste" }) Enable(name, _canType);
        ShowNumber();
        Enable("reset_all", unlocked && _editor.Loaded);
        if (_buttons.TryGetValue("reset_all", out var reset) && reset.Caption is { } resetCaption)
        {
            SetText(resetCaption, _resetArmed ? "Sure?" : "Reset all");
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
        else if (!_free) Put("status_value", _editor.Loaded ? "Vaalforged loot. Switch Preset to Free to make your own." : "", TextMuted);
        else Put("status_value", "Free mode - " + (n == 0 ? "no unsaved changes" : n == 1 ? "1 unsaved change" : $"{n} unsaved changes"), TextMuted);

        string line = $"Vaalforged Drop - {group.Title} - " + (n == 0 ? "nothing changed" : $"{n} changed");
        if (line != _atcStatus) AtcTabs.Status(_atcStatus = line);
    }

    (double Types, double Plain) _top;

    void ShowRow(Row r, DropEntry? e, bool odd)
    {
        if (r.Button.Button is { } button) button.Visible = e is not null;
        if (e is null) return;
        RowKind kind = DropEditor.KindOf(e);
        bool caption = kind == RowKind.Caption, type = kind == RowKind.Type, child = kind == RowKind.Child, own = _editor.Changed(e);
        int trend = _editor.Trend(e);
        Show(r.Button.Highlight, e == _editor.Selected);
        Show(r.Stripe, odd && kind == RowKind.Plain);
        Show(r.Band, type);
        Show(r.Nest, child);
        Show(r.Rail, child);
        foreach (var rule in r.Rules) Show(rule, !caption);
        Show(r.Line, caption);
        Show(r.Closed, type && !_editor.IsOpen(e));
        Show(r.Open, type && _editor.IsOpen(e));
        // Changed by the player: gold. Changed only through another change: white with a muted arrow. Else plain.
        Show(r.UpOwn, trend > 0 && own);
        Show(r.DownOwn, trend < 0 && own);
        Show(r.Up, trend > 0 && !own);
        Show(r.Down, trend < 0 && !own);

        float left = _sizes.NameLeftOf(kind), width = _sizes.NameLeft + _sizes.NameWidth - left, high = _sizes.RowHeight;
        var (typeName, count) = _editor.NameOf(e);
        // A unique says its tier in a narrow column of its own, left of the chance.
        bool tiered = e.Group == UniqueSorts.Items && _sizes.TierWidth > 0f;
        if (tiered) width -= _sizes.TierWidth;
        string name = DropText.Fit(type ? typeName : e.Label, type ? _sizes.TypeNameWidth - 12f : width, "NormalSC");
        // A caption is as wide as its text, with its note right after it; the types' counts are in a column.
        bool noted = caption || type || tiered;
        float named = type ? _sizes.TypeNameWidth : caption ? Math.Min(width, DropText.Line(name, "NormalSC") + 12f) : width;
        Place(r.Name, left, 0f, named, high, _sizes.RowWidth, high);
        SetText(r.Name, name);
        // What never drops is dimmed, so what is turned off is seen at a glance.
        Colour(r.Name, caption ? Heading : e != _editor.Selected && _editor.Chance(e) is 0 ? Disabled : child ? TextMuted : Text);
        Show(r.Note, noted);
        if (noted)
        {
            Place(r.Note, left + named, 0f, (caption ? _sizes.RowWidth : _sizes.ChanceLeft) - left - named, high, _sizes.RowWidth, high);
            Colour(r.Note, caption ? TextMuted : Same);
            if (type) SetText(r.Note, _sizes.TypeCount(count, DropEditor.WordOf(e.Group)));
            else if (tiered) SetText(r.Note, UniqueSorts.Short(e.Pool ?? ""));
            else SetText(r.Note, _editor.Note(e) is { Length: > 0 } note ? "-  " + note : "");
        }
        Place(r.Chance, _sizes.ChanceLeft, 0f, trend == 0 ? _sizes.ChanceWidth : _sizes.ChanceWidthWithArrow, high, _sizes.RowWidth, high);
        SetText(r.Chance, caption ? "" : ChanceShown(e));
        Colour(r.Chance, own ? Changed : child ? TextMuted : Text);
        ShowMeter(r, e, caption || _editor.OfItsUsual(e) ? 0 : e.Key == UniqueSorts.All ? 100 : kind == RowKind.Plain ? _top.Plain : _top.Types);
        SetText(r.Default, caption ? "" : DefaultShown(e));
        Colour(r.Default, trend != 0 ? Text : Same);
        SetText(r.Odds, caption ? "" : _editor.Odds(e));
    }

    /// <summary>The bar under a chance: how it compares with the highest one.</summary>
    void ShowMeter(Row r, DropEntry e, double top)
    {
        float length = top > 0 && _editor.Chance(e) is { } chance ? _sizes.Meter(chance / top) : 0f;
        Show(r.Track, top > 0);
        Show(r.Meter, length > 0f);
        if (length > 0f)
            Place(r.Meter, _sizes.ChanceLeft + _sizes.ChanceWidth - length, _sizes.RowHeight - DropLayout.MeterFoot, length, DropLayout.MeterHeight,
                _sizes.RowWidth, _sizes.RowHeight);
    }

    /// <summary>The group button ("Endgame > Scarabs", and how many changes it holds) and its list.</summary>
    void ShowPicker(DropEditor.Group group)
    {
        const float high = DropLayout.PickHeight;
        float room = _sizes.PickWidth - 60f;
        int changed = _editor.ChangedIn(_editor.GroupIndex);
        string text = DropText.Fit($"{group.Section} > {group.Title}", room, "NormalSC");
        Put("pick_value", text);
        Show(_dot, changed > 0);
        Put("pick_count", changed > 0 ? changed.ToString(System.Globalization.CultureInfo.InvariantCulture) : "");
        float after = 16f + Math.Min(room - 70f, DropText.Line(text, "NormalSC") + 10f);
        Place(_dot, after, (high - 16f) / 2f, 16f, 16f, _sizes.PickWidth, high);
        Place(_labels.GetValueOrDefault("pick_count"), after + 24f, 0f, 60f, high, _sizes.PickWidth, high);
        for (int i = 0; i < _picks.Count; i++)
        {
            Show(_picks[i].Button.Highlight, i == _editor.GroupIndex);
            SetText(_picks[i].Count, _editor.ChangedIn(i) is var n && n > 0 ? $"{n} changed" : "");
        }
        Show(_popup, _picking);
    }

    void ShowSelected(DropEditor.Group group)
    {
        var s = _editor.Selected;
        Put("item_title", s?.Label ?? group.Title);
        string? offBy = s is null ? null : _editor.OffBy(s);
        Put("help", offBy is null ? DropEditor.Help(group, s) : DropEditor.OffHelp);
        Put("item_caption", s is null ? "" : DropEditor.IsWeight(s) ? "Weight" : DropEditor.IsRate(s) ? "Drop rate" : group.Id == "quantity" ? "Amount" : "Chance");
        if (s is null)
        {
            foreach (string id in new[] { "item_value", "item_line" }) Put(id, "");
            return;
        }
        // Turned off by its tier or type, its own 100% says nothing: the panel says what did it.
        string value = offBy is null ? DropEditor.Shown(s, _editor.Value(s)) : "Off", odds = _editor.Odds(s);
        Put("item_value", value);
        Put("item_line", offBy is not null ? DropEditor.OffLine(offBy) : $"default {DropEditor.Shown(s, s.Default)} - " + (DropEditor.IsWeight(s) ? $"{ChanceShown(s)} of all, {odds}"
            : s.Key == UniqueSorts.All ? odds == "as usual" ? odds : $"{ChanceShown(s)} of the usual"
            : _editor.OfItsUsual(s) ? odds
            : DropEditor.IsRate(s) ? $"{ChanceShown(s)} of uniques, {odds}"
            : group.Share ? $"{odds} drops" : odds));
        // The default and the odds stand right after the value, whatever its length.
        float inner = _sizes.DetailWidth - 2 * DropLayout.Inset, wide = Math.Min(inner - 200f, DropText.Line(value, "LargeSC") + 14f);
        Place(_labels.GetValueOrDefault("item_line"), DropLayout.Inset + wide, DropLayout.ValueTop + 4f, inner - wide, DropLayout.ValueHeight - 4f,
            _sizes.DetailWidth, _sizes.PanelHeight);
    }

    /// <summary>The number box: what is typed there becomes the selected row's value at once.</summary>
    void ShowNumber()
    {
        bool box = _number is not null && _text is not null;
        Show(_number, box);
        Show(_numberEdge, box);
        if (_buttons.TryGetValue("paste", out var paste)) Show(paste.Button, !box);
        var s = _editor.Selected;
        Put("number_hint", !box || !_canType || s is null || _numberSeen.Length > 12 ? ""
            : DropEditor.IsWeight(s) ? "type a weight" : _editor.Current.Id == "quantity" ? "type a number" : "type a %");
        if (!box || _typing) return;
        string want = s is null ? "" : _editor.NumberText(s), key = s is null ? "" : $"{s.Group}/{s.Key}";
        // "55." or "0,5" stays as typed while it means the row's value.
        if (key == _numberFor && s is not null && DropEditor.Parse(_numberSeen) == _editor.Value(s)) return;
        _numberFor = key;
        _text!.Value.Write(_number!, want);
        _numberSeen = _text.Value.Read(_number!);
    }

    /// <summary>The search box and the button that hides what never drops. A text box draws over a popup, so it makes way.</summary>
    void ShowSearch()
    {
        bool box = _search is not null && _text is not null, covered = _picking || _presetsOpen;
        Show(_search, box && !covered);
        Show(_searchEdge, !covered);
        Show(_labels.GetValueOrDefault("search_hint"), !covered);
        Put("search_hint", !box ? "Search needs All The Commands 2.5" : _searchSeen.Length > 0 ? "" : "Search every group by name");
        Enable("search_clear", _editor.Searching);
        int off = _editor.OffCount;
        Enable("hide_off", _editor.Loaded && !_editor.Searching && (off > 0 || _editor.HideOff));
        if (_buttons.TryGetValue("hide_off", out var hide)) SetText(hide.Caption, _editor.HideText);
    }

    void ReadSearch()
    {
        if (_search is null || _text is not { } text) return;
        string now = text.Read(_search);
        if (now == _searchSeen) return;
        _searchSeen = now;
        Click(() => _editor.Seek(now, _rows.Count), "search");
    }

    void ClearSearch()
    {
        _editor.Seek("", _rows.Count);
        if (_search is null || _text is not { } text) return;
        text.Write(_search, "");
        _searchSeen = text.Read(_search);
    }

    /// <summary>A box says nothing when its text changes (3.29.3d), so it is read each frame.</summary>
    void ReadNumber()
    {
        if (_number is null || _text is not { } text) return;
        string now = text.Read(_number);
        if (now == _numberSeen) return;
        _numberSeen = now;
        if (!_canType || _editor.Selected is not { } e)
        {
            _numberFor = ""; // not now: the old text comes back
            Refresh();
        }
        else if (DropEditor.Parse(now) is { } value && value != _editor.Value(e))
        {
            _typing = true;
            try { Click(() => _editor.Set(e, value), "number"); }
            finally { _typing = false; }
        }
    }

    void ShowGives()
    {
        if (_gives.Count == 0) return;
        string one = _editor.ItemWord;
        bool any = one != "scarab" || _editor.Current.Id == "scarabs";
        var target = _givesFor ?? _editor.Selected;
        var list = !any || target is null ? [] : _editor.Gives(target);
        foreach (string id in new[] { "gives_title", "gives_count", "gives_name_head", "gives_chance_head", "gives_odds_head" })
            Show(_labels.GetValueOrDefault(id), any);
        Show(_givesLine, any);
        Put("gives_name_head", char.ToUpperInvariant(one[0]) + one[1..]);
        string what = one + (list.Count == 1 ? "" : "s");
        // The list can be of a type or tier other than the row being edited: then it says which.
        Put("gives_count", list.Count == 0 ? "click a tier or a type" : target!.Key == _editor.Selected?.Key ? $"{list.Count} {what}"
            : $"{target.Label.Split(" (")[0]} - {list.Count} {what}");
        int pages = Math.Max(1, (list.Count + _gives.Count - 1) / _gives.Count);
        _givesPage = Math.Clamp(_givesPage, 0, pages - 1);
        string font = _sizes.DetailWidth > 800f ? "Normal" : "SmallNormal";
        for (int i = 0; i < _gives.Count; i++)
        {
            var row = _gives[i];
            var e = list.ElementAtOrDefault(_givesPage * _gives.Count + i);
            Show(row.Root, e is not null);
            if (e is null) continue;
            SetText(row.Name, DropText.Fit(e.Label, _sizes.GivesNameWidth, font));
            Colour(row.Name, _editor.Changed(e) ? Changed : Text);
            SetText(row.Chance, ChanceShown(e));
            SetText(row.Odds, _editor.Odds(e));
        }
        ShowPager(_givesPager, _givesSlots, _givesPage, pages, _sizes.DetailWidth, _sizes.PanelHeight);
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

    /// <summary>Numbered pages, centred: hidden when everything fits one page; the current page red, a gap "...".</summary>
    static void ShowPager(Pager? pager, List<PageSlot> slots, int page, int pages, float panel, float panelHeight, bool more = false)
    {
        if (pager is null) return;
        slots.Clear();
        slots.AddRange(DropPages.Slots(page + 1, pages, PageButtons));
        bool back = page > 0 || more; // more: rows of this page are off its top
        if (slots.Count == 0 && back) slots.Add(new(1, false));
        bool shown = slots.Count > 0;
        foreach (var arrow in new[] { pager.Prev, pager.Next })
            if (arrow.Button is { } b) b.Visible = shown;
        if (pager.Prev.Button is { } prev) prev.Enabled = back;
        if (pager.Next.Button is { } next) next.Enabled = page < pages - 1;
        // Only the buttons in use, centred: previous, the pages, next.
        void At(Btn b, int index) => Place(b.Button, DropLayout.PagerLeft(index, slots.Count + 2, panel), panelHeight - DropLayout.PagerFoot,
            DropLayout.PagerEach(panel), DropLayout.PagerHeight, panel, panelHeight);
        At(pager.Prev, 0);
        for (int i = 0; i < slots.Count; i++) At(pager.Pages[i], i + 1);
        At(pager.Next, slots.Count + 1);
        Colour(pager.Prev.Caption, back ? Text : Disabled);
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
            if (name != "pick") _picking = false;
            if (!name.StartsWith("filter_", StringComparison.Ordinal)) _filterArmed = "";
            else _presetsOpen = false;
            // Each click asks and answers anew; only the button that asked keeps what it asked for.
            if (!name.StartsWith("preset_", StringComparison.Ordinal)) _presetArmed = "";
            if (_presetArmed.Length == 0 && _presetWait <= 0) Tell("", TextMuted);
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

    /// <summary>One half of the Preset switch: on is red with white text.</summary>
    void Pick(string name, bool on)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        if (b.Highlight is { } highlight) highlight.Visible = on;
        if (on) Colour(b.Caption, White);
        else if (b.Button?.Enabled is true) Colour(b.Caption, TextMuted);
    }

    void PickSort(string name, DropEditor.SortColumn column)
    {
        if (!_buttons.TryGetValue(name, out var b)) return;
        bool on = _editor.SortedBy == column;
        Colour(b.Caption, on ? Heading : TextMuted);
    }

    void Put(string id, string text, string? colour = null)
    {
        if (!_labels.TryGetValue(id, out var label) || label is null) return;
        SetText(label, text);
        if (colour is not null) label.ForegroundColor = colour;
    }

    static void Show(IUiControl? control, bool on)
    {
        if (control is not null && control.Visible != on) control.Visible = on;
    }

    /// <summary>Sizes a control and puts its top-left corner at (left, top) in its parent: SetPosition itself counts from
    /// where the control would sit centred.</summary>
    static void Place(IUiControl? control, float left, float top, float width, float height, float parentWidth, float parentHeight)
    {
        if (control is null) return;
        control.SetSize(width, height);
        control.SetPosition(left - (parentWidth - width) / 2f, top - (parentHeight - height) / 2f);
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
