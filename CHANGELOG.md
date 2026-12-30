# Changelog

## 0.0.2.3 — Daily autosave history (testing)

Keeps daily autosaves in the Load menu and stores additional local copies for replayed days.

- While this version is active, the two automatic cleanup routines ignore the autosave count limit. Manual deletion still works.
- Opening a town archives its existing autosaves. Successful new autosaves and previous versions of a replayed day are copied into `UserData/FlotsamMod/AutosaveHistory/<community>/`. Identical copies of the same file are deduplicated. Backups have no automatic cleanup. Monitor free disk space.
- Ctrl + Shift + F8 → Story now shows local town coordinates, map origin, global X and retained tile indices. The update leaves world positions and tile removal rules unchanged.

Back up your saves before testing. Deleted files cannot be recreated. [Restore instructions](https://github.com/Smario9000/Flotsam-Mod/blob/v0.0.2.3/GUIDE.md#autosave-history). Windows Mono preview. Simulated tests passed. In-game verification pending.

## 0.0.2.2 — Minimap island history (testing)

Fixes minimap history disappearing when the game shifts the map origin after travel and reload.

- Identify islands by tile index and local position. Read old notes using exact positions in the current and original map coordinates.
- Preserve unmatched journal entries. No game tasks, resources or story triggers are reset.
- Back up your save before updating. Load a copy, check known scouted islands, then save under a new name and reload. Older mod versions cannot read migrated journal keys. Keep the original backup if you plan to downgrade.

Windows Mono preview. Automated tests passed. In-game verification pending. Use the in-game updater or replace Mods/FlotsamMod.dll with the game closed. MelonLoader displays 0.0.2. The updater uses 0.0.2.2.

## 0.0.2.1 — Story diagnostics (testing)

- Inspect the current scenario, trigger conditions, pending dialogue, quests and radio research. Export a local report from the Story tab.
- [Re-arm a restored scout tower reveal](docs/Story.md) only after confirming a backup and checking the live event listeners.
- Use 0.0.2 in MelonInfo and 0.0.2.1 for the DLL and updater.

## 0.0.2.0 — Rectangular Wood Plazas and live settings

- Research Rectangular Wood Plazas above Simple Decorations for 5 Knowledge to unlock ten sizes, from 1×2 to 4×5. Decorations automatically turn to fit and stay on one plaza.
- Track fishing and salvage crews on the minimap. Island notes now travel with each save and can recover from matching external records.
- Each active watchtower after the first adds 125 units of detection radius by default. Adjust this and other settings with **Ctrl + Shift + F8**.
- Main-menu update checks, verified downloads, installer repair and startup confirmation are enabled again.

**Windows Mono, base game.** Back up your saves and configuration first. If you used a development build, close the game and manually replace the DLL in Mods once. Keep only one copy. Future updates can be downloaded from the main menu. Saves with custom plazas may require this version or newer.

[Installation and updates](https://github.com/Smario9000/Flotsam-Mod/blob/v0.0.2.0/GUIDE.md) · [Changelog](https://github.com/Smario9000/Flotsam-Mod/blob/v0.0.2.0/CHANGELOG.md)

## 0.0.1.16_hotfix-1 — Sailing with the minimap open

Corrected the release tag and DLL metadata for this same hotfix. Install manually once because earlier updaters skip tags with suffixes. The Windows file version stays at `0.0.1.16`. Product version, menu, log, backup names and installer confirmations use `0.0.1.16_hotfix-1`. The updater compares all four parts first, then compares the hotfix number numerically. A subsequent hotfix no longer consumes a feature version.

- A player reported hitches when moving with the chart zoomed in or out. Covering it or returning to zero helped. One log sample showed a 98.85 ms map peak and an 8 FPS low. The log cannot identify the exact operation responsible.
- The old redraw scanned and painted the chart in a single pass. Scans and terrain rows now yield between batches with a soft 2 ms target. The previous texture, heading and hover markers remain together until the replacement is ready. The final draw and texture upload can still exceed the target. Hiding the map or changing zoom cancels stale work.
- Wide views could repeatedly evict terrain samples from the fixed cache. Sample spacing now scales with the chart. Close views also use the incremental redraw path. Compare F8 readings along the same route in game before drawing conclusions about the speedup.
- Zero follows the game sight setting plus a fog margin. The closer limit stays at −3. The wider limit starts at +3 and grows by one per completed active tower. This replaces the symmetric tower requirement.
- Stopping previously released the propeller transform so the model could return to its starting pose. Keep applying the last shaft angle at idle and clear references on session change. Sound and wake still wind down separately.
- Moved classes and installer sources into feature folders under Classes. Updated the project and Windows workflow to follow the moves. No game files are required to build.

## 0.0.1.16 — Watchtower zoom and island completion

Published as build 0.0.1.17 because the updater requires a higher number than the previous hotfix.

1. The Hotfix 1 report passed 11 of 12 checks. T14 failed on the full map. The town journal previously relied on Unity mouse-enter events there. Also listen to WorldMap.TryReturnRaycastLandmark, which Flotsam uses to decide whether its movement cursor is over an island. Clear missed hits and preserve the inspection requirement.
2. Rural Ruins showed three completed rows, yet the tooltip listed two Bush Seeds and two Ficus Seeds. LandmarkActionSalvageUINew filters categories requiring special assignments or buildings. Apply that same filter. Follow the visible category checkmarks even when the parent action remains open. This also covers the last pickup after a tool unlock. A missing list or an unfinished separate objective still prevents an inferred green check. These changes only affect journal display.
3. Count WatchTower instances with IsEnabled so unfinished towers do not grant zoom. The initial scale is five world units per pixel. Each step out adds 25% of the base range. Steps in use the reciprocal scale. Apply the same projection to fog, biome edges, the distance ring and icons. Rescan on zoom and show the current step and limit.
4. Intercept wheel input at CameraZoomController.ZoomControls over the last visible chart rectangle. Leave camera interpolation intact. Clamp zoom after demolition. Prefer the closest inspected island in a cluster so neighboring lists do not merge.
5. Simulated checks covered camera input, finished and unfinished towers, removal, hidden rows, a tool unlock, the last pickup, pending objectives and map cursor entry and exit. Live Epic testing remains pending.

## 0.0.1.15 Hotfix 1 — Map reveal

The published DLL and updater tag retain build number `0.0.1.16` so existing installations can receive the fix.

1. The .15 journal asked Harmony for Categories on every unfinished visible action. A map reveal has no such property. Harmony logged the missing property before the null check could skip it. Resolve the property once on LandmarkActionSalvage and only read it for salvage actions. Other warnings remain enabled.
2. The reported extra task is a separate issue. A map reveal listens for RegionScouted while active. The region can already be scouted without the specific island action completing. Epic 1.0.1f10 RevealMap calls VoronoiWorldRegion.Scout, which also covers neighbors. Count an idle reveal as satisfied in the journal only if it has no project and every affected region is flagged Scouted. Keep other tasks intact. No changes to native flags, jobs or saves.
3. Show Reveal map for pending reveals and Map area already revealed for the covered case. Recheck known islands on full-map hover when loaded. A distant, unloaded island can still show the previous snapshot until revisited.
4. Simulations covered mixed tasks, unscouted neighbors, completed coverage, active reveals, pending projects and unrelated actions. The original island still needs an in-game check.

## 0.0.1.15 — Island journal

1. A scouted map symbol alone gives no evidence that the player inspected the island. Listen for a successful LandmarkPanel.Open. Require actual selection, a usable mooring point in boat range and an available action or completed island. Leaving the panel without dispatching anyone now gives a blue dot.
2. Compare the original category composition with the remaining goods. Use a dedicated InventoryAuditor because the native shortcut resets a shared counter. Include reserved items still at the site. A yellow dash indicates partial salvage. Completed scouting alone does not turn a site yellow.
3. Query the game's required item and cost for locked categories. Show an orange exclamation ahead of yellow when both apply. Preserve partial progress in the text. Wait for ActionsBehaviour.ReturnIsCompleted before awarding a green check, including non-salvage actions. Keep hidden scouting rewards private.
4. Attach details to the visible minimap marker and to native WorldMapLandmark hover. Cache the last known list before despawn. Keep the usual island silhouette, fog and compass. No hover handler grants a visit.
5. Capture the journal at save time and write only after a successful save. PlayerRunPersistentData can leave its ID unset, so distinguish community, slot type and name, then check the saved timestamp. Never change the game's save format. Old saves begin without recorded visits.
6. The .14 report confirms F7, the propeller direction and saved 2.35-second glide. Keep steering settings unchanged. Remaining bobber jitter, faint wake in both directions, sound audibility and acceleration feedback remain open. This release focuses on the island journal.
7. Offline tests exercise discovery gates, marker rendering, counts, tool precedence, completion, full-map hover, failed saves, stale timestamps and community isolation. Live Epic 1.0.1f10 testing is pending.

## 0.0.1.14 — Town supplies and raft wake

1. F7 gives ten food and ten fresh water per press during normal town play. The existing starter routine clears old overflow tracking when a new town begins. The hotkey calls only its individual item grants so it preserves both existing holds. Inventory.RestoreItem allows overflow without upgrading buildings. The hotkey is independent of arrow steering.
2. The underwater clip shows scenery changing during travel. In Epic 1.0.1f10, TerrainManager.OnTownheartMoved updates its coordinates and calls InitializeTileAtPosition across the grid. Pooling and selecting a replacement for every tile can swap models each steering step. Keep matching tiles and recheck regions about five times per second during continuous movement. Native map travel and camera shifts keep their usual behavior. This addresses repeated swaps. A remaining first-frame pop on returning from the map or an unrelated shader issue still needs a live check.
3. A salvage marker needs to follow its job location without rocking just because the town moved. Preserve wave height and vertical velocity. During steering, suppress lateral and rotational velocity outside the construction polygons. Give a small angular impulse on entry to the footprint, including walkways. This is a center-point approximation of contact. The native job and salvage logic still run.
4. The .13 wake only followed the engine. Sample outer edges of the assembled raft along both axes instead. Stagger the samples across moving frames and emit from up to 20 points per slice. Limit the emitter to 384 particles. Shrink and fade over 1.65 seconds because some materials may ignore alpha. This is visual foam using the game’s loaded material.
5. The .13 log identified TownHeart_Propellor_Big and a started sound, but the player could not confirm rotation or hear movement. Apply accumulated spin after animation and try the existing movement event without a positional source. Both changes need in-game testing.
6. The player preferred 2.25–2.35 seconds. Default to 2.3 for new settings and preserve saved F9 values. Leave speed, thrust and battery calculations unchanged for a controlled comparison.
7. Offline simulations cover refill past capacity, region swaps, hull sampling and walkway contact. They cannot verify rendering, sound or actual Unity physics.

## 0.0.1.13 — Town coasting and boat effects

1. The .12 checklist confirmed startup repair, console filtering, seaweed, wood and plastic. The player found the stop abrupt. Previous damping left roughly 2% of the initial speed after one second at normal speed in the recorded setup. Give town travel a separate 1.5-second default glide. F9 accepts decimal seconds from 0.1 through 10, saves the setting and shows remaining time. Integrate the speed curve over each frame to keep travel consistent. Charge for distance, including the glide. Preserve the original thrust and turn response.
2. The player reported flickering on the placed salvage marker. Epic 1.0.1f10 uses Marker.OnTownheartMoved with a separate physics controller. The floating-resource patch does not cover it. Retain buoyancy height and move the body with the marker on mod steering updates. Leave native radius and job calculations in place. The in-game result needs verification.
3. Earlier logs reported zero visual controls despite a successful FMOD start. Look for a named rotor below the engine and reverse it according to actual travel, falling back to native animator controls. Log child names if no rotor is identified. Check the game's movement event during extended travel and restart it if it finishes. Leave the engine's idle emitter alone.
4. Borrow a loaded BoatWakeController particle material for a separate bounded foam emitter. Sample water level, emit on actual travel, then let existing foam fade. Never move or restart other boats' emitters. Model names, visibility and audibility require a live game check. No game assets are distributed.
5. Local simulations cover decimal input, config preservation, timed glides at 30, 60 and 120 Hz, marker alignment and rotation sign. The old mixed-resource test is optional when several resources happen to appear together.

## 0.0.1.12 Hotfix 1 — Startup repair

1. A manual installation left Updates/Updater missing across restarts. Version .11 only unpacked the installer after a verified download. Run local repair immediately after console configuration, independently of GitHub checks.
2. Create missing Updates, Backups and Updater directories. Compare the helper to the bundled copy, including same-size corruption. Stage a replacement beside it and swap only when needed. Leave working files, backup history and restart signals alone.
3. Hold the updater lock during staging. On relaunch the previous helper waits for mod confirmation, so defer repair in two-second intervals for up to ten retries. Report actions under [Update] and warn on failure without blocking gameplay.
4. Local checks cover fresh startup, unchanged timestamps, missing or damaged files, lock contention, retry and preservation of existing backups. The earlier .12 test DLL requires manual replacement because its version is equal. Users on .11 can use the menu updater.

## 0.0.1.12 — Floating item test build

1. Seaweed flickered and jumped vertically during town steering in the player recording. Plastic and wood were comparison cases with no confirmed issue.
2. In Epic 1.0.1f10, each town reposition supplies spawn height to floating objects. Repeating this while driving can overwrite the previous wave calculation before the next one arrives. Preserve the last active buoyancy height for collectible and decorative items. For physics items, retain their current transform height.
3. Limit the correction to the mod's town movement call and restore normal behavior even if that call throws. Keep the game's horizontal coordinates, rotation, collection and drive-over behavior. No new collision rules or changes to steering speed.
4. Simulated checks cover positive and negative wave heights, both directions, both turns, inactive objects and exception cleanup. Live rendering and the cause of any remaining flicker still need a game test.

## 0.0.1.11 — Town minimap performance and updater backups

1. A player saw town view slow down after extended travel, especially with the minimap visible. The old biome dictionary packed X and Z into a long. XOR hashing can place many nearby coordinates in the same bucket. It also cleared all entries at 180,000 samples. Replace it with a fixed 256 × 256 grid. Each slot checks both coordinates before reuse. Tile changes invalidate cached biome types. No memory leak has been established.
2. Scan resources and fog meshes every half-second while visible. Skip distant meshes and stop sampling once fog reaches zero. Reproject stored markers on turns and travel up to ten times per second. Skip redundant redraws at anchor and rescan when the chart reopens. Resource amounts can trail by one scan. Camera, steering, battery and effects stay unchanged to isolate performance. The stationary propeller remains open.
3. Add the F8 counter and 15-second performance summaries. Simulated redraw timing improved in local checks. Actual FPS and long sessions need a game test.
4. Move console visibility into its own file. Split food and fresh water config reports so each can be filtered. Route failures through warnings and keep muted information in Latest.log. See the guide for file access fallback.
5. Replace random staging directories with Updates/Updater. Clear stale handshake files under a helper lock. Check installer bytes before rewriting. Archive the verified outgoing version before replacement, preserve distinct same-version copies, and retain the archive even if verification forces rollback. Import old backups and retire recognized completed work folders only. No automatic expiration of archived DLLs.
6. Local simulated tests cover stale pins, turning, depletion, reappearance, file-only output, per-setting filters, archive collisions, legacy import and earlier gameplay behavior. Windows automation checks the bundled installer with a stand-in game.

## 0.0.1.10 — Town steering and resource chart preview

1. The 0.0.1.9 footage showed the ocean sliding past the town in jumps. The old control loop repositioned it at most ten times per second and stopped as soon as the key was released. Integrate forward, reverse and turning velocities over elapsed time, with up to 60 world updates per second. Bound long frames so a loading stall cannot launch the town across a bay.
2. Epic 1.0.1f10's WorldMapTownheartPhycis2D supports MoveTo, Velocity and Force. Its body sleeps while the town is active. Helm reads the selected mode, map speeds, time scale and body settings to approximate its response. MoveTo uses real time, Velocity uses scaled time and Force accounts for mass, damping and the scaled physics interval. Ease instant changes for smoother starts and stops. Leave camera input alone. Exact parity needs a live comparison.
3. The reported battery flicker coincided with coarse movement steps. Charge Engine.ConsumeEnergy once per accepted displacement including coasting. Keep the game's weight, modifier, energy range and cooldown rules. Do not change the gauge, charging jobs or battery capacity. An independent gauge issue remains possible.
4. Sweep both raft and island corners between old and new poses so a turn in place also checks walkways. This approximates short arcs with line segments. Stop on blocked movement or view change. Keep the X/Z map handoff and scouting updates. Clear stale map velocity and pending distance to avoid a second charge.
5. WorldMapTownheart exposes MovingAudio. Play an independent instance during travel and stop it on exit. Check the actual town visual for compatible IsMoving and IsReversing animator controls and stopped wake particle systems. BoatWakeController expects a navigator on a separate boat. Leave it alone. The managed assembly cannot confirm which effects are wired to the town prefab. No forced propeller direction, hull rotation or imported effects.
6. Sample IRegion in world space under the existing fog. Tint biome types and draw white boundaries in explored water. Cache samples across turns, invalidating when tiles change. Keep landmarks and compass behavior. A private InventoryAuditor reads PointOfInterestSpawner.CountItems so hover totals include mixed and reserved stock. Refresh on the chart cycle, hide zero counts and show replenished sites. Letter codes and pollution indicators are best-effort classifications. Hover uses game item names.
7. Local checks covered movement profiles at several frame intervals, coasting, charge, reversing, a rotating walkway, position handoff, biome edges, fog, polluted fish, depletion, restocking and existing mod features. These use simulated game objects. See the [in-game checks](GUIDE.md#checking-town-travel) for remaining validation.

## 0.0.1.9 — Town travel hotfix and starting supply settings

1. A player on 0.0.1.8 could turn in town and travel on the map, but both forward and reverse failed in town. The log confirmed arrow steering was enabled. That build silently discarded blocked steps, so the exact cause in this save remains unconfirmed.
2. The old check borrowed the mouse route planner’s construction radius. A nearby island inside that radius could reject both directions even when the raft was clear. Town steering now uses the same construction outlines that WorldMapTownheartPhycis2D.AddConstruction supplies to the map colliders. Check moving raft corners against land and island corners against the raft, accounting for the tile offset. Check the destination in the X/Z plane before committing a step. This approximates collisions during translation while the map simulation sleeps. Use map mode for tight turns.
3. Log direction or blocking reason under `Town steering:` with a 15-second repeat limit. Keep the engine range, energy cost, map handoff and shared scouting updates. The player confirmed that the 0.0.1.8 minimap worked in town. Its display is unchanged.
4. For [issue #2](https://github.com/Smario9000/Flotsam-Mod/issues/2), replace the fixed two-unit multiplier with `FoodPerExtraDrifter` and `FreshWaterPerExtraDrifter`. Each defaults to 2 and accepts 0–100. Preserve the first three drifters’ base supplies. Add missing keys beside the crew count once while retaining comments and existing choices. Apply bonuses to new games and tutorials only. Keep overflow hauling independent for each hold.
5. Simulations covered forward and reverse beside a nearby island, a thin shoreline crossing a walkway, reversing away, stern contact, energy use, existing map synchronization, independent and zero bonuses, invalid rates and repeated config migration. The actual Epic save and live physics still need an in-game check.

## 0.0.1.8 — Town minimap and map position handoff

1. Add `TownMiniMap = true` to existing and new configurations. Draw a 320 × 296 chart at 1080p, scaled to the display above the bottom-right toolbar. The read-only chart refreshes up to ten times a second during continuous display. It does not activate the map camera or intercept clicks.
2. Read the actual DrifterOverview toggles. Its Minimized property stays true in Epic 1.0.1f10 and the default filter value can mean Morale before any click. Hide the chart while any visible filter is selected, including Homeless, health alerts and radio messages. Check for overlapping buttons and standard tooltip bounds, open panels, loading, hidden HUD and map transitions. Repaint from fresh data when the corner clears.
3. Use the Townheart rotation and WorldMapCompassPoint's serialized north rotation. Keep the bow up, rotate the compass and locations around it and show a numeric heading. The map border defines north as positive Z if the compass point is missing.
4. Read WorldMapFogOfWar's live vertex colors with tile offsets and the two triangles per grid cell. Keep missing areas fogged. Only show scouted landmark and flotsam markers outside opaque fog. Town steering continues to call WorldMap.UpdateScouting after travel even when the minimap is hidden. No additional discovery or save file is needed.
5. Address a reported snap back to an earlier location on opening the map. WorldMapTownheart.Teleport passed a 3D transform to a 2D body. The game's initialization uses X and Z and a negated yaw. Refresh the marker before map camera setup and synchronize the rigidbody, cached position and distance after the map physics component enables. Clear the old mouse target. Preserve turns made without travel when returning to town, leaving normal landmark landing adjustments to the game.
6. Simulated a nonzero Z coordinate, a turn, reopening the map, the distance counter, ten overview toggles, heading offsets, fog changes and marker filtering. The Windows build checks the update helper. In-game physics timing, HUD layout and fog appearance on Epic still need playtesting. Back up your save before testing travel.

## 0.0.1.7 — Browse the full starting crew and verify updates

1. Previously, a player starting with eight drifters could only customize three. The other five were generated during confirmation. Generate those five when CharacterSelector.Initialize finishes so every drifter can be reviewed before starting.
2. Epic 1.0.1f10 checks the prefab card count against the scenario. Each CharacterPreview also creates a camera and a 1024 × 1024 render texture. Keep the three native cards and move them through the roster using a top scrollbar or the wheel. Wheel up goes left and down goes right. An open preference list retains wheel control.
3. Save each descriptor, attribute bias and dropdown index separately because the dropdown filters the available skills. Refresh portraits, backgrounds and navigation without another random roll. Leave the original reroll odds intact. Confirming from any position restores the first three for the game's spawn loop, then adds the remaining selected descriptors before community projects start. Keep tutorials and existing saves separate.
4. For issue [#1](https://github.com/Smario9000/Flotsam-Mod/issues/1), check releases after MainMenu.Start completes on each visit. Discard results from a previous visit. Show the installed four-part version when current and distinguish a failed check from a successful one.
5. A player reported a restart without MelonLoader. [MelonLoader 0.7.5 LoaderConfig.Initialize](https://github.com/LavaGang/MelonLoader/blob/v0.7.5/MelonLoader/LoaderConfig.cs) disables loading when the child inherits MELONLOADER_LOADED. Clear that flag for the helper and relaunch. This is a possible cause of the report. Preserve the Epic and local launch routes. Require the expected version to acknowledge setup with the modded save directory ready. Log the route and warn after three minutes without confirmation. The helper bundled with the old version still handles the transition into this build.
6. Simulated eight individual rerolls, scrolling in both directions, confirming from the final three, menu re-entry and matching or mismatched startup acknowledgments. The Windows installer test uses a stand-in game with the loader flag set. Actual portrait rendering, wheel input, Epic launch and MelonLoader startup require an in-game test.

## 0.0.1.6 — Town steering and overflow hauling preview

1. On Epic 1.0.1f10 the normal town view disables WorldMap. Its physics component reads the arrow keys only while active. Hook WorldMapManager.Update, which runs in both views, and read the physical arrows in ordinary gameplay. Append `TownViewArrowKeys = true` once to existing configs. Set it to false to opt out.
2. Apply short forward, reverse and turn steps through World.RepositionTownheart. Use engine speeds and charge for accepted travel. Update the map marker, region and scouting. Keep pause, loading, panel, map transition and other movement locks. Check world bounds, obstacle segments and landmark clearance. The map’s continuous collision physics and close-range landmark adjustments are unavailable in this mode.
3. An eight-drifter test of 0.0.1.5 showed 30/20 water, no pickup at the yellow boat and two null-reference warnings a minute apart. The old log lacked a stack trace, so the failing call is unknown. The direct transfer loop would have skipped drifters even on success. Remove that loop and log full exceptions for hauling failures.
4. Let StorageResourceProvider offer food or drink from the overloaded hold to the game's hauling tasks. Check compatible finished storage, exclude assigned items and subtract pending pickups before offering another unit. The game handles reservation and delivery. Keep the ordinary export rules for all other items. Recheck overfull holds after loading a save.
5. Simulations covered 30/20 water, a ten-slot tank, canceled reservations, separate dry and liquid limits, config migration, turns, forward and reverse, low energy, bounds, obstacles, pause and map mode. Real crew scheduling, camera behavior, collision clearance and saving after travel still need testing in Flotsam.

## 0.0.1.5 — Main menu update check

1. Check the public releases API for Smario9000/Flotsam-Mod in a background task. GitHub’s latest stable endpoint would miss the project’s previews. Compare the four numeric components, skip drafts and ignore assets missing the expected name, URL or digest.
2. In Epic 1.0.1f10, MainMenu.Start returns an enumerator and waits for settings. Wait for that coroutine to finish and for LoadingScreen.IsLoading to clear before drawing the right-side button. Hide it when gameplay starts or the menu is destroyed.
3. A Windows Yes/No prompt identifies previews and explains the restart. Download only on Yes. Check the release size, SHA-256, assembly identity and version before asking the game to exit. Abandon the restart if the player leaves the menu.
4. UIManager.RestartGame only reloads the current scene. Use GameManager.QuitToDesktop and an embedded Windows helper so the process releases the DLL. Recheck the file after exit, replace it with a backup, then relaunch via the matching Epic catalog entry or the game executable. No old login arguments are forwarded.
5. Tested release selection, hotfix ordering, rejected hosts and digests, a real 0.0.1.4 download and embedded helper extraction. Added a Windows workflow test for cancellation, a locked mod file, backup and relaunch using a stand-in executable. Menu appearance and Epic authentication require an actual Flotsam test.

## 0.0.1.4 — Fresh water for larger crews

1. Applied the food rule to fresh water for normal and tutorial starts. Each drifter beyond three gets two of each. Loading a community does not trigger another grant.
2. Inspected Epic 1.0.1f10's Inventory.ReturnCorrectItemSubInventory. RestoreItem accepts an explicit destination, so ask the game to route each supply before adding it. Prefer a water key or asset name among starting drinks. Use a single drinkable liquid as a fallback and skip ambiguous choices.
3. Replaced the single tracked container with independent overflow tracking. Withdrawing food cannot open space in a full tank. Compatible new storage can absorb the excess of either supply. A missing tank leaves the food grant intact.
4. Offline checks included 194 extra units of each supply for 100 drifters, independent capacity limits, simulated reloads, transfer into new tanks and missing supply data. The installed game's starter assets and inventory behavior still need an in-game check.

## 0.0.1.3 — Temporary Townheart overflow

1. Replaced the in-memory food queue. In 0.0.1.2, leaving a session could lose undelivered rations. The grant now uses Inventory.RestoreItem to place the entire bonus in the Townheart after normal supplies. It keeps the real item count, weight, capacity and inventory notifications.
2. Inspected SubInventory.DecreaseItemCount in Epic 1.0.1f10. It marks space available after every withdrawal. Correct that flag for tracked overflow down to and including exact capacity. Below capacity the game handles ordinary deposits.
3. Use the actual storage capacity at runtime. Check every three seconds for compatible storage and transfer existing unreserved food up to the excess. Return a rejected transfer to the Townheart. No permanent storage upgrade or additional configuration.
4. SubInventoryPersistentData saves all items. Its Restore method logs an exception for an overfull inventory before restoring the items anyway. Keep the diagnostic visible. Recheck the Townheart after loading, even if the user has changed StartingCharacters to three.
5. Offline simulation checked 50 + 194 = 244/100, withdrawals through 100 and 99, a simulated reload, rejected transfers and two new stores accepting 100 and 44. The real game UI, save round trip and storage behavior still need a Windows test.

## 0.0.1.2 — Extra starting food and a fixed DLL name

1. Traced starting supplies to TownheartSelector.InitializeTownheart and ScenarioBase.SpawnTownheartAndStartingResources in Epic 1.0.1f10. Both use StartingResources. Editing its shared amounts could compound across new games or displace original supplies.
2. After normal or tutorial crew creation, grant two extra items for every starting drifter above three. Pick one positive-quantity Food entry using Item.Tags so a mix of food types does not multiply the bonus. No extra config entry is needed. Loading a save and rescuing people do not run the grant.
3. Community.SpawnItemToAvailableStorage reports an error when full. Check ReturnAvailableStorages first, retry outstanding items every three seconds and discard the pending count when the community changes. Only delivered food is saved. Log missing food and delivery errors without interrupting startup.
4. Publish FlotsamMod.dll and display FlotsamMod in MelonLoader. Keep the four-part number in the GitHub tag and assembly, file and product versions. Turn off the SDK revision suffix so Windows shows 0.0.1.2 without a commit hash. Remove previously numbered DLLs when upgrading.
5. Simulated normal and tutorial starts, multiple food entries, limited storage, retries, a community change and crews of 3, 4, 6, 7, 10 and 100. Checked the Windows version resource. Actual inventory behavior in Flotsam remains unverified.

## 0.0.1.1 — Configurable starting crew

1. Added `StartingCharacters = 3` to `UserData/FlotsamMod.cfg`. This is the total, including the three editable drifters. The old parser returned as soon as it found FemaleOnly. It now reads both settings in either order and appends a missing crew setting once without replacing existing comments or preferences.
2. Traced the Epic 1.0.1f10 startup path. StartingScenarioProperties defaults to three, and CharacterSelector.Initialize throws if that number differs from the preview array length. The separate StartingScenario count applies to debug runs. Neither field is a safe global override.
3. Kept the original cards and rerolls. NewGamePanel.StartGame now counts the selected previews and fills the gap with fresh AgentDescriptor.CreateInstance calls through AgentManager.SpawnStartingAgent before global projects and the panel-close event. This retains the normal spawn placement and respects FemaleOnly.
4. TutorialScenario uses a separate profile pool. Override its local count so its own routine fills the remaining slots. No patch touches the shared scenario asset, loaded crew counts, rescues or starting resources.
5. Three leaves both startup methods unpatched. Invalid values and counts outside 3–100 use three. The ceiling protects against accidental large loops. Practical limits depend on the game and available resources.
6. Offline Harmony tests covered an old config, repeated startup, invalid inputs, the default three, seven distinct characters before project setup and seven tutorial spawns. Existing save-path and gender checks also passed. Windows gameplay and large crews remain unverified.

## 0.0.1.0 — First gameplay build

The diagnostic and gameplay DLLs share the requested version. Use the `v0.0.1.0-gameplay` release and replace the old DLL. The weather scan has been retired.

### Character generation and configuration

1. Added `UserData/FlotsamMod.cfg`. Create it only when absent, read it on startup and default to `FemaleOnly = true`. A typo disables conversion for that launch while keeping the separate library.
2. Inspected Epic 1.0.1f10's AgentDescriptor, AgentProfile and DrifterAttributesEffectExtensions. Changing only GetRandomGender would miss forced backgrounds. Supply Female to SetGender after the background's decision, before the game selects a voice or generates a name.
3. Forced male backgrounds can specify a look. Ask SetLookProperties for a fresh female look and matching indices. Keep existing names, traits and story identity.
4. PersistentData.Restore writes stored properties directly. Refresh the voice and look for a male descriptor after restoration. Older AgentPersistentData restoration calls Initialize but overwrites the look later, so refresh that look after loading. Leave already female saved characters alone.

### Separate save library

1. Traced PlatformEpic, EpicUser, DefaultUser and PlayerRun. The game builds community paths by appending the name to the root. Preserve the trailing separator and let Flotsam handle file formats, compression, autosave rotation and loading.
2. Redirect the save root at its game call sites, including folder buttons and both legacy migration paths. Redirecting only new writes would leave Load browsing the original library. Changing Unity's global data folder would also move unrelated settings.
3. Check write access before installing redirects. On a patch error, roll back the affected patch group and log the error. Do not assume isolation after a startup error. Existing saves are never automatically imported.
4. Compiled against MelonLoader 0.7.3 and HarmonyX 2.10.2. Nine simulated checks using HarmonyX 2.16.1 covered config creation and persistence, save roots, migration and UI paths, disabled generation, forced backgrounds and three restoration cases. The Epic assembly supplied method signatures and field references. Windows gameplay, save round trips and loader compatibility still require in-game testing.

## 0.0.1.0 — Diagnostic preview, Epic files checked, in-game test pending

### Why this build exists

The Epic player reported 1.0.1F10 while Steam advertised weather in 1.1.0. Before patching any gameplay, we need the installed version and evidence of which systems are present. The first DLL therefore performs a read-only startup check.

### Investigation and decisions

1. Checked Pajama Llama's [Steam release notes](https://store.steampowered.com/news/app/821250/view/1852363463725159). The five zone names provided search terms. The notes describe Steam's update and leave Epic's installed content unresolved.
2. Tried to inspect both parts of the supplied archive. Each exceeded the workspace's 32 MiB transfer limit. At this point we had no readable assembly. Selected a provisional Windows Mono target and documented how to check the installation before attempting a launch.
3. Used MelonLoader's [UnityInformationHandler](https://github.com/LavaGang/MelonLoader/blob/v0.7.3/MelonLoader/InternalUtils/UnityInformationHandler.cs) for the product name and version. A case-insensitive product check avoids guessing the exact developer string. A different product name will suppress the report.
4. Chose one late startup scan so the game has time to load its assemblies. Report missing assemblies separately from a completed scan with zero results. Keep readable types if some dependencies fail to load.
5. Narrowed the search to weather and zone names. A plain substring search for rain would include terrain and training. Ignoring case and underscores catches variations such as Cold_Fog. Capping printed names at 30 keeps the log readable.
6. Used the [loader's semantic version field](https://github.com/LavaGang/MelonLoader/blob/v0.7.3/MelonLoader/Attributes/MelonInfoAttribute.cs) for 0.0.1 and retained the hotfix counter in the assembly, file version and startup message. This keeps hotfixes distinguishable even when the loader lists the same three numbers.
7. Restricted source tracking to an explicit list of project files. Keep game data, loader binaries, build outputs and logs outside source control. Distribute only the mod DLL as a release asset.

### Verification and follow-up

- Release compilation against MelonLoader 0.7.3 succeeded with zero errors and warnings. Verified assembly and file versions both read 0.0.1.0.
- Invoked the compiled matcher with ten synthetic inputs. All five zone examples and WeatherManager matched. Terrain, Training, empty and null inputs were rejected.
- The two smaller uploads resolved the transfer issue. Unity player metadata identifies Pajama Llama Games, Flotsam 1.0.1f10 and Unity 6000.3.28f1. The supplied Assembly-CSharp contains managed method bodies, supporting the Mono build choice.
- Ran the compiled matcher offline against the namespaces and names of all 3,634 type definitions in the Epic assembly. Zero matched. String searches also found no names for the five Steam zones. The acid rain camera profile in globalgamemanagers is a visual clue. FogController and fog of war are insufficient evidence of weather gameplay. No game code or assets are distributed.
- Kept the same DLL and version because the follow-up verified the original build without changing its behavior.
- Pending Windows test with the Epic base game. Load to the menu and compare the reported version and candidate list with the game's own version display. Investigate candidate usage before concluding that weather is playable.
- No Steam or DLC tests, gameplay patches or hotfixes yet.
