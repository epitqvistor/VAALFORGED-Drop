# Changelog — Vaalforged Drop

## [0.22.4] - 2026-12-30

### Fixed
- A currency set to **Never drop** (Chaos Orb, Vaal Orb) could still drop: what an Eldritch altar, a league or another mod
  added to a kill stayed on purpose, as did the Vaal Orbs of strongboxes and everything in quality currency strongboxes. It
  is now left out of every kill and container. Where a league mechanic drops one on the ground by itself, a Scroll of Wisdom
  lies there instead, and the server log names it. The same holds for tainted currency, Maven's Chisels, Astrolabes, Embers
  and Ichors when every one of the group is off. Reward windows, vendors and what the player drops are left alone.

## [0.22.3] - 2026-12-30

### Fixed
- A tier of uniques set to 0 left its boss, league and recipe uniques on: they had no tier in the mod, kept showing 100% and
  kept dropping. The 259 of them the server has in a tier go off with it now. A tier set to anything else leaves them as
  they are.

### Added
- **Boss/league uniques**, a row under All uniques: the rate of all 722 that only a boss, a league or a recipe gives, at
  once, also of the 463 without a tier. 50% keeps half of them, 0% none.
- A unique that is off because of its tier, its type or one of those rows says so in the panel ("Off by Tier 5 (0%)") in
  place of its own 100%, and how to keep it: with a rate of its own, e.g. 99%.

## [0.22.2] - 2026-12-30

### Fixed
- On LocalExile 0.10.0-beta none of the divination card settings worked: that version turned off five cards the mod's tier
  table still lists, the mod took the table for wrong and left all cards to the server. The server gives some chase cards
  far more often (The Slumbering Beast about 377 times the weight it has here). A card or scarab the server turned off is
  now left out, and one the table does not know yet drops by the server's own weight; the rest follow the settings. The log
  says which.
  A rare card raised to 100% with every other card off did not drop at all there.
- In a map that gets its cards from other maps (a Scrying Orb, or the atlas keystone The Paths Not Taken, which gives two
  other maps' cards in place of the map's own), the card chances were counted for the wrong map, so some of the cards that
  can drop there never did, whatever their setting.

### Changed
- `compatibleClientVersions` lists 0.10.0-beta.

## [0.22.1] - 2026-12-25

### Fixed
- A divination card or scarab set to **Never drop** (by itself or with its tier) could still drop: the settings reached only
  what monsters in maps roll themselves, so strongboxes, league rewards, Beyond's extra cards, bosses' own tables and the
  campaign gave it anyway. It is now left out of every kill and container. Where a league mechanic drops one on the ground by itself, a
  Scroll of Wisdom lies there instead, and the server log names it. Cards drawn from a Stacked Deck, and those a vendor or
  a league hands over in a window, are still the server's own pick.

## [0.22.0] - 2026-12-23

### Added
- **Every unique the server knows is in the tab**: 1383 of them, up from 661. New are the uniques only a boss, a league or a
  recipe gives (Progenesis, Nimis, Watcher's Eye...), replicas, corrupted ones, unique maps, fragments, contracts, relics
  and fishing rods. They stand in their type under **From a boss, league or recipe**; **Maps** and **Other** are new types.
- Those can be turned off, or made rarer (50% keeps half). They cannot be made more common: their source rolls them. What is
  left out becomes a rare of its base on the ground, or a Scroll of Wisdom where only uniques have that base.
- Uniques of other mods are in the list too, once the mod adds them to the server's unique catalogue.
- The hotkey (Alt+V) and the loot filter section work for all of them; a filter cannot tell unique maps apart, so those have
  no filter rule.

### Changed
- A type of uniques or **All uniques** set to 0 now turns off those uniques as well, unless one has a rate of its own. A type
  or All set to anything else leaves them as they are.
- The 14 uniques of single encounters that were in the settings (Stormblood, Seablister...) belong to them now, so a tier
  turned off no longer counts for these.

## [0.21.1] - 2026-12-23

### Fixed
- The game crashed on opening the tab, when the loot filter's sample label was drawn: its layout was made while the game
  ran, the game refused it, and then took the controls around it away. No layout is made at run time any more: the label's
  colours are in the tab's own layout, which has those of the usual filters, and the nearest one is shown for any other.

## [0.21.0] - 2026-12-23

### Added
- **Loot filter** in the tab: pick a currency, scarab, card or unique and see what the filter you use does with it: shown or
  hidden, by which line of the file, and its label in the filter's colours with its size, sound, beam and map icon. It is
  worked out from the filter for a usual drop, so it works for items you never had; what else can change it (stack size,
  area level) is named.
- **Show**, **Hide** and **Reset** there put a rule of your own for the item into the filter, or take it out, and reload the
  filter. The rules are in a marked block at the top of the file, and nothing else in it is touched. The first one in a
  filter takes a second click and keeps a copy of the file beside it (`.vaalforged-backup`). If the game cannot load the
  changed filter, the file goes back to what it was. A filter followed online can be looked at, not changed.
- It needs LECE and this version on the server, but neither free mode nor the `/item` command: the filter is your own.

## [0.20.0] - 2026-12-23

### Added
- A search box over the list: it looks through every group at once (currency, scarabs, cards, uniques and the rest) and
  shows what it finds under the group's name. Click a row to change it. It needs All The Commands 2.5 or later.
- **Hide disabled** next to it leaves out everything that never drops, by its own value or because its tier or type is
  off. **Show disabled** brings it back, and the search finds it either way.
- A hotkey, **Alt+V**: point at an item in your inventory or stash, or hold it on the cursor, and it
  never drops from then on. Press it again on such an item and it drops at its default chance. It works for currency, scarabs, cards
  and uniques that have a chance in the tab, in free mode, without opening the tab or pressing Save. The key can be changed in the
  game's options, under Input. Items on the ground have to be picked up first.

## [0.19.5] - 2026-12-23

### Fixed
- Changing one divination card changed the others: a card set to **Never drop** gave its chance to the rest of its tier, and
  a tier turned off gave its to the other tiers. Now each card and each card tier stands alone, as the uniques do: less of
  one means fewer cards, more of one means more cards, and the others keep their chance. The defaults drop as before, and
  the tab's Chance and Odds show the same. A preset or settings with changed cards gives other amounts than before.

## [0.19.4] - 2026-12-20

### Changed
- A single unique can now drop while its tier, its type or All uniques is off (0%): set the unique to any rate of its own
  (anything but 100, e.g. 200) and it drops as if the one turned off were as usual. Before, turning a tier off left no way
  to keep one of its uniques without turning the whole tier back on. The rest of that tier, type or All uniques stays off,
  and a unique set to 0 still never drops. The tab's chances show the same.

## [0.19.3] - 2026-12-18

### Changed
- Works with LocalExile 0.9.1-beta, the latest release, and with 0.8.0-beta and 0.9.0-beta: `compatibleClientVersions`
  lists 0.7.3-beta to 0.9.1-beta, so Waypoint no longer marks it as made for another version. The mod itself is unchanged.
  The client half also builds against LECE 1.8.1. CI now builds the server half against LocalExile 0.9.1-beta.

## [0.19.2] - 2026-12-18

### Fixed
- A unique set to **Never drop** could still drop: the settings reached only the uniques of monsters' and containers' own
  rolls, so one from a boss's own table, a league encounter or another mod came anyway, and the 14 uniques that drop only
  from their own encounter (Stormblood, Seablister...) were listed in the tab without effect. Every item that lands on the
  ground now passes one last check: a unique set to 0, by itself, its type, its tier or All uniques, becomes a rare of its
  base (another allowed unique where only uniques have that base), and the server log names it. Rarer than usual but not
  0 still counts only for the uniques that drop anywhere.

## [0.19.1] - 2026-12-16

### Fixed
- After an update from an older version the unique names were still listed among the tiers, with 0%. Updating keeps the
  installed settings.json; the mod now takes its defaults from the copy built into it, so defaults changed by a later
  version count too.

## [0.19.0] - 2026-12-16

### Added
- **Types of uniques**: 21 of them, from Belts and Rings to Jewels, under Jewellery, Armour, Weapons, and Flasks and jewels.
  Click a type to see its uniques, and set how often it drops: Never drop turns the whole type off.
- **A drop rate for each of 675 uniques**, and one for **All uniques** at once. 100% is as usual, 200% twice as often, 0% never.

### Changed
- The unique tiers (T0 Ultra rare to T5 Most common) are on their own above the types, no longer mixed with names.
- Changing a tier, a type or a unique leaves the chances of the others as they are: less of it means fewer uniques, not more
  of the rest. The defaults drop as before.
- The name of what never drops is dimmed.
- Chances of single T0 and T1 uniques from older settings and presets are carried over as their drop rates.

## [0.18.0] - 2026-12-16

### Changed
- A type opens on the page it is on. Where its scarabs or cards do not fit under it, the page moves up to show them; the
  back arrow shows the rows above again, and closing the type puts the page as it was.

## [0.17.2] - 2026-12-16

### Fixed
- Player presets: a long list of presets with long names in other alphabets no longer gets too big to send, which left the
  window without an answer.

## [0.17.1] - 2026-12-16

### Fixed
- "Domination" and "T3 Uncommon" no longer break onto a second line, and no name touches its count: the counts of the types
  are in a column of their own, and small capitals are measured letter by letter on screenshots.

## [0.17.0] - 2026-12-16

### Added
- **Player presets**: save your chances under a name, and load the ones other players of the server saved. Each is a text
  file in `data/mods/vaalforged-drop/presets`, with its author's character name: send it to someone, and it is in their
  list once it is in the same folder of their LocalExile. Loading one fills the table; nothing changes on the server
  until Save changes. Saving, loading and deleting need what changing the chances needs (`/item`), in free mode.

## [0.16.0] - 2026-12-16

### Changed
- The table no longer looks the same from top to bottom. A type is a red band with a red arrow and how many scarabs or
  cards it has in grey; what it opens is further in, in a black well along a red line.
- A bar under each chance shows how it compares with the highest one, in the groups whose chances are shares.

### Fixed
- Names with many wide letters (m, w) are measured right, so they are cut before they break onto a second line.

## [0.15.2] - 2026-12-16

### Fixed
- Borders and thin lines of the tab are no longer missing a side: they were one unit thick, which is less than a pixel at
  most resolutions. They are two now.

## [0.15.1] - 2026-12-16

### Fixed
- Small chances such as 0.0000951% no longer break onto a second line: the Chance, Default and Odds columns are wider,
  in the table and in "What this gives", and the last two no longer touch there.
- "What this gives" stands apart from its column headings.

## [0.15.0] - 2026-12-16

### Changed
- The in-game tab is drawn after the approved design: a table with one header line, arrows for what went up or down
  (gold when you changed it), types that open and close, centred page numbers, a wider panel for the row you edit.
- **What drops** opens a list of all 16 groups under their sections, with how many changes each holds.
- The tiers of scarabs and cards are always shown, under "Tier chances"; the types follow under "Types".
- Type a number straight into the box; it counts as you type. This needs All The Commands 2.5.0. With an older one
  the box is replaced by "Paste a copied number".
- The tab has its own images (`client-assets/Art`), so it needs LECE 1.6.11. The drops themselves need no LECE.

## [0.14.0] - 2026-12-15

### Changed
- The in-game tab matches All The Commands 2.1: black and red, white text, red for what is picked.
- Layout C: the group is picked from a list above the table (with how many changes each holds), and Loot is a
  `Vaalforged | Free` switch on the same row. The table has the whole width left of the right panel.
- The table shows **Chance | Default | Odds**, each in its own column. Default is always filled. A value you changed
  is gold with + or - against its default; one that moved because of another change (a scarab whose tier you lowered)
  shows a muted + or -.
- Scarabs and cards: Chance means the same on every row, the share of all scarab (or card) drops: a tier's share, a
  type's total, one scarab's tier share times its weight share. Selecting a scarab still edits its weight.
- Numbered pages (`< 1 2 3 ... >`) under the table; opening a type moves rows to later pages, nothing is cut off.
- The right panel: six buttons in one row, and "What this gives": the scarabs or cards of the tier or type you click,
  with their chance and odds, 8 a page with its own pages.
- Save changes shows how many changes it saves; Reset is "Reset all"; the window's bar says the group and how many
  changes are not saved.

## [0.13.1] - 2026-12-15

### Changed
- T0 and T1 cards (about 1 divine and up) are ordered by price: the rarest weights of those tiers go to the most
  expensive cards, so House of Mirrors is now the rarest card (1 in about 4.4 million) and no chase card is more common
  than a cheaper one. Stacked Deck data had The Demon, History, The Price of Devotion and The Insane Cat rarer.
- Currency worth more than a Divine Orb follows its price (poe.ninja, league Covens) on a line between Divine Orb and
  Mirror of Kalandra, which stay as they were: Hinekora's Lock 1 in about 689,000 currency drops (was 101,000),
  Reflecting Mist 1 in 52,000 (was 5,000), Fracturing Orb 1 in 42,000 (was 307,000), Crystallised Rancour 1 in 10,000
  (was 2,000). The dearer one is now always the rarer one; cheaper currency is unchanged.

### Fixed
- Reflecting Mist followed only part of its chance: the server also drops it from monsters on its own (a global rare
  drop, about one in 2,000 currency drops), so it came about 6 times as often as a Divine Orb whatever the tab said.
  The mod now takes those away from kills and gives it its own chance alone.

## [0.13.0] - 2026-12-15

### Changed
- Divination card tiers follow the cards' prices (poe.ninja, league Covens): T0 from about 5 divine, T1 from 1, T2 from
  50 chaos, T3 from 10, T4 from 1, T5 below. A new world.db update moves 153 cards; NeverSink's filter had put cheap
  cards such as The Mayor, Lonely Warrior and The Endless Darkness among the chase cards.
- Card weights: every card's share of 3.18 to 3.29 Stacked Deck openings (nerdyjoe's sheet). Boss cards, which decks
  never give and the server had at a placeholder weight (The Mayor, Outfoxed and Damnation 6 times rarer than House of
  Mirrors), get one from their price. No card is rarer than the median card of a more valuable tier.
- The tier chances are the tiers' shares of those weights, so a card's chance is its weight against all cards.
- Scarabs: the server's weights agree with 105,776 scarabs from the scarab vendor (ScarabEV) but for three. Trarthan
  Scarab of Surprising Alliances moves to Mythic (0.04% of scarabs, not 0.57%), Trarthan Scarab of Renown to Rare
  (0.30%, not 0.09%), and Abyss Scarab of the Consort gets its observed weight (0.03%, not 0.08%).

### Fixed
- Birth of the Three, Blessing of God, Luck of the Vaal, The Devastator and Treasures of the Vaal, disabled in the game,
  no longer drop from the card roll.

## [0.12.2] - 2026-12-15

### Fixed
- The category buttons in the tab were spaced unevenly: at the game's 0.9 scale (1440p) their step came to 46.8 pixels,
  so they started 46 or 47 pixels apart and some edges were blurred. They are now 60 apart and 50 high (54 and 45 pixels),
  so every button is drawn alike.

## [0.12.1] - 2026-12-15

### Fixed
- Setting a currency to Never drop, or changing its chance, no longer changes the others: the server picks currency by
  the mod's defaults, then a currency set rarer loses some of its drops and one set more common comes as extra drops.
  Before, its share went to all the others, so two orbs at never made every other currency 1.66 times as common.
  Chests and strongboxes work the same way. The tab's "Really" for currency now stays put for the others.
- The tab stayed on "Asking the server for the drop chances...": with every card and scarab the answer grew past the
  64 KB one message can carry, so the server could not send it. It now comes in parts that the tab puts together, and a
  message that cannot be sent is written to the server's log. Both halves must be 0.12.1.

## [0.12.0] - 2026-12-15

### Added
- Divination card tiers: when a monster in a map drops a card, its tier is picked first (T0 the chase cards such as
  House of Mirrors and The Apothecary, down to T5 the cheapest), then the card among that tier's. The tiers follow
  NeverSink's filter; their default chances are the server's own, so cards drop as before until they are changed.
  A tier with no card in the map, as the server answers, takes no part. Needs a server restart after installing.
- Two new categories in the tab: Card tiers, and Cards, where every card is under its tier with its own weight.
- The tab's category list fits sixteen.

### Changed
- Scarab and card weights show as plain numbers, not percentages.

## [0.11.0] - 2026-12-13

### Added
- Scarabs in the tab open by type (Ritual, Ultimatum, Breach...): each scarab's weight within its tier can be changed,
  and "Really" shows its true chance among scarabs that drop. The tier chances are at the top.
  Misc. and Horned scarabs are split into enemy and area ones, after the other types.

## [0.10.0] - 2026-12-11

### Added
- Scarab tiers: when a monster drops a scarab in a map, its tier is picked first (Common 65%, Uncommon 25%, Rare 8.5%,
  Mythic 1.4%, Extreme 0.1%), then the scarab among that tier's by the server's own weights. The chances are in the tab;
  the tier of each scarab is in world.db. Needs a server restart after installing.

## [0.9.0] - 2026-12-11

### Added
- Common currency: only one in five drops of the commonest orbs (2.5% and up) and scrolls stays, from monsters and chests,
  and some of those are stacks of up to 20. Editable in the tab.

## [0.8.0] - 2026-12-11

### Added
- Item rarity: how often equipment that monsters drop is unique, rare or magic, by the monster's rarity.
- Uniques: one that drops anywhere is picked by tier (T0 0.01%, T1 0.1%, T2 1%, T3 8%, T4 35%, T5 55.89%), then equally
  among that tier's uniques for the level. The 34 T0 and T1 uniques have a chance of their own. Boss, league and
  encounter uniques stay with their sources.
- Quality up to 30% on dropped weapons, armour and flasks; 95% have none.
- Item rarity, Uniques and Quality in the All The Commands tab.

## [0.7.0] - 2026-12-11

### Added
- Click Chance, Really or Default above the list to sort it: highest first, again for lowest first, again for the usual order.

## [0.6.3] - 2026-12-11

### Changed
- Divine Orb is twice as rare.

## [0.6.2] - 2026-12-11

### Changed
- Ancient Orb is semi-common now, as likely as a Vaal Orb (was rarer than a Divine Orb). Divine Orb keeps its share.

## [0.6.1] - 2026-12-11

### Changed
- "All to default" is now Reset: two clicks put everything back to the default loot and save it at once.

## [0.6.0] - 2026-12-11

### Added
- Two modes, switched by a button in the tab (`freeMode`): Vaalforged loot, with the mod's own values, or free mode, with
  the player's. Free mode keeps its values while it is off.
- Quantity: how much monsters drop, from 0 to 1000%.

## [0.5.1] - 2026-12-11

### Fixed
- The mod did not load: "Divine Vessel" names two items, so the currency list refused it.

## [0.5.0] - 2026-12-11

### Added
- A Vaalforged Drop tab in the All The Commands window (F8) that changes every chance in game. The mod works the same
  without All The Commands.

## [0.4.0] - 2026-12-11

### Changed
- Maps drop with a set chance per kill: normal 0.2%, magic 0.6%, rare 1.4%, unique 4%, map boss 16%. Replaces the shares
  kept from monsters and bosses added in 0.3.0.
- The tier of a map dropped inside a map comes from a fixed table for that map's tier.
- A tier 16 map drops as a Nightmare map with a chance of 0.4/1.6/3.6/6.4% at 1 to 4 Voidstones, halved for each one the
  area already dropped, and never inside a Nightmare map.
- Voidstones no longer turn low maps into gold.

## [0.3.0] - 2026-12-11

### Added
- Map drops: half as many tier 1 to 16 maps from ordinary monsters, chests and strongboxes; bosses keep theirs.

## [0.2.1] - 2026-12-11

### Changed
- The seven global drops added in 0.2.0 are 100 times rarer.

## [0.2.0] - 2026-12-11

### Added
- Scrying Orb, Divine Vessel, Stacked Deck, Hinekora's Lock, Reflecting Mist, Crystallised Rancour and Broken Mirror of
  Kalandra are global currency drops.

### Changed
- Shares count only the currency that can drop at the monster's level.

## [0.1.0] - 2026-12-11

### Added
- Shares for global currency from monsters, chests and strongboxes.
- Shares for Tainted currency, Maven's Chisels, Astrolabes, and The Black Star's and The Infinite Hunger's Embers and Ichors.
- Chances per kill for 20 boss currencies.
- `/vaalforgeddrop`.
