# FlotsamMod

**0.0.1.16_hotfix-1 · Windows preview** for Flotsam by Pajama Llama Games.

**Install this correction manually once.** Older updaters only recognize numeric tags. Close Flotsam, keep a backup of your old DLL outside Mods, and replace `Mods/FlotsamMod.dll`. The corrected updater understands hotfix tags on future releases.

[Download FlotsamMod.dll](https://github.com/Smario9000/Flotsam-Mod/releases/download/v0.0.1.16_hotfix-1/FlotsamMod.dll) · [Installation and settings](GUIDE.md) · [Changelog](CHANGELOG.md) · [All releases](https://github.com/Smario9000/Flotsam-Mod/releases)

**0.0.1.16_hotfix-1** spreads moving chart redraws across frames and holds the propeller at its last angle when stopped. Scroll over the minimap from −3 (close) to +3 (wide) with one extra outward step per finished active tower. Use F8 to compare frame times while sailing.

The mod adds configurable starting crews, food and fresh water, separate mod saves, town steering and a compass minimap. Press **F9** in town to try different coasting times. New configurations start at 2.3 seconds. Press **F7** once in normal Town View for 10 food and 10 fresh water, even over capacity. Select an accessible island within boat range to record its remaining items and required tools. Hover over it on either map to review your notes. Blue means inspected, yellow means partly salvaged, orange indicates a tool requirement and a green check marks completion. Keep a copy of your current DLL outside Mods before manual installation. In-game verification is pending.

## Install

1. Back up your saves. Follow the [Windows guide](GUIDE.md#install-on-windows) to install MelonLoader for the Mono build.
2. Close the game and put one copy of `FlotsamMod.dll` in `Flotsam/Mods`. Remove previous copies.
3. Start through Epic. Check `MelonLoader/Latest.log` for `Mod 0.0.1.16_hotfix-1`. Edit `UserData/FlotsamMod.cfg` while the game is closed. Mod saves live in `UserData/FlotsamMod/Saves`.

## Compatibility

Targeted at [Epic Games Store 1.0.1f10](https://store.epicgames.com/p/flotsam-266287). [Steam](https://store.steampowered.com/app/821250/Flotsam/) is untested. **Base game only. The maintainer does not own the DLC.** No game files are included.

For feedback, include the storefront, game and mod versions, loader version, steps, expected and actual results and relevant log lines. Remove personal paths and identifiers. See the [steering test](GUIDE.md#checking-town-travel) for what to compare.

## Source guide

Keep each new class in its feature folder under `Classes/`. Create a folder for a new feature. Build with `dotnet build -c Release` from the project root.

| Folder | Contents |
| --- | --- |
| TownSteering | Controls, coasting, physics and effects |
| MiniMap | Chart rendering, wheel input, fog, markers and island journal |
| CrewAndSupplies | Crew selection, supplies, overflow and F7 |
| Core | Startup and shared settings |
| Diagnostics | Console filters and frame counter |
| Saves | Save routing and migration |
| Updates | Release checks, downloads and Windows installer |
