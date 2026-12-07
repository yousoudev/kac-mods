# Contour Wall Building

Select a stone or wooden castle block, press on an existing wall, then drag along the section you want to raise. Release to order one new block per blue-outlined tile. Another drag can raise the same section again.

## Controls

| Action | Result |
| --- | --- |
| Drag along a wall | Follows connected tiles around corners. Trace the desired side of a ring or the desired arm of a junction. |
| Drag back along the selection | Shortens the route. A full trip around a ring includes the starting tile once. |
| Hold either Ctrl key | Switches to the game's standard placement preview. Release Ctrl to resume contour building in the same drag. |
| Start on open ground | Uses standard building, including the game's usual drag behavior. |
| Cancel the build tool | Discards the preview and releases its reservations. |

The starting tile sets the height for the entire drag. A different height, an unsupported connection, an invalid placement or exhausted materials stops the buildable section. The remaining preview turns red. The game checks the blue-outlined section again when you release.

Bare gates connect along their wall axis. On the tested build, both gate types contribute six internal height units and a regular castle block contributes two. A bare gate therefore lines up with three wall layers. Stone-on-wood conversion is available through standard placement. Contour raising preserves the wooden layers.

## Installation

1. Close Kingdoms and Castles. In Steam, use **Manage → Browse local files** for the game.
2. Extract the release ZIP into `KingdomsAndCastles_Data/mods/`. Create `mods` if needed. The resulting path should be `KingdomsAndCastles_Data/mods/ContourWallBuilding/info.json`.
3. Start the game and select a castle block. The hint above the city name shows the current mode.

The Windows Steam build supplies Harmony, Unity UI, TextMesh Pro and I2 Localization. The native mod loader compiles the included C# sources at startup. Keep the `src` folder alongside the metadata. The ZIP also includes the compiled DLL from the same source. To uninstall, close the game and remove the `ContourWallBuilding` folder. Existing walls and queued blocks are ordinary game buildings.

## Compatibility and verification

Tested on Windows Steam build **26854949**, Unity **2019.4.41f2**, with mouse and keyboard placement. The hint has English and Dutch text, with English fallback. Controller and VR placement use the game's standard behavior.

- **Route tests** cover straight walls, L and zigzag routes, backtracking, branch changes, partial and complete rings, disconnected tiles and a 9,361-tile contour.
- **Automated in-game tests** loaded a copy of an existing kingdom, queued new walls, raised an L twice, encountered a height break, reached the wooden height limit, raised a wall over a gate and changed the underlying world before confirmation. They also exercised the live mode switch, exact material costs, a competing resource reservation, cancellation and gold accounting. A separate game process loaded the raised wall after uninstalling the mod.
- **HUD tests** checked the tooltip bounds at 1280×720 and 1600×900 with two UI scale settings.
- **Outline regression test** checks the rendered-frame highlight color of every tile as a mixed blue/red selection grows, shrinks and stays under a stationary cursor.
- **Large-city test** traced 256 actual building previews in order. Each stayed invalid beyond the first tile rejected by the game's terrain rules.
- **Manual coverage** remains for the physical left and right Ctrl keys during a mouse drag, ultrawide displays and other game builds. The route benchmark measures selection logic. Rendering many thousands of simultaneous building previews has not been benchmarked.

## Building from source

With PowerShell 7 and a .NET SDK installed, run this from the repository root. Set the game path to your installation.

```powershell
./mods/ContourWallBuilding/build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Kingdoms and Castles' -Test -Package
```

The script compiles against the game's own managed assemblies, runs the standalone route tests and writes the installable ZIP to `artifacts/ContourWallBuilding/`. Its package allowlist includes the mod, metadata, install instructions and license.

The route extends from the last traced tile. Skipped cursor cells use a breadth-first search over four-way wall connections. The preview uses the game's stack height, ghost placement, material accounting and validation. Confirmation hands the still-valid, affordable prefix to the original placement routine. The mod stores selection state only for the current drag.
