using LocalExile.Client.Sdk.Engine;

namespace Vaalytics.Mods.VaalforgedDrop.Client;

/// <summary>The "Player presets" window: save the chances under a name, load or delete what others and you saved.
/// Everything that loses something asks first, with a second click on the same button.</summary>
internal sealed partial class DropTab
{
    sealed record PresetRow(IUiControl? Root, ILabel? Name, ILabel? Author, ILabel? Changes, Btn Load, Btn Delete);

    readonly List<PresetRow> _presetRows = [];
    readonly List<PageSlot> _presetSlots = [];
    Pager? _presetPager;
    IUiControl? _presetWindow;
    ITextBox? _presetName;
    PresetInfo[] _presets = [];
    bool _presetsOpen;
    int _presetPage, _presetId;
    /// <summary>Seconds left for the server's answer; 0 when none is awaited.</summary>
    float _presetWait;
    /// <summary>What the next click on the same button confirms ("delete:Hard mode").</summary>
    string _presetArmed = "", _presetMessage = "", _presetMessageColour = TextMuted;

    void BuildPresets(IUiWindow l)
    {
        _presetWindow = l.Find<IUiControl>("presets_popup");
        _labels["preset_message"] = l.Find<ILabel>("preset_message");
        _presetName = l.Find<ITextBox>("preset_name");
        if (_presetName is not null) _presetName.MaxLength = DropPresets.MaxName;
        for (int i = 0; l.Find<IUiControl>($"preset_{i}_row") is { } root; i++)
        {
            int row = i;
            _presetRows.Add(new(root, l.Find<ILabel>($"preset_{i}_name"), l.Find<ILabel>($"preset_{i}_author"), l.Find<ILabel>($"preset_{i}_changes"),
                Wire($"preset_{i}_load", () => LoadPreset(row)), Wire($"preset_{i}_delete", () => DeletePreset(row))));
        }
        _buttons["presets"] = Wire("presets", () =>
        {
            if (_presetsOpen) { _presetsOpen = false; return; }
            OpenPresets();
        });
        _buttons["presets_close"] = Wire("presets_close", () => _presetsOpen = false);
        _buttons["preset_save"] = Wire("preset_save", SavePreset, White);
        _presetPager = WirePager("presets_page", _presetSlots, p => _presetPage = p, by => _presetPage += by);
    }

    void ClosedPresets()
    {
        _presetWindow = null;
        _presetName = null;
        _presetPager = null;
        _presetRows.Clear();
        (_presetsOpen, _presetArmed, _presetWait) = (false, "", 0f);
    }

    void OpenPresets()
    {
        (_presetsOpen, _presetPage, _presetArmed) = (true, 0, "");
        Tell("Asking the server for the presets...", TextMuted);
        AskPresets(PresetAction.List);
    }

    void Tell(string text, string colour) => (_presetMessage, _presetMessageColour) = (text, colour);

    void AskPresets(string action, string name = "", DropChange[]? changes = null, bool replace = false)
    {
        _presetWait = AnswerSeconds;
        context.Net.Send(new DropPresetRequest(_presetId = ++_id, action, name, changes, replace), nameof(DropPresetRequest));
    }

    /// <summary>True on the second click in a row; the first one says what the second will do.</summary>
    bool Confirmed(string what, string warning)
    {
        if (_presetArmed == what) { _presetArmed = ""; return true; }
        _presetArmed = what;
        Tell(warning, Changed);
        return false;
    }

    void SavePreset()
    {
        if (_presetWait > 0) return;
        if (_presetName is null || _text is null)
        {
            Tell("Typing a name needs All The Commands 2.5 or later.", Error);
            return;
        }
        string name = DropPresets.CleanName(_text.Value.Read(_presetName));
        if (name.Length == 0)
        {
            Tell("Type a name for the preset first.", Error);
            return;
        }
        bool there = _presets.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (there && !Confirmed("save:" + name, $"{name} is there already. Press Replace to write over it.")) return;
        _presetArmed = "";
        Tell("Saving...", TextMuted);
        AskPresets(PresetAction.Save, name, _editor.Changes(), there);
    }

    PresetInfo? PresetAt(int row) => _presets.ElementAtOrDefault(_presetPage * Math.Max(1, _presetRows.Count) + row);

    void LoadPreset(int row)
    {
        if (_presetWait > 0 || PresetAt(row) is not { } preset) return;
        int n = _editor.PendingCount;
        if (n > 0 && !Confirmed("load:" + preset.Name, $"This replaces your {n} unsaved change{(n == 1 ? "" : "s")}. Press Load again.")) return;
        _presetArmed = "";
        Tell("Loading...", TextMuted);
        AskPresets(PresetAction.Load, preset.Name);
    }

    void DeletePreset(int row)
    {
        if (_presetWait > 0 || PresetAt(row) is not { } preset) return;
        if (!Confirmed("delete:" + preset.Name, $"This deletes the file of {Plain(preset.Name)}. Press Sure? to do it.")) return;
        Tell("Deleting...", TextMuted);
        AskPresets(PresetAction.Delete, preset.Name);
    }

    public void OnPreset(DropPresetAnswer answer)
    {
        if (answer.Id != _presetId || _presetWait <= 0) return;
        _presetWait = 0;
        if (answer.Presets is { } presets) _presets = presets;
        if (!answer.Success) Tell(answer.Message, Error);
        else if (answer.Action == PresetAction.Load)
        {
            // The switch, or who may edit, can have changed while the server read the file.
            if (!_free || !_canEdit || _saving is not null) Tell("Switch Preset to Free first, then load it again.", Changed);
            else
            {
                var (_, unknown) = _editor.UsePreset(answer.Values ?? []);
                _presetsOpen = false;
                if (_presetName is not null) _text?.Write(_presetName, DropPresets.CleanName(answer.Name));
                Say($"{Plain(answer.Name)} is in the table. Save changes puts it on the server, Undo drops it."
                    + (unknown > 0 ? $" {unknown} of its chances are not in this version." : ""), Changed);
            }
        }
        else Tell(answer.Message, Success);
        Refresh();
    }

    /// <summary>Counts down to the server's answer, and says so when none came.</summary>
    void PresetFrame(float deltaSeconds)
    {
        if (_presetWait <= 0 || (_presetWait -= deltaSeconds) > 0) return;
        _presetWait = 0;
        Tell("The server did not answer. Does it have Vaalforged Drop 0.17.0 or later?", Error);
        Refresh();
    }

    void ShowPresets()
    {
        Show(_presetWindow, _presetsOpen);
        if (!_presetsOpen) return;
        bool idle = _presetWait <= 0, unlocked = _canEdit && _free && _saving is null && !_loading && _editor.Loaded;
        string message = _presetMessage, colour = _presetMessageColour;
        if (message.Length == 0)
            (message, colour) = !unlocked ? ("Switch Preset to Free to save or load your own loot.", Changed)
                : _presets.Length == 0 ? ("No presets yet: type a name and press Save.", TextMuted)
                : ("To share one, send its file from data/mods/vaalforged-drop/presets.", TextMuted);
        Put("preset_message", DropText.Fit(message, _sizes.PresetsWidth - 2 * DropLayout.Inset, "SmallNormal"), colour);
        Enable("preset_save", idle && unlocked);
        if (_buttons.TryGetValue("preset_save", out var save)) SetText(save.Caption, _presetArmed.StartsWith("save:", StringComparison.Ordinal) ? "Replace" : "Save");

        int each = Math.Max(1, _presetRows.Count), pages = Math.Max(1, (_presets.Length + each - 1) / each);
        _presetPage = Math.Clamp(_presetPage, 0, pages - 1);
        var (nameWidth, authorWidth, changesWidth) = _sizes.PresetColumns;
        bool big = _sizes.PresetsWidth > 1000f;
        string nameFont = big ? "NormalSC" : "SmallNormalSC", font = big ? "SmallNormalSC" : "SmallNormal";
        for (int i = 0; i < _presetRows.Count; i++)
        {
            var (row, preset) = (_presetRows[i], PresetAt(i));
            Show(row.Root, preset is not null);
            if (preset is null) continue;
            SetText(row.Name, DropText.Fit(Plain(preset.Name), nameWidth - 16f, nameFont));
            SetText(row.Author, DropText.Fit(preset.Author.Length > 0 ? "by " + Plain(preset.Author) : "", authorWidth - 8f, font));
            SetText(row.Changes, preset.Error is not null ? "broken" : DropText.Fit($"{preset.Changes} change{(preset.Changes == 1 ? "" : "s")}", changesWidth - 8f, font));
            Colour(row.Changes, preset.Error is not null ? Error : TextMuted);
            SetEnabled(row.Load, idle && unlocked);
            SetEnabled(row.Delete, idle && _canEdit);
            SetText(row.Delete.Caption, _presetArmed == "delete:" + preset.Name ? "Sure?" : "Delete");
        }
        ShowPager(_presetPager, _presetSlots, _presetPage, pages, _sizes.PresetsWidth, _sizes.PresetsHeight);
    }

    static void SetEnabled(Btn b, bool on)
    {
        if (b.Button is { } button) button.Enabled = on;
        Colour(b.Caption, on ? b.Colour : Disabled);
    }

    /// <summary>A name from a file someone made, without what the game's labels read as markup.</summary>
    static string Plain(string name) => string.Concat(name.Where(c => c is not ('<' or '>' or '{' or '}') && !char.IsControl(c)));
}
