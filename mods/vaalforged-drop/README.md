# Vaalforged Drop

Sets which currency, equipment rarity, uniques and quality drop and how often, from editable percentages.

Author: Vaalytics · Works with LocalExile 0.7.3-beta to 0.9.1-beta · The client extension is needed for the in-game tab only

## What it does

The server still decides *whether* something drops. The shares decide *what* it is:

| Setting | Applies to |
|---|---|
| `currency` | Orbs from monsters, chests and strongboxes. Each chance counts against the others at their defaults, so changing one (or setting it to never drop) changes that currency alone. Scrolls and the amount of currency stay as they are; area level limits still apply. Includes Scrying Orb (area level 78+), Divine Vessel, Reflecting Mist, Crystallised Rancour and Broken Mirror of Kalandra (68+), Stacked Deck and Hinekora's Lock; the server's own sources of those remain, but for Reflecting Mist, whose global drop from monsters the mod replaces with its own chance. Currency dearer than a Divine Orb is rarer the dearer it is (poe.ninja prices, between Divine Orb and Mirror of Kalandra). |
| `common` | Keeps the commonest orbs (those with a chance of 2.5% or more) and scrolls from covering the ground: 20% of their drops from monsters and chests stay, a quarter of those as 2 to 5, a tenth as 6 to 10 and a twentieth as 11 to 20. Strongboxes keep all. |
| `tainted` | Tainted currency (Beyond). Volatile Vaal Orbs are left alone. |
| `chisels` | Maven's Chisels. |
| `astrolabes` | The seven listed Astrolabes. |
| `embers`, `ichors` | What The Black Star and The Infinite Hunger drop. |
| `maps` | Inside maps: the chance of a map per kill (normal 0.2%, magic 0.6%, rare 1.4%, unique 4%, map boss 16%, scaled by the area's item quantity), and the chance a tier 16 map drops as a Nightmare map (0.4/1.6/3.6/6.4% at 1 to 4 Voidstones, halved for each one the area already dropped). Tiers come from a fixed table per map tier. Chests and strongboxes keep 50% of their maps, Cartographer's Strongboxes all. Campaign maps and unique maps stay as they are. |
| `quantity` | How much monsters drop (1 is normal, up to 10): all items, rarity, gold, maps, scarabs, cards, and how currency, equipment, gems and flasks weigh against each other. |
| `rarities` | Chance that equipment a monster drops is unique, rare or magic, by the monster's rarity, before increased item rarity. Containers keep their own. Nothing guaranteed, made by another mod or from a boss's own table changes. |
| `uniques` | How many of the usual unique drops are of each tier, T0 (Mageblood, Headhunter) to T5. The tiers are the server's own; of its T0 and T1, 34 uniques are in those tiers here and the rest count as T2. A tier with nothing for the area level gives way to the next more common one. |
| `uniqueTypes` | How often each type of unique drops (Belts, Rings, Jewels...), in percent of the usual: 100 is normal, 0 never. *All uniques* counts for every one of them. Uniques with a source of their own (below) go by a 0 here alone. |
| `uniqueItems` | The same for each single unique, on top of its tier and its type. The file lists 675; every other unique the server knows can be set by its name too, in the tab or here. |
| `quality` | Quality of dropped weapons, armour and flasks (not jewellery, jewels, quivers, gems or maps). "Quality monster" chances are for rare monsters whose items have 1 to 30% quality; the game data gives none of them that, so *Rare monster is a quality monster* sets how many are (0 by default). |
| `cardTiers` | Which tier it is when a monster in a map drops a divination card: T0 (the chase cards, from about 5 divine) to T5 (below 1 chaos). The defaults are the tiers' shares of the card weights, so a card's chance is its weight against all cards. Changing one changes that tier alone. A tier with no card in that map takes no part. In the campaign the server's own pick stays. |
| `cardWeights` | How likely each card is, times 10000 (each stands alone: one turned off or raised leaves the others as they are): its share of 3.18 to 3.29 Stacked Deck openings; boss cards, which decks never give, from their price; five cards disabled in the game at 0; T0 and T1 ordered by price, so a dearer chase card is never more common; and no card rarer than the median card of a more valuable tier. In the tab they are under Cards, by tier. |
| `scarabWeights` | How likely each scarab is within its tier: the server's own weights times 100 by default. In the tab they are under Scarabs, by type. |
| `scarabs` | Which tier it is when a monster drops a scarab in a map: Common 65%, Uncommon 25%, Rare 8.5%, Mythic 1.4%, Extreme 0.1%. Several scarabs of one kill share the tier. Within a tier the server's own weights, drop levels and Atlas stats decide. Strongboxes, league mechanics, vendors and map stats that add scarabs keep their own pick, but never one set to 0, and scarabs of other mods their chance. |
| `bosses` | Chance in percent per kill, replacing the server's own chance for that boss. |

A **currency, card or scarab** set to 0 (a card or scarab also with its tier; tainted currency, chisels, Astrolabes, Embers and Ichors when
the whole group is at 0) drops from no kill and no container, whatever adds it, Eldritch altars included. One a league
mechanic drops on the ground by itself becomes a Scroll of Wisdom (not cards staked in an Inscribed Ultimatum). Stacked Decks and reward windows keep the server's own pick.

Each unique stands alone: one that is rarer or turned off leaves fewer uniques, not more of the others. From monsters an
ordinary item drops in its place; a container gives a rare (a flask, a magic one) of the same base. This is for uniques that
drop anywhere. **Never drop** counts for them from other sources too: one set to 0 (by itself, its type, its tier or All
uniques) that would land on the ground from a boss's own table or another mod becomes a rare of its base, or another allowed
unique where only uniques have that base, and the log says so.

The other uniques have a **source of their own** (a boss, a league, a recipe), which rolls them: boss and league uniques,
replicas, corrupted ones, unique maps, fragments, contracts and relics. In the tab they are in their type under *From a boss,
league or recipe*. They can be turned off or made rarer, not more common: at 50 half of those that would land on the ground
stay, and the rest become a rare of their base, or a Scroll of Wisdom where only uniques have that base. Those
the server has in a tier (259 of 722) are turned off with it; for the rest, and for all of them at once, there is **Boss/league
uniques** in `uniqueTypes`. Their tier, their type or All uniques at 0 turns them off, any other value there leaves
them as they are; Boss/league uniques at 50 keeps half.

A unique of another mod is in the list once that mod adds it to the server's unique catalogue. League reward windows, vendors
and divination card turn-ins are not on the ground and keep their uniques.

To keep one unique while its tier, its type or All uniques is off (0%), set that unique to a rate of its own: anything but
100, e.g. 200 (99 for one with a source of its own). It then drops as if the one turned off were as usual, while the rest stay off.

Not changed: anything else, including quality currency strongboxes (but for what is set to 0), Ritual, Legion and other league reward
windows, and Orbs of Dominance from bosses other than the Maven. Orb of Conflict drops only from The Black Star
and The Infinite Hunger.

## Modes

With `freeMode` off (the default) the mod uses its own values, whatever else is set. With it on, yours count. The mode is
the server's, so it is the same for every player.

## In-game tab

With All The Commands 1.3.0 or later and LECE 1.6.11 or later, the All The Commands window (F8) gets a **Vaalforged
Drop** tab. Pick a group under **What drops**. **Preset: Vaalforged** plays with the mod's own values and locks them;
**Preset: Free** lets you edit everything, and keeps your values when you switch back. In free mode: click a row, change
it with the buttons or type a number in the box (it counts as you type; with All The Commands before 2.5 you copy a
number and press Paste a copied number), then Save changes. The table shows **Chance** (for scarabs: the share of all of them that drop; for cards and uniques: the share of the usual drops), **Default** and **Odds** (one in how
many); click a column header to sort. Click a scarab tier or type to see what it gives in the right panel. Reset all
(two clicks) puts everything back to the default loot. The changes are the same ones Waypoint shows, and apply without
a restart. Saving needs the `/item` chat command.

The box over the list searches every group at once by name (All The Commands 2.5 or later). **Hide disabled** leaves out
what never drops; the search finds it still.

### Hotkey

**Alt+V** turns an item off without the tab: point at it in your inventory or stash, or hold it on the cursor. Pressed
again on an item that is off, it goes back to its default chance, not to one you had set. It saves at once, for everyone on the server,
and needs free mode and the `/item` chat command. It covers currency, scarabs, cards that have a chance of their own in the
tab, and every unique, but not items on the ground. The key can be changed in the game's options, under Input. It needs LECE, not All The Commands.

### Loot filter

With an item picked, the panel on the right shows what the loot filter you use does with it: shown or hidden, by which line,
and the label's look. That is for a usual drop: a single one, in a level 83 area, a unique unidentified. If a stack or another area
can change it, the panel says so.

**Show** and **Hide** add your own rule for the item, and **Reset** takes it out again. Show keeps the look the filter has
for the item, at size 38 or more, and the same one for every stack size. The game reloads the filter at once.

- **What is written:** only the lines between `# >>> vaalforged-drop` and `# <<< vaalforged-drop <<<` at the top of the
  `.filter` file in use. The first rule in a file asks for a second click and first copies the file to
  `<name>.filter.vaalforged-backup` in the same folder.
- **Uniques:** a filter knows only the base, so a rule for a unique counts for every unique of that base; the panel names them.
  Unique maps have no rule: it would count for every map.
- **Online filters** are downloaded anew by the game, so they cannot be changed. Save a copy as a file and use that.
- If the filter is replaced by a newer version, your rules are gone with the old file.

### Player presets

**Player presets** saves your chances under a name, so others can play with them: an easy mode, a hard one, anything. In free
mode, type a name and press Save. Every player of the server sees the list; **Load** puts a preset in the table, where you can
look at it before Save changes makes it the server's loot. The drops are the server's, so that changes them for everyone.
Saving, loading and deleting need the `/item` chat command, as changing a chance does.

Each preset is a text file in `data/mods/vaalforged-drop/presets`, with the name of the character that saved it. To share one
with another server, send the file; it is in their list once it is in the same folder there. It opens in Notepad:

```
author = Kowal

[scarabs]
Common = 40

[bosses]
Veiled Exalted Orb = 1
```

Only what differs from the Vaalforged loot is in it. A file with a line that cannot be read is marked **broken**, and Load says
which line it is.

Without All The Commands there is no tab; everything else works.

## Chat commands

| Command | What it does |
|---|---|
| `/vaalforgeddrop` | Shows what is loaded and the five rarest currencies. |

## Settings

Edit them in Waypoint (Mods panel) or in `data/mods/vaalforged-drop.json`; the mod reloads when they change.

## Scarab tiers

The mod adds the table `vaalforged_scarab_tiers` to the server's world.db **at the next server start** after it is installed:
one row per scarab that drops, with its tier (`common`, `uncommon`, `rare`, `mythic`, `extreme`). Edit the rows and use
`/reload` to move a scarab. A scarab that drops but has no tier drops by the server's own weight, and one listed that
does not drop is left out; the log says so. With an unknown tier name scarabs drop as without the mod. Each scarab the roll gives is in the log with its tier.

## Card tiers

The table `vaalforged_card_tiers` comes the same way: one row per divination card that drops, with its tier (`t0` to
`t5`). The tiers follow the cards' prices on poe.ninja (league Covens, 2026-12-15): `t0` from 1200 chaos (House of
Mirrors, The Apothecary, The Doctor...), `t1` from 240, `t2` from 50, `t3` from 10, `t4` from 1, `t5` below. A second
update file moved the cards there from the first file's NeverSink tiers. Most cards drop only in some maps; the server keeps
to that, and the mod asks it once per map which tiers have a card there. Each card the roll gives is in the log with
its tier.

## Compatibility

All leagues. Saves nothing but its settings and the players' presets. `/mod_disable vaalforged-drop` returns the stock drops. With Loot Weights both mods'
factors multiply.
