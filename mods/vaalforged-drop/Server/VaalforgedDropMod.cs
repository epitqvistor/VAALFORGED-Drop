using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServer.Core.Protocol.Instance;
using GameServer.Modding;
using Vaalytics.Mods.VaalforgedDrop;

/// <summary>
/// Vaalforged Drop: the server decides whether something drops, the shares in settings.json decide what. A boss's
/// currency drops with its own chance per kill.
/// </summary>
public sealed class VaalforgedDropMod : IMod
{
    sealed record MapChoices(double Normal, double Magic, double Rare, double Unique, double Boss, double Chests,
        double Nightmare1, double Nightmare2, double Nightmare3, double Nightmare4);
    sealed record Amounts(double Items, double Rarity, double Gold, double Maps, double Scarabs, double Cards,
        double Currency, double Equipment, double Gems, double Flasks);
    sealed record Choices(bool FreeMode, MapChoices Maps, Amounts Quantity, Dictionary<string, double> Currency,
        Dictionary<string, double> Common, Dictionary<string, double> Tainted,
        Dictionary<string, double> Chisels, Dictionary<string, double> Astrolabes, Dictionary<string, double> Embers,
        Dictionary<string, double> Ichors, Dictionary<string, double> Bosses, Dictionary<string, double> Rarities,
        Dictionary<string, double> Uniques, Dictionary<string, double> UniqueTypes, Dictionary<string, double> UniqueItems,
        Dictionary<string, double> Quality,
        Dictionary<string, double> Scarabs, Dictionary<string, double> ScarabWeights,
        Dictionary<string, double> CardTiers, Dictionary<string, double> CardWeights);

    /// <summary>A group of items, one of which takes the place of whichever of them the server rolled.</summary>
    sealed record Split(IReadOnlyList<(ItemCatalog.BaseType Value, double Weight)> Entries)
    {
        public HashSet<uint> Hashes { get; } = [.. Entries.Select(e => e.Value.Hash)];

        public Item Reroll(Item item, int level, Random rng)
        {
            var pick = DropMath.Pick(Entries, t => MinLevel(t) <= level, rng);
            return pick is null || pick.Hash == item.TypeHash ? item : ItemCatalog.Create(pick) with
            {
                StackSize = (ushort)Math.Clamp((int)item.StackSize, 1, Math.Max(1, (int)pick.MaxStack)),
                ItemLevel = item.ItemLevel,
                Corrupted = item.Corrupted,
            };
        }
    }

    sealed record BossRule(ItemCatalog.BaseType Type, double Chance, HashSet<string> Bosses, bool Exclusive);
    sealed record Factors(DropDataProvider.Snapshot Data, ConcurrentDictionary<int, CurrencyLevel> ByLevel);

    /// <summary>The currency at one level: the factors that make the server pick by the mod's default chances, the ids
    /// it picks among, the currencies set away from their default, each with its default chance per currency drop, and
    /// the currencies the server also drops on its own, each with the chance per currency drop the mod gives it.</summary>
    sealed record CurrencyLevel(Dictionary<string, double> Factors, HashSet<string> Pool,
        List<(ItemCatalog.BaseType Type, double Ratio, double Chance)> Changed, List<(ItemCatalog.BaseType Type, double Chance)> Owned);

    /// <summary>The weight the added currency is registered with: too small to show anywhere the kill's factors do not apply.</summary>
    const double AddedWeight = 1e-6;

    IModContext _mod = null!;
    DropPresets _presets = null!;
    Choices _choices = null!;
    Split _currency = new([]), _currencyDefault = new([]), _embers = new([]), _ichors = new([]);
    Dictionary<string, double> _currencyDefaults = [];
    readonly Dictionary<uint, Split> _ground = [];
    readonly List<BossRule> _bosses = [];
    HashSet<uint> _chestCurrency = [];
    uint _vaalOrb, _scryingOrb;
    /// <summary>Turns the server's own map roll of a kill off in a way that can be undone: whatever other mods multiply
    /// DropRoll.MapRelated by is still there once divided out.</summary>
    const double MapsOff = 1e-9;
    const string NightmareMap = "Metadata/Items/Maps/MapKeyNightmareBoss";

    Amounts _quantity = null!;
    MapChoices _maps = null!;
    double[] _nightmare = [];
    ItemCatalog.BaseType? _nightmareType;
    readonly HashSet<uint> _mapHashes = [];
    Factors? _factors;

    public void Load(IModContext mod)
    {
        _mod = mod;
        var defaults = Defaults().Deserialize<Choices>(Json)!;
        var installed = DropDefaults.Of(JsonNode.Parse(File.ReadAllText(Path.Combine(mod.Folder, "settings.json")))!.AsObject());
        _choices = DropDefaults.Upgrade(JsonSerializer.SerializeToNode(mod.Settings<Choices>(), Json)!.AsObject(), installed, Defaults())
            .Deserialize<Choices>(Json)!;
        // The mod's own loot is what settings.json declares; the player's chances count in free mode only.
        var choices = _choices.FreeMode ? _choices : defaults;
        _quantity = choices.Quantity;
        _maps = choices.Maps;
        _nightmare = [_maps.Nightmare1, _maps.Nightmare2, _maps.Nightmare3, _maps.Nightmare4];
        _nightmareType = Find(NightmareMap);
        var atlas = new AtlasCatalog(Program.Items);
        for (int tier = 1; tier <= 16; tier++)
            if (atlas.KeyOfTier(tier) is uint hash) _mapHashes.Add(hash);
        _currency = Resolve(choices.Currency);
        // The server picks by the defaults; a chance away from its default then changes that currency alone (Correct).
        _currencyDefault = Resolve(defaults.Currency);
        _currencyDefaults = _currencyDefault.Entries.GroupBy(e => e.Value.Id).ToDictionary(g => g.Key, g => g.First().Weight, StringComparer.Ordinal);
        _embers = Resolve(choices.Embers);
        _ichors = Resolve(choices.Ichors);
        LoadItems(choices, defaults);
        LoadCommon(choices.Common);
        _scarabShares = choices.Scarabs;
        (_cardShares, _cardSharesUsual) = (choices.CardTiers, defaults.CardTiers);
        // Shown times 100 and 10000, as the server's weights are small.
        _scarabWanted = Wanted(choices.ScarabWeights, 100);
        (_cardWanted, _cardUsual) = (Wanted(choices.CardWeights, 10000), Wanted(defaults.CardWeights, 10000));
        (_neverScarabs, _neverCards) = (new(_scarabWanted, _scarabShares), new(_cardWanted, _cardShares));
        Split[] ground = [Resolve(choices.Tainted), Resolve(choices.Chisels), Resolve(choices.Astrolabes)];
        foreach (var split in ground)
            foreach (uint hash in split.Hashes) _ground[hash] = split;
        static List<(uint, double)> Weights(Split split) => [.. split.Entries.Select(e => (e.Value.Hash, e.Weight))];
        _neverCurrency = NeverDrops.Currency(Weights(_currency), [.. ground.Append(_embers).Append(_ichors).Select(Weights)]);
        foreach (var (item, bosses, exclusive) in DropSources.Bosses)
            if (choices.Bosses.TryGetValue(item, out double percent) && Find(item) is { } type)
                _bosses.Add(new(type, Math.Clamp(percent, 0, 100) / 100, new(bosses, StringComparer.Ordinal), exclusive));
        foreach (string name in choices.Bosses.Keys.Except(DropSources.Bosses.Select(b => b.Item)))
            mod.Log($"'{name}' is not one of the boss currencies: ignored.");
        _vaalOrb = Find("Vaal Orb")?.Hash ?? 0;
        _scryingOrb = Find(DropSources.ScryingOrb)?.Hash ?? 0;
        // What a container's rolled currency may be; its own Stacked Decks and the like stay.
        _chestCurrency = [.. _currency.Entries.Select(e => e.Value)
            .Where(t => t.Id != DropSources.StackedDeck && !DropSources.AddedCurrency.ContainsKey(t.Id)).Select(t => t.Hash)];
        foreach (var (type, _) in _currency.Entries)
            if (DropSources.AddedCurrency.TryGetValue(type.Id, out int level))
                DropDataProvider.Default.RegisterOverlay(mod.Manifest.Id,
                    new DropPoolEntry(DropPoolCategory.Currency, type.Id, AddedWeight) { MinAreaLevel = level });

        string id = mod.Manifest.Id;
        _presets = new(Path.GetFullPath(Path.Combine("data", "mods", id, "presets")));
        GameEvents.Drops.Add(id, OnKill);
        GameEvents.ChestDrops.Add(id, OnChest);
        GameEvents.GroundItemPreparing.Add(id, OnGround);
        var bridge = new DropBridge(TabState, TabSave, TabMode, TabPreset, ToggleItem, TabFilter, mod.Log);
        GameEvents.Packet(InstanceRulesets.ActionId).Add(id, bridge.HandleAsync);
        GameEvents.Command(id, "vaalforgeddrop", "/vaalforgeddrop (the currency shares Vaalforged Drop uses)", async (player, _) =>
        {
            double total = _currency.Entries.Sum(e => e.Weight);
            var rarest = _currency.Entries.Where(e => e.Weight > 0).OrderBy(e => e.Weight).Take(5)
                .Select(e => $"{e.Value.Name} {e.Weight / total:P4}");
            await Program.PlayerOf(player).Tell($"Vaalforged Drop {mod.Manifest.Version}: {_currency.Entries.Count} currencies, "
                + $"{_ground.Count} league items, {_bosses.Count} boss currencies, {(_choices.FreeMode ? "free mode" : "Vaalforged loot")}. Rarest: {string.Join(", ", rarest)}.");
        });
        mod.Log($"{_currency.Entries.Count} currencies, {_ground.Count} league items, {_bosses.Count} boss currencies.");
    }

    ItemCatalog.BaseType? Find(string name)
    {
        // Two items are called Divine Vessel; the server drops this one.
        if (name == "Divine Vessel") name = PantheonCatalog.CurrencyDivineVesselId;
        if (Program.Items.Find(name) is { Supported: true } type) return type;
        _mod.Log($"'{name}' is not an item the server knows: ignored.");
        return null;
    }

    static int MinLevel(ItemCatalog.BaseType type) =>
        Math.Max(type.DropLevel, DropSources.AddedCurrency.GetValueOrDefault(type.Id));

    Split Resolve(Dictionary<string, double> shares) =>
        new([.. shares.Select(s => (Value: Find(s.Key), Weight: s.Value)).Where(s => s.Value is not null).Select(s => (s.Value!, s.Weight))]);

    // ---- the All The Commands tab ----

    readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly Lock _saving = new();

    static JsonObject Defaults() => DropDefaults.Of(DropDefaults.Declared());

    JsonObject Values() => JsonSerializer.SerializeToNode(_choices, Json)!.AsObject();

    /// <summary>Why the player may not change the chances: it takes /item, as All The Commands' own GM actions do.</summary>
    static string? Refusal(Player player) => Program.Commands(player).Usages.Any(c => c.Name.Equals("item", StringComparison.OrdinalIgnoreCase))
        ? null : "Changing drops needs the /item chat command, which you cannot use on this server.";

    DropState TabState(Player player, DropStateRequest request)
    {
        try
        {
            string? refusal = Refusal(player);
            var (choices, defaults) = (_choices, Defaults());
            var (scarabs, cards, uniques) = (Scarabs(player), Cards(player), Uniques(player));
            var entries = DropSettings.Entries(choices.FreeMode ? Values() : defaults, defaults)
                .Where(e => e.Group != UniqueSorts.Items).Concat(UniqueEntries(choices, uniques)).Select(e => e.Group switch
            {
                DropEditor.ScarabWeights => e with { Pool = scarabs?.TierOfName(e.Key) },
                DropEditor.CardWeights => e with { Pool = cards?.TierOfName(e.Key) },
                _ => e,
            });
            return new(request.Id, true, refusal is null, refusal ?? "", [.. entries], choices.FreeMode);
        }
        catch (Exception ex)
        {
            _mod.Log($"the tab could not be filled: {ex.Message}");
            return new(request.Id, false, false, "The server could not read the drop chances; see its log.", []);
        }
    }

    /// <summary>A row for every unique the server has in the player's league, with its value from the settings or 100.</summary>
    static IEnumerable<DropEntry> UniqueEntries(Choices choices, UniquePool uniques)
    {
        var set = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (choices.FreeMode)
            foreach (var (name, rate) in choices.UniqueItems) set[UniqueCatalog.NameKey(name)] = rate;
        return uniques.Names.Order(StringComparer.OrdinalIgnoreCase).Select(name => (Name: name, Sort: uniques.SortOf(name)!.Value))
            .Select(u => new DropEntry(UniqueSorts.Items, u.Name, u.Name, set.GetValueOrDefault(u.Name, 100), 100, u.Sort.Tier, u.Sort.Type));
    }

    DropState TabMode(Player player, DropModeRequest request)
    {
        try
        {
            if (Refusal(player) is { } refusal) return new(request.Id, false, false, refusal, []);
            lock (_saving)
                if (_choices.FreeMode != request.FreeMode)
                {
                    var saved = _choices with { FreeMode = request.FreeMode };
                    _mod.SaveSettings(saved); // reloads the mod a moment later
                    _choices = saved;
                }
        }
        catch (Exception ex)
        {
            _mod.Log($"changing the mode failed: {ex.Message}");
            return new(request.Id, false, false, "The server could not change the mode; see its log.", []);
        }
        return TabState(player, new(request.Id));
    }

    DropSaveResult TabSave(Player player, DropSaveRequest request)
    {
        try
        {
            if (Refusal(player) is { } refusal) return new(request.Id, false, refusal);
            lock (_saving)
            {
                if (!_choices.FreeMode) return new(request.Id, false, "Turn free mode on first; nothing was saved.");
                var values = Values();
                if (DropSettings.Apply(values, request.Changes, IsUnique(player)) is { } wrong) return new(request.Id, false, wrong);
                var saved = values.Deserialize<Choices>(Json)!;
                _mod.SaveSettings(saved); // reloads the mod a moment later
                _choices = saved;
            }
            return new(request.Id, true, $"Saved {request.Changes.Length} change{(request.Changes.Length == 1 ? "" : "s")}.");
        }
        catch (Exception ex)
        {
            _mod.Log($"saving from the tab failed: {ex.Message}");
            return new(request.Id, false, "The server could not save the changes; see its log.");
        }
    }

    /// <summary>The hotkey: the item under the mouse or on the cursor never drops, or, when it is off, drops again.</summary>
    DropItemAnswer ToggleItem(Player player, DropItemRequest request)
    {
        DropItemAnswer No(string why) => new(request.Id, false, why);
        try
        {
            if (Refusal(player) is { } refusal) return No(refusal);
            var item = ItemOf(player, request);
            // Without the item (a tab the server does not show us) its base is enough, unless it is a unique.
            if ((item is null ? Program.Items.ById(request.Path) : Program.Items.ByHash(item.TypeHash)) is not { } type)
                return No("The server does not know this item.");
            bool unique = item?.Rarity == ItemRarity.Unique;
            if (unique && !item!.Identified) return No("Identify it first.");
            string? name = unique ? Uniques(player).ListedNameOf(item!) : type.Name;
            lock (_saving)
            {
                if (!_choices.FreeMode) return No("Switch Preset to Free in the Vaalforged Drop tab first.");
                var values = Values();
                if (name is null || DropSettings.PlaceOf(values, name, unique) is not var (group, key) || !unique && Find(key)?.Id != type.Id)
                    return No($"{name ?? type.Name} has no drop chance of its own in Vaalforged Drop.");
                var change = DropSettings.Toggled(values, Defaults(), group, key);
                if (DropSettings.ValueOf(values, group, key) == change.Value) return No($"{name} is off by default. Give it a chance in the tab.");
                if (DropSettings.Apply(values, [change], IsUnique(player)) is { } wrong) return No(wrong);
                var saved = values.Deserialize<Choices>(Json)!;
                _mod.SaveSettings(saved); // reloads the mod a moment later
                _choices = saved;
                return new(request.Id, true, change.Value > 0 ? $"{name} drops again, at its default chance." : $"{name} never drops now.", change);
            }
        }
        catch (Exception ex)
        {
            _mod.Log($"the hotkey failed: {ex.Message}");
            return No("The server could not do that; see its log.");
        }
    }

    /// <summary>What a loot filter goes by for a row of the tab.</summary>
    DropFilterAnswer TabFilter(Player player, DropFilterRequest request)
    {
        string group = request.Group ?? "", key = request.Key ?? "";
        DropFilterAnswer Answer(IEnumerable<ItemCatalog.BaseType> types, bool unique, List<string>? others = null) => new(request.Id, group, key,
            [.. types.Select(t => new FilterItem(t.Name, LootFilter.ClassNames.GetValueOrDefault(t.Class, ""), t.DropLevel, t.Width, t.Height, t.MaxStack > 1, unique))],
            [.. others ?? []]);
        try
        {
            // Only what the tab lists is looked up.
            if (group == UniqueSorts.Items)
            {
                // A unique map lies on the base of any tier: a rule for it would be one for every map.
                if (Uniques(player).SortOf(key) is not { } sort || sort.Type == UniqueSorts.Maps) return Answer([], false);
                var (bases, others) = Uniques(player).BasesOf(key);
                return Answer(bases, true, others);
            }
            if (Defaults()[group] is not JsonObject listed || !listed.ContainsKey(key)) return Answer([], false);
            return Answer(DropSettings.PlaceOf(Defaults(), key, false) is not null && Find(key) is { } type ? [type] : [], false);
        }
        catch (Exception ex)
        {
            _mod.Log($"an item could not be looked up for the loot filter: {ex.Message}");
            return Answer([], false);
        }
    }

    /// <summary>The player's item the client means: the one on the cursor, or one in an inventory or an open stash.</summary>
    static Item? ItemOf(Player player, DropItemRequest request)
    {
        var items = Game.ItemsOf(player);
        if (request.Held) return Same(items.Items(PlayerInventories.Cursor).FirstOrDefault()?.Item);
        if (Same(Game.Locate(items, Game.PersonalStashOf(player), request.InventoryId, request.ItemId).Item?.Item) is { } own) return own;
        return player.GuildStashOpen && !player.Character.Ssf
            ? Same(Game.Locate(items, Game.GuildStashOf(player), request.InventoryId, request.ItemId).Item?.Item) : null;

        Item? Same(Item? found) => found is not null && Program.Items.ByHash(found.TypeHash)?.Id == request.Path ? found : null;
    }

    DropPresetAnswer TabPreset(Player player, DropPresetRequest request)
    {
        string name = request.Name ?? "";
        DropPresetAnswer Answer(string? wrong, string done = "", DropChange[]? values = null) =>
            new(request.Id, request.Action, wrong is null, wrong ?? done, name, values is null ? _presets.List() : null, values);
        try
        {
            if (request.Action == PresetAction.List) return Answer(null);
            if (Refusal(player) is { } refusal) return Answer(refusal);
            switch (request.Action)
            {
                case PresetAction.Save:
                    if (!_choices.FreeMode) return Answer("Switch Preset to Free first: a preset holds your own chances.");
                    var values = Values();
                    if (request.Changes is { Length: > 0 } changes && DropSettings.Apply(values, changes, IsUnique(player)) is { } bad) return Answer(bad);
                    name = DropPresets.CleanName(name);
                    var differences = DropSettings.Differences(values, Defaults());
                    return Answer(_presets.Save(name, Program.CharacterName(player), differences, request.Replace),
                        $"Saved {name} ({differences.Length} change{(differences.Length == 1 ? "" : "s")}).");
                case PresetAction.Load:
                    var (held, wrong) = _presets.Load(name);
                    // A message carries 64 KB; over a thousand changes is more.
                    if (wrong is null && JsonSerializer.SerializeToUtf8Bytes(held, Json).Length > 60_000) wrong = "The preset has too many changes to load.";
                    return wrong is null ? Answer(null, "", held) : Answer(wrong);
                case PresetAction.Delete:
                    return Answer(_presets.Delete(name), $"Deleted {name}.");
                default:
                    return Answer("This server's Vaalforged Drop does not know that.");
            }
        }
        catch (Exception ex)
        {
            _mod.Log($"the preset '{name}' failed ({request.Action}): {ex.Message}");
            return new(request.Id, request.Action, false, "The server could not do that; see its log.", name, null);
        }
    }

    // ---- kills ----

    void OnKill(DropRoll roll)
    {
        var weights = roll.Weights;
        roll.Quantity *= _quantity.Items;
        roll.Rarity *= _quantity.Rarity;
        roll.Gold *= _quantity.Gold;
        roll.MapRelated *= _quantity.Maps;
        weights.Scarabs *= _quantity.Scarabs;
        weights.Cards *= _quantity.Cards;
        weights.Currency *= _quantity.Currency;
        weights.Equipment *= _quantity.Equipment;
        weights.Gems *= _quantity.Gems;
        weights.Flasks *= _quantity.Flasks;
        var currency = CurrencyAt(roll.Monster.Level);
        foreach (var (item, factor) in currency.Factors) weights.Items[item] = weights.Item(item) * factor;
        // In a map the mod rolls the kill's map itself (RollMap).
        bool maps = Game.MapRunOf(roll.Player) is { Area.Tier: > 0 };
        if (maps) roll.MapRelated *= MapsOff;
        // Scarabs of a kill's own roll drop in maps only; what other mechanics give has its own pick.
        if (maps && weights.Scarabs > 0 && Scarabs(roll.Player) is { } scarabs
            && scarabs.Roll(weights, roll.Monster.Level, Added(DropPoolCategory.Scarab), Random.Shared) is { } tier)
            roll.AddTransform(drops => LogTier(roll, drops, scarabs, tier, "scarab"));
        // So are cards; in the campaign each area has its own few, which the tiers leave alone.
        if (maps && weights.Cards > 0 && Cards(roll.Player) is { } cards && Added(DropPoolCategory.DivinationCard).ToList() is var addedCards
            && CardsHere(roll.Player, cards, roll.Monster.Level, Game.MapRunOf(roll.Player)!.Area.Tier, addedCards) is var here
            && cards.RollAlone(weights, roll.Monster.Level, here, AddedWeights(DropPoolCategory.DivinationCard), Random.Shared) is { } cardTier)
            roll.AddTransform(drops => LogTier(roll, drops, cards, cardTier, "card"));
        roll.AddTransform(drops => OnKillDrops(roll, drops, maps, currency));
    }

    /// <summary>The global currency at a monster level, for the drop tables as they are now (/reload publishes new ones).</summary>
    CurrencyLevel CurrencyAt(int level)
    {
        var data = DropDataProvider.Default.Current;
        if (_factors is not { } known || !ReferenceEquals(known.Data, data)) _factors = known = new(data, new());
        return known.ByLevel.GetOrAdd(level, l => MakeCurrency(data, l));
    }

    CurrencyLevel MakeCurrency(DropDataProvider.Snapshot data, int level)
    {
        var table = data.CurrencyWeights.Values.Where(r => r is { Enabled: true, Weight: > 0 })
            .ToDictionary(r => r.CurrencyId, r => (r.Weight, r.DropLevel), StringComparer.Ordinal);
        if (table.Count == 0) table = ItemDrops.Currency.ToDictionary(c => c.Id, c => (c.Weight, 1), StringComparer.Ordinal);
        foreach (string added in DropSources.AddedCurrency.Keys) table.TryAdd(added, (AddedWeight, 1));
        Dictionary<string, double> stock = new(StringComparer.Ordinal), defaults = new(StringComparer.Ordinal);
        var listed = _currency.Entries.Where(e => table.TryGetValue(e.Value.Id, out var row) && Math.Max(MinLevel(e.Value), row.DropLevel) <= level).ToList();
        foreach (var (type, share) in listed)
            (stock[type.Id], defaults[type.Id]) = (table[type.Id].Weight, _currencyDefaults.GetValueOrDefault(type.Id, share));
        var factors = DropMath.Factors(stock, defaults);
        // What the server picks a currency drop from at this level, and how much of it each currency is.
        var pool = table.Where(t => t.Value.DropLevel <= level).ToDictionary(t => t.Key, t => t.Value.Weight * factors.GetValueOrDefault(t.Key, 1), StringComparer.Ordinal);
        double total = pool.Values.Sum();
        var changed = listed.Where(e => defaults[e.Value.Id] > 0 && e.Weight != defaults[e.Value.Id] && !DropSources.OwnedCurrency.Contains(e.Value.Id))
            .Select(e => (e.Value, e.Weight / defaults[e.Value.Id], total > 0 ? pool.GetValueOrDefault(e.Value.Id) / total : 0)).ToList();
        var owned = listed.Where(e => DropSources.OwnedCurrency.Contains(e.Value.Id) && defaults[e.Value.Id] > 0)
            .Select(e => (e.Value, total > 0 ? pool.GetValueOrDefault(e.Value.Id) / total * e.Weight / defaults[e.Value.Id] : 0)).ToList();
        return new(factors, [.. pool.Keys], changed, owned);
    }

    /// <summary>Makes each currency set away from its default that much rarer or more common, the others as they are: a
    /// rarer one loses some of its drops, a more common one comes with some of the pool's drops besides.</summary>
    /// <param name="mine">The drops the pick made; another mod's or a league's own stay.</param>
    static void Correct(List<ItemDrops.Drop> drops, Func<ItemDrops.Drop, bool> mine, IReadOnlyCollection<(ItemCatalog.BaseType Type, double Ratio, double Chance)> changed,
        int pool, byte itemLevel, Random rng)
    {
        if (changed.Count == 0) return;
        foreach (var (type, ratio, _) in changed)
            if (ratio < 1) drops.RemoveAll(d => d.Type.Hash == type.Hash && mine(d) && rng.NextDouble() >= ratio);
        foreach (var (type, ratio, chance) in changed)
            if (ratio > 1)
                for (int i = 0; i < pool; i++)
                    for (int n = DropMath.Extra(chance, ratio, rng); n > 0; n--)
                        drops.Add(new(ItemCatalog.Create(type) with { ItemLevel = itemLevel }, type));
    }

    /// <summary>A currency the server also drops on its own, apart from the currency pick (Reflecting Mist, one of its
    /// global rare drops): every one the kill made is taken away, and each currency drop of the pick then comes with
    /// one at the chance the mod gives it, so its chance is the mod's alone.</summary>
    static void Own(List<ItemDrops.Drop> drops, Func<ItemDrops.Drop, bool> mine, CurrencyLevel currency, byte itemLevel, Random rng)
    {
        if (currency.Owned.Count == 0) return;
        foreach (var (type, _) in currency.Owned) drops.RemoveAll(d => d.Type.Hash == type.Hash && mine(d));
        int pool = drops.Count(d => currency.Pool.Contains(d.Type.Id) && mine(d));
        foreach (var (type, chance) in currency.Owned)
            for (int i = 0; i < pool; i++)
                if (rng.NextDouble() < chance) drops.Add(new(ItemCatalog.Create(type) with { ItemLevel = itemLevel }, type));
    }

    void OnKillDrops(DropRoll roll, List<ItemDrops.Drop> drops, bool maps, CurrencyLevel currency)
    {
        string monster = roll.Monster.VarietyId;
        var rng = Random.Shared;
        // What another mod or league adds to the kill on purpose stays as it is.
        bool Mine(ItemDrops.Drop d) => !roll.Made.Any(m => ReferenceEquals(m, d.Item)) && !roll.Stacks.Any(s => s.Item == d.Type.Id || s.Item == d.Type.Name)
            && !roll.Items.Any(n => n == d.Type.Id || n == d.Type.Name);
        Own(drops, Mine, currency, (byte)Math.Clamp(roll.Monster.Level, 1, 100), rng);
        Correct(drops, Mine, currency.Changed, drops.Count(d => currency.Pool.Contains(d.Type.Id) && Mine(d)),
            (byte)Math.Clamp(roll.Monster.Level, 1, 100), rng);
        drops.RemoveAll(d => Never(roll.Player, d.Type));
        OnKillItems(roll, drops, rng);
        ThinCommon(drops, Mine, rng);
        Retier(roll.Player, drops, rng);
        if (maps && !roll.Cancel) RollMap(roll, drops, rng);
        if (monster is DropSources.BlackStar or DropSources.InfiniteHunger)
        {
            var split = monster == DropSources.BlackStar ? _embers : _ichors;
            Reroll(drops, d => split.Hashes.Contains(d.Type.Hash), split, roll.Monster.Level, rng);
        }
        foreach (var rule in _bosses)
        {
            if (!rule.Bosses.Contains(monster))
            {
                if (rule.Exclusive) drops.RemoveAll(d => d.Type.Hash == rule.Type.Hash);
                continue;
            }
            if (roll.Cancel) continue;
            bool dropped = drops.Any(d => d.Type.Hash == rule.Type.Hash);
            if (DropMath.Corrected(dropped, StockChance(monster, rule.Type.Id), rule.Chance, rng) == dropped) continue;
            if (dropped) drops.RemoveAll(d => d.Type.Hash == rule.Type.Hash);
            else drops.Add(new(ItemCatalog.Create(rule.Type) with { ItemLevel = (byte)Math.Clamp(roll.Monster.Level, 1, 100) }, rule.Type));
        }
    }

    /// <summary>The chance the server's own boss tables give the item (ItemDrops.BossDrops: a pool row first, else the boss's item row).</summary>
    static double StockChance(string boss, string item)
    {
        var data = DropDataProvider.Default.Current;
        if (data.Bosses.TryGetValue(boss, out var row) && !row.Enabled) return 0;
        if (data.BossPoolsOrEmpty.TryGetValue(boss, out var pool))
        {
            var rows = pool.Where(r => r.Enabled && r.ItemId == item).ToList();
            if (rows.Count > 0)
                return 1 - rows.Where(r => !r.UberOnly && r.PoolGroup is "independent" or "guaranteed_currency")
                    .Aggregate(1.0, (none, r) => none * (1 - Math.Clamp(r.WeightOrChance, 0, 1)));
        }
        return data.BossItems.TryGetValue((boss, item), out var own) ? Math.Clamp(own.OverrideChance ?? own.Chance ?? 0, 0, 1) : 0;
    }

    // ---- scarab and card tiers ----

    Dictionary<string, double> _scarabShares = [], _cardShares = [], _scarabWanted = [], _cardWanted = [],
        _cardSharesUsual = [], _cardUsual = [];
    readonly Dictionary<(ItemDrops, string), (object Data, DropTiers? Tiers)> _tierTables = [];

    /// <summary>The settings' weights per item name, as world.db's tier table names them, and the scale they are shown at.</summary>
    static Dictionary<string, double> Wanted(Dictionary<string, double> byName, double scale) =>
        byName.ToDictionary(e => e.Key, e => Math.Max(0, e.Value) / scale, StringComparer.Ordinal);

    NeverDrops _neverScarabs = new(new Dictionary<string, double>(), new Dictionary<string, double>()),
        _neverCards = new(new Dictionary<string, double>(), new Dictionary<string, double>());

    HashSet<uint> _neverCurrency = [];

    /// <summary>A currency, scarab or card the settings turn off, for every source: also what a league, an altar or a
    /// strongbox's own modifier gives, which the picks by weight never see.</summary>
    bool Never(Player player, ItemCatalog.BaseType type) => _neverCurrency.Contains(type.Hash) || NeverTiered(player, type);

    bool NeverTiered(Player player, ItemCatalog.BaseType type) =>
        _neverCards.Lists(type.Name) ? _neverCards.Is(type.Name, Cards(player)?.TierOf(type.Id))
        : _neverScarabs.Lists(type.Name) && _neverScarabs.Is(type.Name, Scarabs(player)?.TierOf(type.Id));

    DropTiers? Scarabs(Player player) => Tiers(player, "scarab");
    DropTiers? Cards(Player player) => Tiers(player, "card");

    /// <summary>The tiers of scarabs or cards for the player's league kind, read again when the server's tables change;
    /// null when they cannot be used.</summary>
    DropTiers? Tiers(Player player, string category)
    {
        var (drops, data) = (Game.DropsFor(player), DropDataProvider.Default.Current);
        bool cards = category == "card";
        lock (_poolsLock)
        {
            if (_tierTables.TryGetValue((drops, category), out var known) && ReferenceEquals(known.Data, data)) return known.Tiers;
            DropTiers? tiers = null;
            try
            {
                if (GameData.Store is { } store)
                {
                    var rows = store.LoadRows(cards ? DropTiers.CardTable : DropTiers.ScarabTable, "item_id")
                        .Select(r => (Id: (string)r["item_id"]!, Name: (string)r["name"]!, Tier: (string)r["tier"]!)).ToList();
                    var names = rows.GroupBy(r => r.Name).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);
                    Dictionary<string, double> ById(Dictionary<string, double> byName) => byName.Where(w => names.ContainsKey(w.Key))
                        .ToDictionary(w => names[w.Key], w => w.Value, StringComparer.Ordinal);
                    var active = cards ? ActiveCards(drops, data) : drops.ActiveScarabs
                        .Select(s => (s.Id, s.Name, s.DropLevel, Weight: drops.PublishedCategoryWeight("scarab", s.Id))).Where(s => s.Weight > 0);
                    tiers = new(cards ? DropTiers.CardNames : DropTiers.ScarabNames, active, rows.Select(r => (r.Id, r.Tier, r.Name)),
                        cards ? _cardShares : _scarabShares, id => drops.PublishedCategoryWeight(category, id) > 0,
                        ById(cards ? _cardWanted : _scarabWanted), cards ? _cardSharesUsual : null, cards ? ById(_cardUsual) : null);
                    if (tiers.Errors.Count == 0)
                    {
                        _mod.Log($"{category} tiers: {tiers.Summary}.");
                        if (tiers.NotDropping.Count > 0) _mod.Log($"{tiers.NotDropping.Count} {category}(s) of the tiers do not drop on this server.");
                        if (tiers.Untiered.Count > 0) _mod.Log($"no tier for {string.Join(", ", tiers.Untiered.Take(10))}{(tiers.Untiered.Count > 10 ? $" and {tiers.Untiered.Count - 10} more" : "")}: dropped by the server's own weight.");
                    }
                    else
                    {
                        _mod.Log($"the {category} tiers are wrong, so {category}s drop as without the mod: {string.Join("; ", tiers.Errors.Take(10))}{(tiers.Errors.Count > 10 ? $" and {tiers.Errors.Count - 10} more" : "")}.");
                        tiers = null;
                    }
                }
            }
            catch (Exception ex)
            {
                _mod.Log($"no {category} tiers, so {category}s drop as without the mod ({ex.Message}). The table comes with the next server start.");
            }
            _tierTables[(drops, category)] = (data, tiers);
            return tiers;
        }
    }

    /// <summary>The cards that drop. Many only in some maps or from some bosses: the server keeps to that itself.</summary>
    static IEnumerable<(string Id, string Name, int DropLevel, double Weight)> ActiveCards(ItemDrops drops, DropDataProvider.Snapshot data)
    {
        foreach (var key in data.ItemWeights.Keys)
            if (key.Category == "card" && drops.PublishedCategoryWeight("card", key.ItemId) is > 0 and var weight
                && Program.Items.ById(key.ItemId) is { Supported: true } type)
                yield return (type.Id, type.Name, type.DropLevel, weight);
    }

    readonly Dictionary<(DropTiers, string, int, int), HashSet<string>> _cardsHere = [];

    /// <summary>The cards that drop in this map at this level, as the server itself answers: it keeps many cards to their
    /// own maps. Asked once per map, tier and level.</summary>
    HashSet<string> CardsHere(Player player, DropTiers tiers, int level, int mapTier, IEnumerable<string> others)
    {
        var drops = Game.DropsFor(player);
        var areas = CardAreas(player);
        string area = string.Join('|', areas);
        lock (_poolsLock)
        {
            if (_cardsHere.TryGetValue((tiers, area, mapTier, level), out var known)) return known;
            var rng = new Random(0);
            var here = new HashSet<string>(StringComparer.Ordinal);
            foreach (string from in areas) here.UnionWith(tiers.Here(level, others, weights => drops.Card(rng, level, from, mapTier, weights)?.Type.Id));
            if (_cardsHere.Count > 2000) _cardsHere.Clear();
            return _cardsHere[(tiers, area, mapTier, level)] = here;
        }
    }

    // Newer than the oldest server the mod runs on (0.9.0-beta has it, 0.7.3-beta does not).
    static readonly System.Reflection.PropertyInfo? SecondCardArea = typeof(MapDevice.MapArea).GetProperty("SecondaryDivinationCardArea");

    /// <summary>The maps whose cards drop here: this one, the one a Scrying Orb took them from, or with The Paths Not
    /// Taken two others and not this one.</summary>
    static string[] CardAreas(Player player)
    {
        var run = Game.MapRunOf(player);
        var mods = Game.MapModsOf(player);
        // Without a second area the server picks one of the keystone's two for each kill: both of its picks are asked for.
        var areas = new SortedSet<string>(StringComparer.Ordinal)
        {
            AtlasKeystoneMechanics.ResolveDivinationCardArea(player, run, mods, new Pick(0)),
            AtlasKeystoneMechanics.ResolveDivinationCardArea(player, run, mods, new Pick(1)),
        };
        if (run is not null && SecondCardArea?.GetValue(run.Area) is string { Length: > 0 } second) areas.Add(second);
        return [.. areas];
    }

    /// <summary>A coin that always falls on one side.</summary>
    sealed class Pick(int side) : Random
    {
        public override int Next(int maxValue) => Math.Min(side, maxValue - 1);
    }

    /// <summary>The items of a category other mods added to the pool.</summary>
    static IEnumerable<string> Added(DropPoolCategory category) => DropPoolOverlays.Default.Snapshot.Where(e => e.Entry.Category == category)
        .Select(e => Program.Items.Find(e.Entry.ItemId)?.Id).OfType<string>().Distinct();

    /// <summary><see cref="Added"/> with the weight each has.</summary>
    static List<(string Id, double Weight)> AddedWeights(DropPoolCategory category) => [.. DropPoolOverlays.Default.Snapshot
        .Where(e => e.Entry.Category == category && Program.Items.Find(e.Entry.ItemId) is not null)
        .Select(e => (Program.Items.Find(e.Entry.ItemId)!.Id, e.Entry.Weight))];

    void LogTier(DropRoll roll, List<ItemDrops.Drop> drops, DropTiers tiers, string tier, string what)
    {
        foreach (var drop in drops)
            if (!roll.Made.Any(m => ReferenceEquals(m, drop.Item)) && tiers.TierOf(drop.Type.Id) == tier)
                _mod.Log($"{what}: tier {tier}, {drop.Type.Name}, from a {roll.Monster.Rarity} monster of level {roll.Monster.Level}.");
    }

    // ---- common currency ----

    HashSet<uint> _common = [];
    List<(int From, int To, double Percent)> _stacks = [];
    double _commonKept;

    void LoadCommon(Dictionary<string, double> common)
    {
        double from = common.GetValueOrDefault("Common from a chance of");
        _commonKept = common.GetValueOrDefault("Drops that stay", 100) / 100;
        _stacks = [.. Ranges(common)];
        _common = [.. _currency.Entries.Where(e => e.Weight > 0 && e.Weight >= from).Select(e => e.Value.Hash)];
        foreach (string scroll in new[] { "Scroll of Wisdom", "Portal Scroll" })
            if (Find(scroll) is { } type) _common.Add(type.Hash);
    }

    /// <summary>Keeps some of the common currency's drops, a few of them as stacks. One that is a stack already only stays or goes.</summary>
    void ThinCommon(List<ItemDrops.Drop> drops, Func<ItemDrops.Drop, bool> may, Random rng)
    {
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            if (!_common.Contains(drop.Type.Hash) || !may(drop)) continue;
            if (rng.NextDouble() >= _commonKept) drops.RemoveAt(i);
            else if (drop.Item.StackSize <= 1 && ItemMath.Amount(_stacks, 100, rng) is > 1 and var size)
                drops[i] = drop with { Item = drop.Item with { StackSize = (ushort)Math.Min(size, Math.Max(1, (int)drop.Type.MaxStack)) } };
        }
    }

    static IEnumerable<(int From, int To, double Percent)> Ranges(IEnumerable<KeyValuePair<string, double>> settings) =>
        from s in settings where ItemMath.Range(s.Key) is not null let r = ItemMath.Range(s.Key)!.Value select (r.From, r.To, s.Value);

    // ---- equipment ----

    readonly Dictionary<MonsterRarity, ItemDrops.Chances> _rarities = [];
    List<(int From, int To, double Percent)> _quality = [], _rewardQuality = [];
    double _qualityMonster;
    UniqueChoices _uniques = null!;
    // By league kind: Ruthless has its own uniques. Built when first needed and again when the server's tables change.
    readonly Dictionary<ItemDrops, (object Data, long Revision, UniquePool Pool)> _pools = new(ReferenceEqualityComparer.Instance);
    readonly Lock _poolsLock = new();

    void LoadItems(Choices choices, Choices defaults)
    {
        foreach (var rarity in Enum.GetValues<MonsterRarity>())
        {
            double Chance(string of) => Math.Clamp(choices.Rarities.GetValueOrDefault($"{rarity} monster: {of}"), 0, 100) / 100;
            _rarities[rarity] = new(Chance("unique"), Chance("rare"), Chance("magic"));
        }
        _uniques = new(choices.Uniques, defaults.Uniques, choices.UniqueTypes, choices.UniqueItems);
        _quality = [.. Ranges(choices.Quality.Where(q => !q.Key.Contains(':')))];
        _rewardQuality = [.. Ranges(choices.Quality.Where(q => q.Key.Contains(':')))];
        _qualityMonster = choices.Quality.GetValueOrDefault("Rare monster is a quality monster") / 100;
    }

    /// <summary>Whether a name is one of the uniques the server has for the player.</summary>
    Func<string, bool> IsUnique(Player player) => name => Uniques(player).SortOf(name) is not null;

    UniquePool Uniques(Player player)
    {
        var (drops, data, revision) = (Game.DropsFor(player), DropDataProvider.Default.Current, Game.UniquesFor(player).Revision);
        lock (_poolsLock)
        {
            if (_pools.TryGetValue(drops, out var known) && ReferenceEquals(known.Data, data) && known.Revision == revision) return known.Pool;
            var pool = new UniquePool(Game.UniquesFor(player), drops, Game.ItemsFor(player), _uniques);
            _pools[drops] = (data, revision, pool);
            static string Names(string what, List<string> names) => names.Count == 0 ? ""
                : $"; {what}: {string.Join(", ", names.Take(10))}{(names.Count > 10 ? $" and {names.Count - 10} more" : "")}";
            _mod.Log($"{pool.Count} uniques drop anywhere, {pool.OwnCount} only from a source of their own (they can be turned off or made rarer)"
                + $"{Names("no uniques, ignored", pool.Unknown)}{Names("drop anywhere, new or another mod's", pool.Unlisted)}.");
            return pool;
        }
    }

    /// <summary>Gives a kill's equipment the rarity, unique and quality of the settings. What other mods made or named, boss
    /// uniques and encounter uniques stay.</summary>
    void OnKillItems(DropRoll roll, List<ItemDrops.Drop> drops, Random rng)
    {
        ThinOthers(roll.Player, drops, d => roll.Made.Any(m => ReferenceEquals(m, d.Item)) || Uniques(roll.Player).NameOf(d.Item) is { } n && OwnUnique(roll, n), rng);
        if (!drops.Any(d => KindOf(d.Type) is not null)) return;
        var (player, level) = (roll.Player, roll.Monster.Level);
        bool inMap = Game.MapRunOf(player) is { Area.Tier: > 0 };
        player.Area.Monsters.TryGetValue(roll.Monster.ObjectId, out var monster);
        var loot = Game.LootModifiersOf(player, monster, ServerLevels.AreaLevel(player.Layout.Id) is > 0 and var area ? area : level,
            (roll.Monster.X, roll.Monster.Y));
        double uniques = SystemSettings.Default.DropUniqueChanceMultiplier * SystemSettings.Default.DropMultiplier("unique_rarity") * loot.SafePartyUniqueFactor;
        double factor = Program.LeagueFor(player).Rules.EquipmentRarityMultiplier * roll.Rarity;
        ItemDrops.Chances Rolled(ItemDrops.Chances c) =>
            ItemDrops.WithIncreasedRarity(c with { Unique = c.Unique * uniques }, loot.MonsterIncreasedRarityPct, factor);
        var (stock, wanted) = (Rolled(ItemDrops.RarityChances(roll.Monster.Rarity)), Rolled(_rarities[roll.Monster.Rarity]));
        // Uniques set rarer or turned off leave fewer uniques; the chances of the others stay.
        wanted = wanted with { Unique = wanted.Unique * Uniques(player).Amount(level, inMap) };
        bool reward = roll.Monster.Rarity == MonsterRarity.Rare
            && (monster?.Effects[Stat.DroppedItemsHave1To30Quality] > 0 || rng.NextDouble() < _qualityMonster);
        var mods = Game.MapModsOf(player);
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            if (roll.Made.Any(m => ReferenceEquals(m, drop.Item)) || KindOf(drop.Type) is not { } kind) continue;
            if (Rerarity(player, roll, drop, kind, stock, wanted, inMap, rng) is not { } made) { drops.RemoveAt(i); continue; }
            drop = made;
            // Map modifiers that promise 20% quality keep it.
            bool promised = drop.Item.Quality == 20 && mods is not null
                && (mods.Get(Stat.MapFlasksDropWithMaxQualityChancePct) > 0 && kind == ItemMath.Kind.Flask
                    || mods.Get(Stat.MapWeaponsDrop20PctQualityPctChance) > 0 && drop.Type.Components.Contains("Weapon"));
            drops[i] = promised ? drop : WithQuality(drop, reward, rng);
        }
    }

    /// <summary>The uniques of what is not equipment here (tinctures): the server's own roll gives them, and those set rarer
    /// or turned off go from it. A magic one takes their place.</summary>
    void ThinOthers(Player player, List<ItemDrops.Drop> drops, Func<ItemDrops.Drop, bool> keep, Random rng)
    {
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            if (KindOf(drops[i].Type) is not null || drops[i].Item.Corrupted || Uniques(player).NameOf(drops[i].Item) is not { } name
                || keep(drops[i]) || rng.NextDouble() < Uniques(player).RateOf(name)) continue;
            if (Remade(player, drops[i], 1, rng) is { } other) drops[i] = other;
            else drops.RemoveAt(i);
        }
    }

    /// <summary>The drop with its new rarity; null when it is a unique no more and its base has nothing else to be.</summary>
    ItemDrops.Drop? Rerarity(Player player, DropRoll roll, ItemDrops.Drop drop, ItemMath.Kind kind, ItemDrops.Chances stock,
        ItemDrops.Chances wanted, bool inMap, Random rng)
    {
        var item = drop.Item;
        if (item.Corrupted || item.Mirrored || item.Vestigial || item.Synthesised || item.FracturedCount > 0) return drop;
        string? unique = Uniques(player).NameOf(item);
        if (item.Rarity == ItemRarity.Unique && (unique is null || OwnUnique(roll, unique))) return drop;
        int was = 3 - (int)item.Rarity;
        int now = ItemMath.Correct(was, ItemMath.Stock(stock.Unique, stock.Rare, stock.Magic, kind),
            ItemMath.Wanted(wanted.Unique, wanted.Rare, wanted.Magic, kind), rng);
        if (now == 0)
        {
            if (Uniques(player).Roll(roll.Monster.Level, item.ItemLevel, inMap, rng) is { } rolled) return rolled;
            if (was == 0) return drop;
            now = kind == ItemMath.Kind.Flask ? 2 : 1;
        }
        return now == was ? drop : Remade(player, drop, 3 - now, rng);
    }

    /// <summary>A new item of the drop's base, of another rarity (0 normal to 2 rare). Null for a unique whose base only
    /// uniques have.</summary>
    static ItemDrops.Drop? Remade(Player player, ItemDrops.Drop drop, int rarity, Random rng)
    {
        var item = drop.Item;
        if (item.Rarity == ItemRarity.Unique && !UniquePool.DropsPlain(drop.Type)) return null;
        var plain = ItemCatalog.Create(drop.Type, item.Sockets, item.Links, rng) with
        {
            ItemLevel = item.ItemLevel, Quality = item.Quality, Influences = item.Influences,
        };
        return drop with { Item = rarity == 0 ? plain : Game.RollsFor(player).Roll(plain, rarity == 2 ? ItemRarity.Rare : ItemRarity.Magic, rng) with { Identified = false } };
    }

    /// <summary>Whether the boss's own table or another mod drops this unique.</summary>
    static bool OwnUnique(DropRoll roll, string name)
    {
        var data = DropDataProvider.Default.Current;
        bool Is(string id) => UniqueCatalog.NameKey(id).Equals(name, StringComparison.OrdinalIgnoreCase);
        return roll.Items.Any(i => UniqueCatalog.NameKey(i).StartsWith(name, StringComparison.OrdinalIgnoreCase))
            || data.BossPoolsOrEmpty.TryGetValue(roll.Monster.VarietyId, out var pool) && pool.Any(r => Is(r.ItemId))
            || roll.Monster.Rarity == MonsterRarity.Unique && data.BossItems.Keys.Any(k => k.BossId == roll.Monster.VarietyId && Is(k.ItemId));
    }

    static ItemMath.Kind? KindOf(ItemCatalog.BaseType type) =>
        ItemDrops.EquipmentClasses.Contains(type.Class) && type.Class is not ("Jewel" or "AbyssJewel") ? ItemMath.Kind.Equipment
        : type.Class is "Jewel" or "AbyssJewel" ? ItemMath.Kind.Jewel
        : type.Class is "LifeFlask" or "ManaFlask" or "HybridFlask" or "UtilityFlask" or "UtilityFlaskCritical" ? ItemMath.Kind.Flask : null;

    /// <summary>The quality of the settings in place of the server's, for what can have one; more than 20% is something special already.</summary>
    ItemDrops.Drop WithQuality(ItemDrops.Drop drop, bool reward, Random rng)
    {
        if (!drop.Type.Components.Contains("Quality") || drop.Type.Class is "Quiver" or "Jewel" or "AbyssJewel"
            || drop.Item.Quality > 20 || drop.Item.Corrupted || drop.Item.Mirrored) return drop;
        int quality = reward ? ItemMath.Amount(_rewardQuality, 0, rng) : ItemMath.Amount(_quality, 100, rng);
        return quality == drop.Item.Quality ? drop : drop with { Item = drop.Item with { Quality = (byte)quality } };
    }

    /// <summary>The most uniques a container gives for one of its own.</summary>
    const double MostUniques = 5;

    /// <summary>A container's uniques and quality; how rare its items are is its own.</summary>
    void OnChestItems(Player player, List<ItemDrops.Drop> drops, bool strongbox, Random rng)
    {
        int level = Math.Clamp(ServerLevels.AreaLevel(player.Layout.Id), 1, 100);
        ThinOthers(player, drops, _ => false, rng);
        var pool = Uniques(player);
        bool inMap = level >= 68;
        double amount = pool.Amount(level, inMap);
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            if (KindOf(drops[i].Type) is not { } kind) continue;
            if (pool.NameOf(drops[i].Item) is not null && !drops[i].Item.Corrupted)
            {
                var old = drops[i];
                if (amount < 1 && rng.NextDouble() >= amount)
                {
                    // One unique fewer: a rare of its base in its place.
                    if (Remade(player, old, kind == ItemMath.Kind.Flask ? 1 : 2, rng) is not { } other) { drops.RemoveAt(i); continue; }
                    drops[i] = other;
                }
                else if (pool.Roll(level, old.Item.ItemLevel, inMap, rng) is { } unique) drops[i] = unique;
                // Set more common than usual: some come besides, a few at most.
                for (int more = DropMath.Extra(1, Math.Min(amount, MostUniques), rng); more > 0; more--)
                    if (pool.Roll(level, old.Item.ItemLevel, inMap, rng) is { } besides) drops.Add(WithQuality(besides, reward: false, rng));
            }
            // A strongbox's 20% may be its modifier's.
            if (!strongbox || drops[i].Item.Quality < 20) drops[i] = WithQuality(drops[i], reward: false, rng);
        }
    }

    // ---- maps ----

    /// <summary>The kill's own map. The server's roll is asked whether there is one, with the chance scaled to the wanted
    /// one (so the map's quantity and the like still count); gold it pays in place of a low map counts as a map.</summary>
    void RollMap(DropRoll roll, List<ItemDrops.Drop> drops, Random rng)
    {
        var (player, monster) = (roll.Player, roll.Monster);
        double wanted = monster.Rarity switch
        {
            MonsterRarity.Normal => _maps.Normal,
            MonsterRarity.Magic => _maps.Magic,
            MonsterRarity.Rare => _maps.Rare,
            _ => AtlasKeystoneMechanics.IsMapBoss(player, monster) ? _maps.Boss : _maps.Unique,
        };
        double stock = MapRules.StockChance(monster.Rarity) * SystemSettings.Default.DropMultiplier("maps");
        if (stock <= 0 || Game.MapRunOf(player) is not { } run) return;
        if (Game.RollMapDropForKill(player, monster.Level, monster.Rarity, run.Area.Tier, rng,
                roll.MapRelated / MapsOff * wanted / stock) is not { } rolled) return;
        var map = rolled.Type.Class == ItemDrops.GoldClass || Ordinary(rolled)
            ? MakeMap(player, run, monster.Level, monster.Rarity, rng) : rolled;
        if (map is null) return;
        drops.Add(map);
        if (Game.MapModsOf(player)?.Get(Stat.MapDroppedMapsAreDuplicatedChancePermillage) is int twice and > 0 && rng.Next(1000) < twice)
            drops.Add(map);
    }

    /// <summary>Gives the maps the server dropped inside a map a tier from the table.</summary>
    void Retier(Player player, List<ItemDrops.Drop> drops, Random rng)
    {
        if (Game.MapRunOf(player) is not { Area.Tier: > 0 } run) return;
        int level = ServerLevels.AreaLevel(player.Layout.Id);
        for (int i = 0; i < drops.Count; i++)
            if (Ordinary(drops[i]) && MakeMap(player, run, level, MonsterRarity.Normal, rng) is { } map)
                drops[i] = map;
    }

    /// <summary>An ordinary tier 1 to 16 map, or a Nightmare map the server made of one: not a unique or special map.</summary>
    bool Ordinary(ItemDrops.Drop drop) => drop.Item.Rarity != ItemRarity.Unique
        && (_mapHashes.Contains(drop.Type.Hash) || drop.Type.Hash == _nightmareType?.Hash);

    ItemDrops.Drop? MakeMap(Player player, MapDevice.Run run, int level, MonsterRarity rarity, Random rng)
    {
        var mods = Game.MapModsOf(player);
        int tier = MapRules.PickTier(run.Area.Tier, rng);
        // "Maps found are 1 tier higher" chances of the Atlas and scarabs count on top of the table.
        int upgrade = mods?.Get(Stat.MapTierBonusPermillage) ?? 0;
        if (upgrade > 0) tier = Math.Min(16, tier + upgrade / 1000 + (rng.Next(1000) < upgrade % 1000 ? 1 : 0));
        // Not inside Nightmare maps, and only on the Atlas.
        if (tier == 16 && run.Atlas && (mods?.Get(Stat.MapIsUberMap) ?? 0) == 0 && _nightmareType is { } type && player.Instance is { } instance)
        {
            var state = Game.LootStateOf(instance);
            int voidstones = System.Numerics.BitOperations.PopCount((uint)Game.SocketedVoidstoneMask(player));
            if (rng.NextDouble() < MapRules.NightmareChance(_nightmare, voidstones, state.NightmareMapsDropped))
            {
                Interlocked.Increment(ref state.NightmareMapsDropped);
                var item = ItemCatalog.Create(type) with { ItemLevel = (byte)Math.Clamp(Math.Max(84, level + ItemDrops.ItemLevelBonus(rarity)), 1, 100) };
                return new(Game.RollsFor(player).Roll(item, ItemRarity.Rare, rng) with { Identified = false }, type);
            }
        }
        return Game.DropsFor(player).MapAtTier(tier, level, rarity, rng, mods?.Get(Stat.MapDroppedMapsRarityPlusPct) ?? 0,
            (mods?.Get(Stat.MapDroppedMapsAreCorruptedWith8Mods) ?? 0) > 0);
    }

    // ---- chests and the ground ----

    // A container rolls its currency from the server's own weights (a mod's weights reach kills only): pick it again.
    void OnChest(Player player, string kind, string id, List<ItemDrops.Drop> drops)
    {
        bool strongbox = kind != "chest";
        drops.RemoveAll(d => NeverTiered(player, d.Type));
        OnChestContents(player, strongbox, id, drops);
        // Last: the currency is picked again above, by the defaults.
        drops.RemoveAll(d => _neverCurrency.Contains(d.Type.Hash));
    }

    void OnChestContents(Player player, bool strongbox, string id, List<ItemDrops.Drop> drops)
    {
        var contents = strongbox ? StrongboxCatalog.Find(id)?.Kind : null;
        // A Cartographer's Strongbox is about its maps.
        if (contents != StrongboxCatalog.Contents.Map) ThinMaps(drops, _maps.Chests, Random.Shared);
        Retier(player, drops, Random.Shared);
        OnChestItems(player, drops, strongbox, Random.Shared);
        // Armourer's, Blacksmith's and Artisan's boxes hold quality currency only.
        if (contents == StrongboxCatalog.Contents.QualityCurrency) return;
        // A strongbox's Vaal Orb may be the Atlas passive's, which promises that one.
        int level = ServerLevels.AreaLevel(player.Layout.Id);
        bool Rolled(ItemDrops.Drop d) => _chestCurrency.Contains(d.Type.Hash) && !(strongbox && d.Type.Hash == _vaalOrb);
        // Picked again by the defaults; a chance away from its default then changes that currency alone.
        int rolled = drops.Count(Rolled);
        Reroll(drops, Rolled, _currencyDefault, level, Random.Shared);
        var at = _currencyDefault.Entries.Where(e => MinLevel(e.Value) <= level).ToList();
        double total = at.Sum(e => e.Weight);
        var changed = _currency.Entries.Where(e => MinLevel(e.Value) <= level && _currencyDefaults.GetValueOrDefault(e.Value.Id) is > 0 and var stock && e.Weight != stock)
            .Select(e => (e.Value, e.Weight / _currencyDefaults[e.Value.Id], total > 0 ? _currencyDefaults[e.Value.Id] / total : 0)).ToList();
        Correct(drops, Rolled, changed, rolled, (byte)Math.Clamp(level, 1, 100), Random.Shared);
        // A strongbox is opened for what is in it.
        if (!strongbox) ThinCommon(drops, _ => true, Random.Shared);
    }

    /// <summary>Keeps each ordinary tier 1 to 16 map with this chance; unique, Nightmare and other special maps always stay.</summary>
    void ThinMaps(List<ItemDrops.Drop> drops, double keep, Random rng)
    {
        if (keep < 1) drops.RemoveAll(d => _mapHashes.Contains(d.Type.Hash) && d.Item.Rarity != ItemRarity.Unique && rng.NextDouble() >= keep);
    }

    static void Reroll(List<ItemDrops.Drop> drops, Func<ItemDrops.Drop, bool> which, Split split, int level, Random rng)
    {
        for (int i = 0; i < drops.Count; i++)
            if (which(drops[i]))
            {
                var item = split.Reroll(drops[i].Item, level, rng);
                if (Program.Items.ByHash(item.TypeHash) is { } type) drops[i] = new(item, type);
            }
    }

    const string StakeArena = "UltimatumArenaEndgame";

    Item OnGround(Player player, Item item)
    {
        // The last word on a unique turned off, wherever it comes from: a boss's own table, a league encounter, another mod.
        // Kills and containers have already left those out. One with a source of its own set rarer is thinned here.
        if (item.Rarity == ItemRarity.Unique && Uniques(player).Kept(item) is < 1 and var kept && Random.Shared.NextDouble() >= kept)
            return Instead(player, item);
        // So for a currency, scarab or card turned off, as a league's reward: what lies there has to be something. Not in the arena of an
        // Inscribed Ultimatum, which gives back the cards the player staked.
        if (player.Layout.Id != StakeArena && Program.Items.ByHash(item.TypeHash) is { } type && Never(player, type) && Find("Scroll of Wisdom") is { } scroll)
        {
            _mod.Log($"{type.Name} is left out by the settings; a Scroll of Wisdom lies there instead.");
            return ItemCatalog.Create(scroll);
        }
        if (_ground.TryGetValue(item.TypeHash, out var split))
            return split.Reroll(item, ServerLevels.AreaLevel(player.Layout.Id), Random.Shared);
        // A Scrying Orb is made for the area it dropped in; without one it cannot be used.
        return item.TypeHash == _scryingOrb && item.ScryingAreaHash is null ? item with { ScryingAreaHash = player.Layout.Hash } : item;
    }

    /// <summary>What lies on the ground in place of a unique left out: a rare of its base. Where only uniques have that base,
    /// another unique the settings allow for one that drops anywhere, and a Scroll of Wisdom for one with a source of its own
    /// (a map, a boss's jewel). Nothing at all: the item stays, and the log says so.</summary>
    Item Instead(Player player, Item item)
    {
        var pool = Uniques(player);
        string name = pool.ListedNameOf(item) ?? "a unique";
        if (Program.Items.ByHash(item.TypeHash) is not { } type) return item;
        var rng = Random.Shared;
        var instead = KindOf(type) is { } kind && UniquePool.DropsPlain(type)
                ? Remade(player, new(item, type), kind == ItemMath.Kind.Flask ? 1 : 2, rng)?.Item
            : pool.NameOf(item) is not null
                ? pool.Roll(Math.Clamp(ServerLevels.AreaLevel(player.Layout.Id), 1, 100), item.ItemLevel,
                    Game.MapRunOf(player) is { Area.Tier: > 0 }, rng)?.Item
            : Find("Scroll of Wisdom") is { } scroll ? ItemCatalog.Create(scroll) : null;
        _mod.Log(instead is null ? $"unique: {name} is left out by the settings but nothing else could take its place; it stays."
            : $"unique: {name} is left out by the settings; a {(instead.Rarity == ItemRarity.Unique ? "unique they allow"
                : instead.TypeHash == item.TypeHash ? instead.Rarity.ToString().ToLowerInvariant() + " of its base" : "Scroll of Wisdom")} lies there instead.");
        return instead ?? item;
    }
}
