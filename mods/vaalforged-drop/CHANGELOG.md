# Changelog — Vaalforged Drop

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
