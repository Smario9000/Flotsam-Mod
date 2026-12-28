# FlotsamMod

**0.0.1.16 · Windows preview** for Flotsam by Pajama Llama Games.

The updater and DLL use build `0.0.1.17` because the previous hotfix already used build `0.0.1.16`.

[Download FlotsamMod.dll](https://github.com/Smario9000/Flotsam-Mod/releases/download/v0.0.1.17/FlotsamMod.dll) · [Installation and settings](GUIDE.md) · [Changelog](CHANGELOG.md) · [All releases](https://github.com/Smario9000/Flotsam-Mod/releases)

**0.0.1.16** adds wheel zoom over the minimap. Each finished active watchtower adds one step in and one out. This preview also fixes island completion checks and improves full-map hover. Revisit older islands to refresh saved notes.

The mod adds configurable starting crews, food and fresh water, separate mod saves, town steering and a compass minimap. Press **F9** in town to try different coasting times. New configurations start at 2.3 seconds. Press **F7** once in normal Town View for 10 food and 10 fresh water, even over capacity. Select an accessible island within boat range to record its remaining items and required tools. Hover over it on either map to review your notes. Blue means inspected, yellow means partly salvaged, orange indicates a tool requirement and a green check marks completion. Keep a copy of your current DLL outside Mods before manual installation. In-game verification is pending.

## Install

1. Back up your saves. Follow the [Windows guide](GUIDE.md#install-on-windows) to install MelonLoader for the Mono build.
2. Close the game and put one copy of `FlotsamMod.dll` in `Flotsam/Mods`. Remove previous copies.
3. Start through Epic. Check `MelonLoader/Latest.log` for `Mod 0.0.1.17`. Edit `UserData/FlotsamMod.cfg` while the game is closed. Mod saves live in `UserData/FlotsamMod/Saves`.

## Compatibility

Targeted at [Epic Games Store 1.0.1f10](https://store.epicgames.com/p/flotsam-266287). [Steam](https://store.steampowered.com/app/821250/Flotsam/) is untested. **Base game only. The maintainer does not own the DLC.** No game files are included.

For feedback, include the storefront, game and mod versions, loader version, steps, expected and actual results and relevant log lines. Remove personal paths and identifiers. See the [steering test](GUIDE.md#checking-town-travel) for what to compare.
