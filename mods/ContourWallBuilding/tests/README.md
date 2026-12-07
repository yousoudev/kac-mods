# Running the game checks

`build.ps1 -Test` runs the standalone graph tests. `GameChecks.cs` is a separate, opt-in test mod for the Windows Steam player. It drives the game's placement methods, substitutes tile locations and the Ctrl state, and reads the resulting previews, resource counts and placed buildings.

1. Install the packaged Contour Wall Building mod. Copy only `GameChecks.cs` into a separate local mod directory named `ContourWallBuildingLocalTests`.
2. Create a scratch directory and copy an existing save's `world` file to `fixture/world` inside it. The fixture needs a keep, an owned clear 4×4 area and resource stores. The tests modify the in-memory copy.
3. With Steam running and the game closed, set `KAC_CONTOUR_TEST_DIR` to the absolute scratch path in the launching process. Set `SteamAppId` to `569480` and start `KingdomsAndCastles.exe` from the installation directory. Use `-screen-fullscreen 0 -screen-width 1280 -screen-height 720` for the two HUD checks.
4. Read `ContourWallBuildingLocalTests/output.txt` through the line `Test session ended.`. A successful run writes HUD screenshots and a raised-wall save under the scratch directory. Close the game.
5. Move the production mod outside the local mods directory. Set `KAC_CONTOUR_RELOAD=1` and set `KAC_CONTOUR_EXPECT` to the comma-separated coordinates and height from the `Reload tile` log line. Relaunch with the same scratch directory and check for the successful reload message.
6. Close the test session, remove the test mod and restore the production mod. The installation ZIP excludes both test programs.
