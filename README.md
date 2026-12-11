# VAALFORGED: Drop

A drop mod for [LocalExile](https://github.com/LocalExile/LocalExile) by Vaalytics, with a client half built on
[LECE (LocalExile-ClientExtender)](https://github.com/LocalExile/LocalExile-ClientExtender). It follows the rules of
[LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods/blob/main/AGENTS.md).

**Vaalforged Drop** sets which currency, maps, scarabs, uniques, item rarity and quality drop, and how often. The
chances can be changed in the game, in a tab of [All The Commands](https://github.com/epitqvistor/AllTheCommands).

## Requirements

| Needed | Version | Why |
|---|---|---|
| [LocalExile](https://github.com/LocalExile/LocalExile) | 0.7.3-beta | the game server the mod runs in |
| [LECE](https://github.com/LocalExile/LocalExile-ClientExtender) | 1.5.0 or later | optional: runs the in-game tab |
| [All The Commands](https://github.com/epitqvistor/AllTheCommands) | 1.3.0 or later | optional: the window the tab lives in |

Without LECE or All The Commands the drops work all the same; there is just no tab.

## Install with Waypoint

In Waypoint's **Browse** panel, add this repository by its URL and install **Vaalforged Drop**:

```
https://github.com/epitqvistor/VAALFORGED-Drop
```

Then **restart the server and the game**: the scarab tiers are added to the server's world database when it starts.

## Mods

| Mod | Description |
|---|---|
| [Vaalforged Drop](mods/vaalforged-drop) (`vaalforged-drop`) | Currency, map, boss, scarab, unique, item rarity and quality drop chances, with an optional in-game tab. |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Licensed under [MIT](LICENSE).
