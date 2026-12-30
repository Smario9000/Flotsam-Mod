# Flotsam Mod

**0.0.2.3 · Windows Mono** for Flotsam by Pajama Llama Games. Choose your starting crew size. Female-only drifters are enabled by default. Modded communities have a separate save folder.

For manual installs including upgrades from dev.5, close Flotsam, back up your saves and Islands folder, keep the old DLL outside Mods, and replace `Mods/FlotsamMod.dll`.

[Download FlotsamMod.dll](https://github.com/Smario9000/Flotsam-Mod/releases/download/v0.0.2.3/FlotsamMod.dll) · [Changelog](CHANGELOG.md)

**Remove the old DLL before installing this one.** Windows **Properties → Details** shows file version `0.0.2.3` and product version `0.0.2.0`. Keep the existing config and mod save folder. Back up your saves before testing.

**Base game only. The maintainer does not own the DLC.** DLC content and compatibility have not been tested.

| Store | Version and evidence |
| --- | --- |
| [Epic Games Store](https://store.epicgames.com/p/flotsam-266287) | Confirmed **1.0.1f10** on Unity **6000.3.28f1**. The supplied managed assembly supports targeting Mono. Tested on the base game. |
| [Steam](https://store.steampowered.com/app/821250/Flotsam/) | The [1.1.0 announcement](https://store.steampowered.com/news/app/821250/view/1852363463725159) introduced Freezing Winds, Cold Fog, Heavy Rain, Tropical Rain and Heatwave. A [1.1.0f1 hotfix](https://store.steampowered.com/news/app/821250/view/1852363463741214) followed. Steam compatibility is untested. |

## Install on Windows

1. Launch the unmodified game once, then close it. In Epic's Library, open the game's **… → Manage** menu and use the folder icon to locate the installation.
2. This DLL targets Unity Mono. Check for `Flotsam_Data\Managed\Assembly-CSharp.dll`. If you see `GameAssembly.dll` and `il2cpp_data` instead, stop here. That layout needs a separately verified IL2CPP build.
3. Install the [Microsoft Visual C++ 2015–2022 redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist) for the game's architecture. Use the official [MelonLoader installer](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5), select `Flotsam.exe` and install 0.7.5, the recommended loader here (compiled against the 0.7.3 API). See the [loader instructions](https://github.com/LavaGang/MelonLoader#readme) for prerequisites and troubleshooting.
4. Start Flotsam through Epic, reach the menu, then exit. Confirm that MelonLoader created `Mods` and `MelonLoader\Latest.log` beside the executable. Resolve any loader errors before adding the mod.
5. Place one copy of `FlotsamMod.dll` in `Mods`. Published builds belong under [Releases](https://github.com/Smario9000/Flotsam-Mod/releases). Remove older copies first. To uninstall, close the game and remove the mod DLL.
6. Relaunch and check `MelonLoader\Latest.log` for **Save folder =** and **StartingCharacters =** before playing. If setup fails or the folder points elsewhere, exit without saving. Check folder permissions and the game version.

## Updating from the main menu

For a first install, download the DLL manually. When upgrading from 0.0.1.5 or 0.0.1.6 the old helper still controls the restart. If the mod is missing, exit and launch normally through Epic before loading a community. On Windows, each visit to the main menu checks the [GitHub Releases page](https://github.com/Smario9000/Flotsam-Mod/releases) in the background through its public API. The check includes previews because this project publishes preview builds. GitHub receives a standard request with the mod version. No saves, credentials or configuration files are uploaded.

The right panel shows the installed version and confirms when you are current. If the check fails it says so. **Download update** appears for a newer eligible release. Click it to see the installed and offered versions. **No** closes the prompt. **Yes** downloads the DLL and checks its size, SHA-256 digest from GitHub, assembly name, numeric version and hotfix suffix. Starting a game during the download cancels the automatic restart.

Keep the menu open. A bundled Windows helper waits for Flotsam to exit, replaces `Mods/FlotsamMod.dll` and requests a fresh Epic launch. If the matching Epic installation cannot be found, it tries the local executable. If the launcher does not reopen the game, start it manually through Epic. Starting with updates initiated from 0.0.1.7, the helper clears the inherited MelonLoader flag and waits up to three minutes for the new mod to confirm setup. Check `restart.log` in the update folder. If you see a warning, check the loader log and save path before playing. The helper needs .NET Framework 4.7.2 or later and write access to Mods and UserData. No separate helper download is needed.

Manual installation skips the archive step. Keep your outgoing DLL outside Mods before replacing it. On each launch, the mod creates missing Updates, Backups and Updater folders and checks FlotsamMod.Installer.exe against its embedded copy. Look for [Update] in Latest.log. An active installer delays the check until its lock clears. Startup repair does not download or install a new mod version.

Check Latest.log for `Mod 0.0.2.0`.

**Recovery** — Updates started from 0.0.1.11 reuse `UserData/FlotsamMod/Updates/Updater`. The helper is rewritten only when missing or different from the embedded copy. The next download replaces the staged file. Before swapping the live mod, the installer verifies a copy of the outgoing DLL in `UserData/FlotsamMod/Updates/Backups/FlotsamMod-X.Y.Z.A[_hotfix-N].dll`. Identical backups are reused. Different files with the same version receive numbered suffixes. An archive failure stops the swap.

To roll back, close Flotsam and wait for the updater to finish. Save the current DLL somewhere outside Mods. Copy the desired archive into Mods as `FlotsamMod.dll`, replacing the installed file. Keep exactly one copy in Mods. Check the full version in Latest.log and decline newer offers if staying on that build. Backups cover DLLs only. Keep separate copies of your saves and configs.

The first upgrade from .10 uses the old helper. On startup the new mod imports valid FlotsamMod.previous files from recognized legacy folders. An active update folder stays until a later launch. Folders with unfamiliar files or incomplete installs may remain. Manual installs cannot recover DLLs already overwritten.

Offline play still works. Network, rate-limit or verification failures are logged in `MelonLoader/Latest.log`. For a manual update use the Releases link above. The check considers the first 100 published release entries with four-part tags, the exact DLL asset name and a GitHub SHA-256 digest.

## Configuration

### Live settings

Hold **Ctrl+Shift** and tap **F8** to open or close the menu. Either side of the keyboard works. Pause first if you want time to stop. The mod suppresses its normal F7 supplies, F8 counter and F9 coasting shortcuts while both modifiers are held or the menu is open. Other software and game bindings remain independent.

**Apply and save** writes the current tab. **Tab defaults** stages the defaults for that tab. Closing drops unsaved edits. **Reload files** replaces all staged edits with both files from disk.

- **Play** controls detection, coasting, steering, the minimap and performance display. Saving this tab persists the current FPS toggle.
- **Crew** sets starting size and supplies for the next new game. Reopen the crew selector to refresh it. FemaleOnly applies during character generation and loading.
- **Console** and **Config logs** control future messages by category and setting.

The Play tab previews active towers, radius and diameter. Open Map View once if the game has not supplied the ranges yet. The first active tower uses the game's watchtower radius. Each additional active tower adds ExtraTowerRadius units to detection and fog reveal on the next scouting update. Set it to 0 for vanilla range or choose a whole number through 1000. Larger ranges may increase world generation work. Reducing range does not erase explored water. Detailed island scouting and zoom controls stay unchanged. Zoom out to see the extra area.

| Active towers | Radius using game defaults | Diameter |
|---|---:|---:|
| 0 | 375 | 750 |
| 1 | 750 | 1500 |
| 2 | 875 | 1750 |
| 3 | 1000 | 2000 |

The preview uses the loaded world's values, which may differ from these defaults.

On first launch the mod creates `UserData\FlotsamMod.cfg` beside the game's Mods folder, inside UserData.

```ini
FemaleOnly = true
StartingCharacters = 3
FoodPerExtraDrifter = 2
FreshWaterPerExtraDrifter = 2
TownViewArrowKeys = true
CoastSeconds = 2.3
TownMiniMap = true
ExtraTowerRadius = 125
ShowFPS = true
AdvancedFPS = true
```

### Performance and console

Press **F8** to show or hide the counter for this session. ShowFPS sets its startup state. Set AdvancedFPS to false for FPS only. The advanced view reports each second's average frame time, average rate of the slowest 1% of frames (rounded up), managed memory and the most expensive minimap refresh in that second. Managed memory excludes native and GPU memory. Map peak measures CPU time for chart refresh including texture submission. It excludes the final GUI draw.

Compare a stationary town and a moving one at the same speed. Open the drifter list to hide the chart, then close the list to restore it. Compare several seconds each way. Repeat after five minutes. For a second control try TownMiniMap = false with the same save. Look for [Performance] in Latest.log every 15 seconds with the counter enabled.

Edit **`UserData/FlotsamMod.Console.cfg`** through Console and Config logs or press Reload files after editing. Under `[ConsoleLogging]`, MainMod and Update default on. TownSteering, TownPhysics, TownEffects, TownheartLiquids, TownheartStorage, MiniMap and Performance default off. Under `[ConsoleLogging.Config]` each gameplay setting has its own switch. For example, FemaleOnly = false here hides its startup line in the console without changing the crew. All setting reports default on.

Warnings and errors always use MelonLoader. Muted information is appended directly to MelonLoader/Latest.log using the shared file behavior of MelonLoader 0.7.5. If that fails, the mod warns and uses normal console logging. The loader's separate dated logs may omit muted lines.

### Town minimap

The minimap sits above the bottom-right toolbar in normal town view. The gold bow points up. The red **N** points north and the number below the chart is your heading clockwise from north. For example, at **E 090°** north is on your left. Rotating the camera does not change the bearing.

Explored biomes have different water colors. White lines separate adjacent biome types. Pale fog, the compass and green landmark symbols use the same discovery and heading rules as before. The chart reads the game's fog and never scouts by itself.

Hover over the visible minimap and scroll up for a closer view or down for a wider one. Scroll elsewhere to zoom the main camera. Zero fits the original sight radius with a small fog margin. Every town gets −3 through +3. Each finished active watchtower adds one outward step. With two towers the range is −3 through +5. Removing a tower clamps the current step. Loading another world resets zoom to zero. Zoom never clears fog. During a redraw the previous chart remains visible.

Hover a resource circle to see the item names and remaining quantities. The letter represents the most plentiful item. A coral rim warns of pollution in at least one item. Pollution is inferred from the item name and salvage or consumption values. This is separate from regional water quality.

| Symbol | Resource |
| --- | --- |
| S / P | Seaweed / plastic |
| L / W | Floating wood / wet wood |
| F / G / N | Flounder / Gobbler / Nibbler |
| Fi / ? | Other fish / unrecognized item. Hover for the game name. |

Counts include reserved items still at the site. Empty sites disappear and can reappear when stocked. Overlapping markers share a hover readout. A site directly under the bow can still be inspected by hovering there.

Opening a right-side indicator list hides the entire chart. Close the list to bring it back. The minimap also yields to open panels, overlapping indicator buttons and standard tooltips, map transitions and other gameplay modes. It takes no mouse input. Set `TownMiniMap = false` in Play to disable it independently of steering.

### Crew at sea

A turquoise flag identifies a fishing boat and a gold cabin identifies a salvage boat. The number is the crew count. Hover for names, roles and straight-line distance from the Townheart in game units. A colored dot marks a boat beyond the chart edge. The markers use current occupants and disappear when a boat docks in town. Swimmers and people ashore are outside this first version.

### Island journal

With the minimap enabled, select an island in Town View inside the boat circle. The landmark panel must open with an available action or a completed site. You can close it without sending anyone. Simply passing, hovering, or selecting from too far away will not record a visit. A previously unrecorded island must be selected again after entering range. Earlier versions did not record visits.

| Badge beside the island | Meaning |
| --- | --- |
| None | No recorded visit. No inventory or tool details are shown. |
| Blue dot | Inspected with no recorded salvage. |
| Yellow dash | Some salvage is gone and at least one task remains. |
| Orange exclamation | A locked category requires items. This takes priority over yellow. Hover for the item names, required quantities and partial progress. |
| Green check | All tasks are complete or the only remaining action is an already satisfied map reveal. An empty pile alone is insufficient. |

If an old island shows one remaining task, revisit it within range. **Reveal map** means a map action remains. **Map area already revealed** means an idle reveal with no project covers an already scouted region and neighbors. Only the mod's display changes.

The journal follows the visible salvage rows in the island panel. Resources requiring separate buildings or assignment types are excluded. All visible rows must have their green checks and other objectives must be resolved. Revisit old sites in range to refresh their saved counts.

Hover over the island on the minimap or in Map View. The list includes reserved goods still on the island. Tool amounts are the unlock costs, regardless of how many you already carry. Scouting restrictions still apply. The journal uses the last known list after an island unloads. It cannot identify requirements the game does not expose as item costs.

Manual saves and autosaves carry the last confirmed journal in a versioned field in the compressed .fs file. FlotsamMod reads it when that save loads, even if the chart was disabled when saving. After a successful save the mod also writes a backup under `UserData/FlotsamMod/Islands`. Keep that folder with your backups. Older builds and unmodded games may drop the field when saving.

Older saves import a matching journal by community, slot type, name and local timestamp rounded down to milliseconds. Keep the original files together until you have loaded and saved again. A missing or mismatched backup on an older save means you may need to revisit sites. Changing time zones can prevent an old backup from matching.

To test, back up both folders, load an older save with known notes, and save to a new slot. Close the game, temporarily move the Islands folder outside UserData, restart and reload the new slot. Check tooltips against the original. Restore the backup folder with the game closed. Check a second community for unrelated markers.

### Steering in town view

Version 0.0.1.12 preserves wave height while driving. Compare a stationary patch of seaweed with the same patch during turns. Normal bobbing and passing under the raft are expected. Report sudden vertical jumps or flickering along with any “Wave correction unavailable” warnings.

Back up your save before trying this experimental control. In normal, unpaused town view, hold **↑** to go forward, **↓** to reverse, **←** to turn left or **→** to turn right. You can steer while driving. Release the arrows to coast. Turning without traveling costs no distance. Your camera controls stay the same. Switching views, pausing, losing focus or encountering a movement lock clears town momentum. Return to Map View for tight maneuvers.

Town steering reads the map's movement mode and speed settings, then simulates acceleration and drag while the map body sleeps. It uses the game's energy calculation and checks raft outlines against shorelines. Exact handling and contact with obstacles can differ from Map View. Leaving an interaction area can interrupt work. Set `TownViewArrowKeys = false` in Play to disable town steering.

### F9 coasting control

With town steering enabled, press **F9**, enter seconds (0.1–10, including 1.5 or 3.6) and click **Apply & save**. A decimal comma works too. Use open water and a charged engine. Hold ↑ until cruising, release it and watch the countdown. Repeat with ↓. F9 closes the panel. The setting persists in FlotsamMod.cfg. To mute the config report, add `CoastSeconds = false` under `[ConsoleLogging.Config]` in FlotsamMod.Console.cfg.

The timer uses real seconds at normal frame rates. Speed falls to one quarter at the halfway point, so the last part may be hard to see. A longer glide covers more distance and uses more energy. Braking with the opposite arrow, hitting a safety limit, pausing or changing views can end the glide early. Long frame stalls can extend the countdown. Map View keeps its own controls.

### Supplies during play

Press **F7** in normal Town View to add 10 starter food items and 10 fresh water to the Townheart. One press gives one batch. Arrow steering may be disabled. Close other panels first. This uses the scenario’s food and drinking water definitions independently of starting crew size. Check Latest.log for “F7 food” and “F7 fresh water” if a counter is hard to read. If the scenario has no matching supply the mod logs a warning and skips it.

Full holds can temporarily exceed their limits. Capacity stays unchanged. These are real inventory items that can be consumed, hauled and saved. Test on a copy of your save. Repeated presses create more items.

### Checking town travel

1. Start in open water with a charged battery. Hold ↑, steer through a curve, release, then reverse. Compare the time to get moving and coast to a stop with Map View. Repeat at normal, double and triple speed.
2. Compare battery use over the same stretch of water with the same town weight. Check whether drifters are charging the battery. Watch for flicker, abrupt jumps or energy use after stopping.
3. Open the map while coasting. Check position, heading, revealed water and charge. Close it and check again. Test beside an island with a long walkway.
4. Listen for the existing movement sound. Watch for ripples along the bow, sides and attached walkways. Check the propeller from behind. These visuals require compatible components on the installed town model. Confirm they stop after travel.
5. Cross a biome line, hover a fish site, collect the last item and check the marker. Compare the location with the main map.

Include `Town physics:`, `Town steering:` and `Town effects:` lines from `MelonLoader/Latest.log` with your results. Check movement audio, propeller and wake separately. A named shaft should turn clockwise looking forward from behind the boat, then reverse when backing up. An animator may have no reverse control. If the propeller is unconfirmed, include the engine child names from the log. Foam uses a loaded boat wake material and fades over about 1.65 seconds. This is a surface effect and does not change wave physics. A movement error disables steering for the session.

### Starting crew

For eight drifters, set `StartingCharacters = 8`, apply and begin a **new game**. Drag the top scrollbar from **Crew 1–3 / 8** to **Crew 6–8 / 8** or use the mouse wheel. Scroll up to move left and down to move right, one drifter at a time. Close the skill list before scrolling the crew.

Each drifter keeps their own skill preference and reroll result. Selecting a skill biases the next reroll. Click **Reroll** to apply it. **Confirm Crew** starts with everyone regardless of which three are visible. At the default of three the screen stays unchanged. If the bar is missing with a larger crew, check `MelonLoader/Latest.log` for “Crew browser ready” or a preview error. If setup fails the mod falls back to automatic extras.

The tutorial uses its own profile pool and fills remaining slots. Existing saves keep their crew count.

Enter a whole number from 3 through 100. The default is 3. Invalid values fall back to 3. The upper bound guards against typing errors and has not been playtested. Starting food and fresh water scale automatically. Materials and housing stay the same. On upgrade the mod adds the missing setting once, keeping your other edits. Check the effective count in `MelonLoader\Latest.log`.

### Starting food and fresh water

Each starting drifter above three adds **two food items and two units of fresh water by default**. Adjust `FoodPerExtraDrifter` and `FreshWaterPerExtraDrifter` independently in `UserData/FlotsamMod.cfg`. Press Reload files after editing. Use whole numbers from 0 to 100. Zero disables just that bonus. Invalid values fall back to 2. The upper limit guards against accidental large item counts. High values can slow startup and overfill storage.

For eight drifters, five qualify for bonuses. Rates of 3 food and 1 fresh water add 15 food and 5 fresh water on top of the original supplies. This applies to new games and tutorials. Loading a save or rescuing someone later earns no bonus.

The mod uses the first food and looks for fresh water in the starting supplies. It prefers the water name or localization key and falls back to a single drinkable liquid when the name is unavailable. The bonus goes directly into the Townheart, even above its current capacity. For example, 50 original items plus 194 food gives 244/100. At 100/100 the Townheart is still full. At 99/100 one ordinary deposit fits. The mod offers unreserved overflow to the game's hauling system when compatible finished storage has room. At 30/20 water, a new empty tank with ten free spaces can receive up to ten units. A drifter needs time and access to collect them. Consumption can reduce that amount. The log line `Townheart Drink overflow offered for hauling` means the game saw a candidate. Check the tank to confirm delivery. Water tanks and dry storage track their limits independently. It never raises the storage limit.

The game saves the actual items. On reload, Epic 1.0.1f10 can log an over-capacity exception before restoring them. Back up saves and verify the count after reloading. The mod cannot recover undelivered items from 0.0.1.2. Look for `Starting food added` and `Starting fresh water added` in the log. If the mod cannot identify a supply or its destination is missing, it logs the problem and skips that bonus.

### Female-only drifters

Apply `FemaleOnly = false` on the Crew tab to use normal character generation. The save folder stays separate either way. Invalid or missing values disable the character patch and produce a warning. Remove the config while the game is closed to regenerate the default.

The patch covers human drifters created, rerolled or restored through AgentDescriptor, including profiles and forced backgrounds. Generated names, voices and appearance use game systems. Existing and scripted names stay intact. Fixed artwork, story text, animals and characters outside this system are unchanged. Saving a converted crew records the changes. Switching off the option does not undo earlier saves.

## Where are my saves?

The mod starts with a separate, empty library. Manual saves go under `UserData\FlotsamMod\Saves\<community>\`. Autosaves go in that community's `Autosaves` subfolder. The Load menu reads the same library.

- To bring over an existing community, close the game and **copy** its entire folder from `%USERPROFILE%\AppData\LocalLow\Pajama Llama Games\Flotsam\Saves` into the new Saves folder. Keep the original and avoid merging same-named communities.
- To return to the original library, close the game and remove the DLL. Back up the mod folder before reinstalling or moving the game. Store cloud sync for this location is unverified.
- For a first test, create a disposable community, reroll a drifter, save, wait for an autosave, restart and load both saves. Check the crew's portraits and voices.

For a bug report, include the storefront, game and mod versions, loader version, steps to reproduce, expected and actual behavior, and relevant log lines. Remove personal paths and identifiers. Keep game files out of issues and commits.

## Autosave history

Version 0.0.2.3 keeps daily autosaves in the Load menu regardless of the game's count limit. The game still owns save timing. Loading a community copies existing autosaves into `UserData/FlotsamMod/AutosaveHistory/<community>/`. The mod also archives successful autosaves and preserves a previous copy before replaying the same day. A filename suffix identifies file contents. Unchanged copies are reused. The archive is local and has no automatic cleanup. More files use disk space and may increase load times. Older mod versions may resume pruning the active folder.

To restore an archived day, close Flotsam. Back up the community folder. Copy the desired archived file into `UserData/FlotsamMod/Saves/<community>/Autosaves/` using its original name, for example `Autosave Day 74.fs`. If that name exists, move the current file to a separate safe location first. Retain the archive copy. Restart and select that day from Load.

Check MelonLoader/Latest.log for backup warnings. If the old file cannot be backed up before an overwrite, the mod skips the overwrite. Make a separate manual save and check free space, folder permissions and any file locks.
