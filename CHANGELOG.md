# Changelog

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
