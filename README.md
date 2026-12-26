# Flotsam Mod

**0.0.1.0 · Windows diagnostic preview** for Flotsam by Pajama Llama Games. This MelonLoader mod logs the game version and looks for weather-related type names once at startup. It makes no gameplay or save changes.

**Base game only. The maintainer does not own the DLC.** DLC content and compatibility have not been tested.

| Store | Version and evidence |
| --- | --- |
| [Epic Games Store](https://store.epicgames.com/p/flotsam-266287) | Confirmed **1.0.1f10** on Unity **6000.3.28f1**. The supplied managed assembly supports targeting Mono. An in-game test is pending. |
| [Steam](https://store.steampowered.com/app/821250/Flotsam/) | The [1.1.0 announcement](https://store.steampowered.com/news/app/821250/view/1852363463725159) introduced Freezing Winds, Cold Fog, Heavy Rain, Tropical Rain and Heatwave. A [1.1.0f1 hotfix](https://store.steampowered.com/news/app/821250/view/1852363463741214) followed. Steam compatibility is untested. |

### Does the Epic build include the Weather Update?

We found no evidence of the five 1.1.0 zones in the supplied Epic files. The mod's matcher returned zero hits across 3,634 type definitions in `Assembly-CSharp.dll`. We also searched strings in that assembly and `globalgamemanagers`. An **acid rain** camera profile, fog rendering and fog of war are present. A camera profile alone cannot tell us whether acid rain occurs during play. Other assemblies and assets remain unexamined.

[Download the 0.0.1.0 DLL](https://github.com/Smario9000/Flotsam-Mod/releases/download/v0.0.1.0/FlotsamMod-0.0.1.0.dll) · [Detailed changelog](CHANGELOG.md)

## Install on Windows

1. Launch the unmodified game once, then close it. In Epic's Library, open the game's **… → Manage** menu and use the folder icon to locate the installation.
2. This DLL targets Unity Mono. Check for `Flotsam_Data\Managed\Assembly-CSharp.dll`. If you see `GameAssembly.dll` and `il2cpp_data` instead, stop here. That layout needs a separately verified IL2CPP build.
3. Install the [Microsoft Visual C++ 2015–2022 redistributable](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist) for the game's architecture. Use the official [MelonLoader installer](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.3), select `Flotsam.exe` and install 0.7.3, the API version used for compilation. See the [loader instructions](https://github.com/LavaGang/MelonLoader#readme) for prerequisites and troubleshooting.
4. Start Flotsam through Epic, reach the menu, then exit. Confirm that MelonLoader created `Mods` and `MelonLoader\Latest.log` beside the executable. Resolve any loader errors before adding the mod.
5. Place one copy of `FlotsamMod-0.0.1.0.dll` in `Mods`. Published builds belong under [Releases](https://github.com/Smario9000/Flotsam-Mod/releases). Remove older copies first. To uninstall, close the game and remove the mod DLL.
6. Relaunch and check `MelonLoader\Latest.log` for `Mod 0.0.1.0 | Flotsam`. No key combination or save is needed. If the loader lists the mod but this line is missing, check the game's product name in the log. The scan runs only for Flotsam.

## Read the diagnostic output

The scan checks loaded `Assembly-CSharp` type names for weather and the five zone names. It prints up to 30 candidates and a total. A match could be unused code. Zero matches can miss other assemblies, data assets or different naming. A partial scan omits unreadable types. A skipped scan gives no evidence either way.

For a bug report, include the storefront, game and mod versions, loader version, steps to reproduce, expected and actual behavior, and relevant log lines. Remove personal paths and identifiers. Keep game files out of issues and commits.

## Build and versioning

With the .NET 8 SDK and NuGet access, run `dotnet build -c Release` from the repository root. Copy only `bin/Release/net472/FlotsamMod.dll` and rename the copy to include the four-part version. The project references MelonLoader at compile time. No game files are required to build.

| Field | When to advance it |
| --- | --- |
| X | Full stable milestone. 1.0.0.0 means the planned feature set is complete. |
| Y | Large feature or repair milestone. 0.1.0.0 means substantial stabilization, with bugs still possible. |
| Z | Regular stable update with accumulated fixes. The first build is 0.0.1.0. |
| A | Urgent hotfix to that version, starting with 0.0.1.1. |

Reset lower fields when advancing a higher one. Keep X.Y.Z in MelonInfo and X.Y.Z.A in the project, DLL filename, startup log and release tag. Record the problem, evidence, attempts, fix, tests and open questions in the [changelog](CHANGELOG.md). See [LICENSE](LICENSE) for the MIT license covering this mod.
