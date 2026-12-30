# FlotsamMod 0.0.2.1 | Story recovery test

Close Flotsam. Copy your save outside the game folders and keep your old DLL outside Mods. Replace Mods/FlotsamMod.dll with the test DLL. Keep only one copy in Mods. MelonLoader shows 0.0.2. The DLL, updater and mod startup log use 0.0.2.1. Automatic update checks remain enabled.

1. Load a separate copy of the affected town. Open Map View, stop moving and let any dialogue finish.
2. Press **Ctrl + Shift + F8 → Story → Export report**. Find the timestamped Story-*.txt in the game's UserData folder. Exports contain gameplay state and recent observations across this session. A report cannot restore a save.
3. If the retry is unavailable, check the status and share the report. If it says the reveal has not fired, try entering a region with a scouting landmark in Map View. If the dialogue handler is listening, finish any active conversation.
4. If **Re-arm tower reveal** is enabled, click it and confirm your backup within 15 seconds. A second report is written before the retry. Close the menu and cross a region boundary in Map View into a region with a scouting landmark. Keep the map open through the camera pan and let any dialogue finish. Avoid saving or reloading in the middle. Autosaves can persist the change.
5. Export again in the same session. Compare scenario, trigger index, fired flag, listeners, and quest counts. A new scenario or step indicates progress. The technician may still require later story tasks. If nothing advances, keep both reports and return to your untouched backup before further experiments.

## What the code supports

In the supplied Assembly-CSharp.dll, ScenarioBase.Start subscribes to region entry. StartingScenario.OnStart restores the saved step. StartingScenario.OnRegionEntered calls TryTrigger for TriggerableScoutTowerReveal. Its Trigger checks the current region for a scouting landmark. There is no starting-coordinate test in this path. Conditions on the live trigger can still restrict it.

A successful one-time trigger records WasTriggered, and the starting scenario switches from region entry to DialogueEnded. The latter callback normally advances the sequence. ScenarioBase.PersistentData.RestoreTriggerables can restore the fired flag without the temporary dialogue callback. A reload in this interval can leave a fired step that rejects further attempts.

A second possibility involves RevealSpawnerEvent.Dispatch and WorldMap.RevealLandmark. A fresh dialogue reveal can have OpenMapIfInactive false. An inactive map can then dispose of the event without starting the reveal routine. The report records map state on reveal, region entry, routine completion and the tower dialogue callback after the Story tab is first opened. Sampled observations can miss short transitions. Neither explanation is proven for an earlier session.

Retry requires the exact restored starting step, a fired nonrepeatable tower reveal, its region listener present, its completion listener absent, an idle map, no queued or active dialogue and no active load or save. The action rechecks state and calls ScenarioTriggerableBase.Reset on that one live instance. It leaves other triggers, quests and research alone. It never teleports the town, dispatches artificial events or grants a specialist. Further progression uses the normal game rules. This build has not been tested inside Flotsam.
