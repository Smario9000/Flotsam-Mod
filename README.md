# FlotsamMod 0.0.2.3 test build

[Daily autosave history and restore instructions](GUIDE.md#autosave-history) · Keep an eye on disk space as your archive grows.

[Story diagnostics and recovery guide](docs/Story.md) · [Download the 0.0.2.3 prerelease DLL](https://github.com/Smario9000/Flotsam-Mod/releases/download/v0.0.2.3/FlotsamMod.dll). Back up your save before testing recovery.

[Stable 0.0.2.0 DLL](https://github.com/Smario9000/Flotsam-Mod/releases/download/v0.0.2.0/FlotsamMod.dll) · [Guide](GUIDE.md) · [Changelog](CHANGELOG.md) · [Roadmap](ROADMAP.md)


- Research Rectangular Wood Plazas above Simple Decorations for 5 Knowledge to unlock ten sizes, from 1×2 to 4×5. Decorations automatically turn to fit and stay on one plaza.
- Track fishing and salvage crews on the minimap. Island notes now travel with each save and can recover from matching external records.
- Each active watchtower after the first adds 125 units of detection radius by default. Adjust this and other settings with **Ctrl + Shift + F8**.
- Main-menu update checks, verified downloads, installer repair and startup confirmation are enabled again.

**Windows Mono, base game.** Back up your saves and configuration first. If you used a development build, close the game and manually replace the DLL in Mods once. Keep only one copy. Future updates can be downloaded from the main menu. Saves with custom plazas may require this version or newer.

This build embeds island notes in each save and imports matching external notes at millisecond precision. See the [journal guide](GUIDE.md#island-journal) for backup and reload checks.

The mod adds configurable starting crews, food and fresh water, separate mod saves, town steering and a compass minimap. Press **F9** in town to try different coasting times. New configurations start at 2.3 seconds. Press **F7** once in normal Town View for 10 food and 10 fresh water, even over capacity. Select an accessible island within boat range to record its remaining items and required tools. Hover over it on either map to review your notes. Blue means inspected, yellow means partly salvaged, orange indicates a tool requirement and a green check marks completion. Keep a copy of your current DLL outside Mods before manual installation.

## Install

1. Back up your saves. Follow the [Windows guide](GUIDE.md#install-on-windows) to install MelonLoader for the Mono build.
2. Close the game and put one copy of `FlotsamMod.dll` in `Flotsam/Mods`. Remove previous copies.
3. Start through Epic. Check `MelonLoader/Latest.log` for `Mod 0.0.2.3`. Press **Ctrl+Shift+F8** for [live settings](GUIDE.md#live-settings). Mod saves live in `UserData/FlotsamMod/Saves`.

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
| Content | Plaza registration, decoration placement and item catalog |
| Updates | Release checks, downloads and Windows installer |
