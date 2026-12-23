# VAALFORGED: Drop

**A loot rework for [LocalExile](https://github.com/LocalExile/LocalExile): its own currency, scarab, divination card, unique,
map and quality drops, all of which you can tune yourself.**

> [!CAUTION]
> ## 🚧 WORK IN PROGRESS 🚧
> **This is an early version, released to gather feedback. It is not finished.**
>
> - Drop chances are **not final** and will change between versions.
> - Expect bugs and things that feel too common or too rare.
>
> **Your opinion matters!** Too much loot? Too little? Something broken?
> **[➡️ Tell me in an issue](https://github.com/epitqvistor/VAALFORGED-Drop/issues/new)**

## Works on its own

Install Vaalforged Drop and play. **It needs no other mods**: the Vaalforged loot is on from the start, with nothing to
set up.

## Want full control? Add All The Commands

With **[All The Commands](https://github.com/epitqvistor/AllTheCommands)** installed as well, its window (**F8**) gets
a **Vaalforged Drop** tab where you can customize the drops yourself:

- **Free mode**: change any chance the mod has, right in the game. **Vaalforged loot** switches back to the mod's
  own values and keeps yours for later.
- **16 categories**, from currency, scarabs, divination cards and maps to uniques, quality and overall quantity.
- **Every scarab and card by name**: scarabs grouped by type (Ritual, Ultimatum, Breach...) and cards by tier, each with a weight of its own.
- **Search** every category at once, and **hide** what you have turned off.
- **Alt+V** on an item in your inventory or stash turns its drop off, and on again.
- **Loot filter**: see how your filter shows an item, and **Show** or **Hide** it from the tab.
- **Sort** every list by chance, and **Reset** everything to the defaults.

| | Vaalforged Drop alone | + All The Commands |
|---|:---:|:---:|
| Vaalforged loot | ✅ | ✅ |
| In-game tab with every drop chance | ❌ | ✅ |
| Customize the drops while playing | ❌ | ✅ |

## What it changes

| | |
|---|---|
| **Currency** | Its own rarity for every orb, from semi-common Ancient Orbs to very rare Divine Orbs. Changing one leaves the others as they are. |
| **Less clutter** | Only one in five drops of the commonest orbs and scrolls stays, some of them as stacks of up to 20. |
| **Scarabs** | Five tiers, from Common (65%) to Extreme (0.1%), for scarabs that monsters drop in maps. |
| **Divination cards** | Six tiers, from T0 Ultra rare (House of Mirrors, The Apothecary...) to T5 Junk, for cards that monsters drop in maps. |
| **Uniques** | Six tiers and 23 types (belts, rings, jewels...): turn a type off, or make it rarer or more common, down to each single unique. All 1383 the server knows are listed, and those of other mods; the ones only a boss or league gives can be turned off or made rarer. |
| **Equipment** | How often monsters drop magic, rare and unique items, and quality of up to 30%. |
| **Maps** | How often maps drop, which tier they are, and Nightmare maps. |
| **Bosses and leagues** | Boss currency, Beyond's tainted currency, Maven's Chisels, Astrolabes, Embers and Ichors. |

The exact numbers are in the [mod's own README](mods/vaalforged-drop/README.md).

## Install with Waypoint

1. In Waypoint's **Browse** panel, add this repository by its URL and install **Vaalforged Drop**:

   ```
   https://github.com/epitqvistor/VAALFORGED-Drop
   ```

2. *Optional, for the tab:* add `https://github.com/epitqvistor/AllTheCommands` the same way, install
   **All The Commands**, and turn on **Settings → Enable LECE client extender**.
3. **Restart the server and the game.** The scarab and card tiers are set up when the server starts.

## Requirements

| | Version | |
|---|---|---|
| [LocalExile](https://github.com/LocalExile/LocalExile) | 0.9.1-beta (also 0.7.3-beta to 0.9.0-beta) | required |
| [All The Commands](https://github.com/epitqvistor/AllTheCommands) | 1.3.0 or later (2.5.0 to type numbers and search) | optional, for the tab |
| [LECE](https://github.com/LocalExile/LocalExile-ClientExtender) | 1.6.11 or later | optional, for the tab |

Saving changes in the tab needs the `/item` chat command on that server.

## Contributing

Feedback and ideas go in the [issues](https://github.com/epitqvistor/VAALFORGED-Drop/issues); for code see
[CONTRIBUTING.md](CONTRIBUTING.md). Made by Vaalytics, licensed under [MIT](LICENSE).
