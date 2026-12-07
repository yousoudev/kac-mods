// Install as a SEPARATE local test mod. Inert unless the launching process
// specifies a scratch directory containing a copy of an existing save.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets.Code;
using Harmony;
using UnityEngine;

namespace ContourWallBuildingTests
{
    public sealed class GameChecks : MonoBehaviour
    {
        private static Vector3 pointer;
        private static bool standard;
        private string directory;
        private KCModHelper log;
        private int stage;
        private Cell origin;
        private Building stone, wood, gate;
        private PlacementMode mode;
        private float oldScale;
        private float loadedAt;
        private bool outlinesChecked;

        public void SceneLoaded(KCModHelper helper)
        {
            directory = Environment.GetEnvironmentVariable("KAC_CONTOUR_TEST_DIR");
            log = helper;
        }

        private void LateUpdate()
        {
            if (string.IsNullOrEmpty(directory) || stage < 0 || GameState.inst == null ||
                GameState.inst.CurrMode == null) return;
            try
            {
                if (stage == 1 && Time.realtimeSinceStartup - loadedAt < 8f) return;
                if (stage == 3 && !outlinesChecked) return;
                if ((stage == 3 || stage == 5 || stage == 11 || stage == 13 || stage == 15 || stage == 17) &&
                    Time.realtimeSinceStartup - loadedAt < 2f) return;
                if (stage++ == 0)
                {
                    bool reload = Environment.GetEnvironmentVariable("KAC_CONTOUR_RELOAD") == "1";
                    LoadSave.LoadAtPath(directory + (reload ? "/raised" : "/fixture"), "world");
                    GameState.inst.SetNewMode(GameState.inst.playingMode);
                    SpeedControlUI.inst.SetSpeed(0);
                    if (reload)
                    {
                        string[] values = Environment.GetEnvironmentVariable("KAC_CONTOUR_EXPECT").Split(',');
                        Cell tile = World.inst.GetCellData(int.Parse(values[0]), int.Parse(values[1]));
                        Check(tile.CurrentStackHeight() == int.Parse(values[2]) &&
                            tile.TopStructure.UniqueName == World.castleblockName, "raised wall survives reload without the mod");
                        Finish();
                        return;
                    }
                    Check(Player.inst.keep != null, "existing save loaded with mod");
                    loadedAt = Time.realtimeSinceStartup;
                    return;
                }
                if (stage == 2) { Run(); StartCoroutine(CheckOutlineFrames()); loadedAt = Time.realtimeSinceStartup; }
                if (stage == 4)
                {
                    CheckHint();
                    ScreenCapture.CaptureScreenshot(directory + "/hud-small.png");
                    loadedAt = Time.realtimeSinceStartup;
                }
                if (stage == 6)
                {
                    oldScale = Assets.Settings.inst.UIScale;
                    Assets.Settings.inst.UIScale = oldScale > 0.5f ? 0f : 1f;
                    Screen.SetResolution(1600, 900, false);
                    AccessTools.Method(typeof(GameUI), "UpdateCanvasScalers").Invoke(GameUI.inst, null);
                    loadedAt = Time.realtimeSinceStartup;
                }
                if (stage == 12)
                {
                    CheckHint();
                    ScreenCapture.CaptureScreenshot(directory + "/hud-large.png");
                    loadedAt = Time.realtimeSinceStartup;
                }
                if (stage == 14)
                {
                    Assets.Settings.inst.UIScale = oldScale;
                    Screen.SetResolution(1280, 720, false);
                    AccessTools.Method(typeof(GameUI), "UpdateCanvasScalers").Invoke(GameUI.inst, null);
                    standard = true;
                    loadedAt = Time.realtimeSinceStartup;
                }
                if (stage == 16)
                {
                    CheckHint();
                    ScreenCapture.CaptureScreenshot(directory + "/hud-standard.png");
                    loadedAt = Time.realtimeSinceStartup;
                }
                if (stage == 18)
                {
                    mode.AbortPlacement(true);
                    standard = false;
                    SaveRaised();
                    ProfileLongDrag();
                    Finish();
                }
            }
            catch (Exception error) { log.Log("FAIL " + error); Finish(); }
        }

        private void Run()
        {
            stone = Prefab(World.castleblockName);
            wood = Prefab(World.woodcastleblockName);
            gate = Prefab(World.gateName);
            log.Log("StackHeight stone=" + stone.StackHeight + ", wood=" + wood.StackHeight +
                ", gate=" + gate.StackHeight + ", wood gate=" + Prefab(World.woodengateName).StackHeight);
            origin = FindSite();
            Cam.inst.SetTrackingPos(origin.Center);
            mode = GameUI.inst.CurrPlacementMode;
            var harness = HarmonyInstance.Create("ContourWallBuilding.Tests");
            Patch(harness, AccessTools.Method(typeof(PlacementMode), "GetCursorPos"), "Point");
            var hook = harness.GetPatchInfo(AccessTools.Method(typeof(PlacementMode), "Update"))
                .Prefixes.Single(p => p.owner == "ContourWallBuilding");
            Type drag = hook.patch.DeclaringType.Assembly.GetType("ContourWallBuilding.WallDrag", true);
            Patch(harness, AccessTools.Method(drag, "StandardHeld"), "Control");
            Player.inst.SetCreativeModeOption(Player.CreativeOptions.MustBuildInTerritory, false);
            Player.inst.SetCreativeModeOption(Player.CreativeOptions.BuildForFree, true);
            AccessTools.Field(typeof(Player), "focusedLandMassIdx").SetValue(Player.inst, origin.landMassIdx);
            GameUI.inst.SetLastHeldBuildingLandMass(origin.landMassIdx);
            Player.inst.resourcesPerLandmass[origin.landMassIdx] = Player.inst.CountResources(origin.landMassIdx);
            Cell a = At(0, 0), b = At(1, 0), c = At(2, 0), d = At(2, 1);
            Begin(stone, a);
            Target(c);
            Check(mode.AcceptPlacement() && a.TopStructure != null && b.TopStructure != null &&
                c.TopStructure != null, "new wall uses original drag placement");
            Place(stone, d);
            int h = stone.StackHeight;
            Begin(stone, a);
            Target(d);
            Check(mode.PlacementCount() == 4 && Flags().All(v => v), "L preview follows four wall tiles");
            standard = true;
            mode.Update();
            Check(!(bool)AccessTools.Method(drag, "IsPreview").Invoke(null, new object[] { mode }) &&
                mode.PlacementCount() > 0, "standard mode hands the live drag back to vanilla");
            standard = false;
            mode.Update();
            Check(mode.PlacementCount() == 4 && Flags().All(v => v), "contour preview restored during same drag");
            Check(mode.AcceptPlacement() && a.CurrentStackHeight() == 2*h && b.CurrentStackHeight() == 2*h &&
                c.CurrentStackHeight() == 2*h && d.CurrentStackHeight() == 2*h, "one normal construction order per L tile");
            Begin(stone, a); Target(d);
            Check(mode.AcceptPlacement() && a.CurrentStackHeight() == 3*h && !a.TopStructure.IsBuilt(),
                "second drag raises one more level and preserves construction time");
            Place(stone, b);
            Begin(stone, a); Target(d);
            Check(string.Join(",", Flags()) == "True,False,False,False", "height barrier invalidates remainder");
            Check(mode.AcceptPlacement() && a.CurrentStackHeight() == 4*h && d.CurrentStackHeight() == 3*h,
                "only the buildable prefix was placed");
            Cell ga = At(0, 2), gb = At(1, 2), gc = At(2, 2);
            Building placedGate = Place(gate, gb);
            placedGate.transform.GetChild(0).rotation = Quaternion.identity;
            for (int i = 0; i < gate.StackHeight; i += h) { Place(stone, ga); Place(stone, gc); }
            Begin(stone, ga); Target(gc);
            Check(mode.PlacementCount() == 3 && Flags().All(v => v) && mode.AcceptPlacement() &&
                gb.CurrentStackHeight() == gate.StackHeight + h, "equal-height gate accepts a normal block");
            Begin(stone, ga); Target(gc);
            Place(stone, gb);
            Check(mode.AcceptPlacement() && gc.CurrentStackHeight() == gate.StackHeight + h,
                "world change at confirmation cuts the route");

            Cell timber = At(3, 3);
            Place(wood, timber);
            Begin(stone, timber);
            Check(!mode.AcceptPlacement() && timber.TopStructure.uniqueNameHash == World.woodcastleblockHash,
                "raising with stone cannot replace wood");
            mode.AbortPlacement(true);
            for (int i = 0; i < 12; i++)
            {
                Begin(wood, timber);
                if (!mode.AcceptPlacement()) break;
            }
            Check(World.inst.CanPlace(mode.GetHoverBuilding()) == PlacementValidationResult.WoodCastleWallLimit,
                "native wooden height limit");
            mode.AbortPlacement(true);
            MoneyChecks();
            MaterialChecks();
            Begin(stone, a);
        }

        private IEnumerator CheckOutlineFrames()
        {
            var ghosts = (List<Building>)AccessTools.Field(typeof(PlacementMode), "buildings").GetValue(mode);
            var currentColor = AccessTools.Field(typeof(Assets.ObjectHighlighter), "currOutlineColor");
            var endOfFrame = new WaitForEndOfFrame();
            yield return endOfFrame;
            float started = Time.realtimeSinceStartup;
            int frames = 0;
            do
            {
                // Extend and retract a mixed route, then hold past two validation intervals.
                int z = frames == 1 ? 1 : 0;
                pointer = At(2, z).Center;
                yield return endOfFrame;
                try
                {
                    if (ghosts.Count != 3 + z) throw new Exception("Unexpected route length " + ghosts.Count);
                    for (int i = 0; i < ghosts.Count; i++)
                    {
                        int expected = i < 2 ? 1 : 2;
                        int actual = (int)currentColor.GetValue(ghosts[i].highlight);
                        if (actual != expected) throw new Exception("Outline on tile " + i + " in frame " + frames +
                            " was " + actual + ", expected " + expected);
                    }
                }
                catch (Exception error) { log.Log("FAIL " + error); Finish(); yield break; }
                frames++;
            } while (frames < 6 || Time.realtimeSinceStartup - started < 0.75f);
            log.Log("PASS blue and red outlines retained in all " + frames + " rendered frames while extending, retracting and holding");
            outlinesChecked = true;
        }

        private void MaterialChecks()
        {
            Cell a = At(0, 3), b = At(1, 3), c = At(2, 3);
            int height = a.CurrentStackHeight(), land = a.landMassIdx;
            Player.inst.SetCreativeModeOption(Player.CreativeOptions.BuildForFree, false);
            ResourceAmount unit = stone.GetCost(Player.inst.PlayerLandmassOwner);
            Check(unit.Get(FreeResourceType.Stone) > 0, "standard stone wall has a material cost");
            foreach (FreeResourceType t in new[] { FreeResourceType.Stone, FreeResourceType.Tree })
                SetStock(t, 3 * unit.Get(t));
            Begin(stone, a); Target(c);
            Check(Flags().All(v => v) && mode.GetPlacementCost() == unit * 3, "exact native material budget in preview");
            Place(stone, At(3, 0));
            Check(mode.AcceptPlacement() && a.CurrentStackHeight() == height + stone.StackHeight &&
                b.CurrentStackHeight() == a.CurrentStackHeight() && c.CurrentStackHeight() == height &&
                Player.inst.CountResources(land).Get(FreeResourceType.Stone) == 0,
                "another order reserves materials before release; only two tiles confirmed");
            SetStock(FreeResourceType.Stone, unit.Get(FreeResourceType.Stone) * 2);
            SetStock(FreeResourceType.Tree, unit.Get(FreeResourceType.Tree) * 2);
            Begin(stone, a); Target(b);
            Check(mode.AcceptPlacement() && a.CurrentStackHeight() == height + 2 * stone.StackHeight &&
                b.CurrentStackHeight() == a.CurrentStackHeight() &&
                Player.inst.CountResources(land).Get(FreeResourceType.Stone) == 0, "exact materials fund both orders once");
            Player.inst.SetCreativeModeOption(Player.CreativeOptions.BuildForFree, true);
        }

        private void SetStock(FreeResourceType type, int target)
        {
            int land = origin.landMassIdx;
            int excess = Player.inst.CountResources(land).Get(type) - target;
            var stores = FreeResourceManager.inst.GetResourceStorageListFor(land);
            for (int i = 0; excess > 0 && i < stores.Count; i++)
            {
                var storage = stores.data[i];
                int take = Math.Min(excess, Math.Max(0, storage.StoredPublicResources().Get(type)));
                if (take > 0) storage.RemoveResources(ResourceAmount.Make(type, take));
                excess -= take;
            }
            if (excess < 0)
            {
                var loose = FreeResourceManager.inst.GetPrefabFor(type).CreateResource(origin.Center, land);
                loose.currAmount = -excess;
            }
            Check(Player.inst.CountResources(land).Get(type) == target, "fixture stock of " + type + " = " + target);
        }

        private void MoneyChecks()
        {
            // A controlled gold price also exercises the native preview ledger.
            // Ordinary wall materials and unpaid earlier projects are counted by CountResources.
            Cell a = At(0, 3), b = At(1, 3), c = At(2, 3);
            Place(stone, a); Place(stone, b); Place(stone, c);
            var costField = AccessTools.Field(typeof(Building), "Cost");
            ResourceAmount original = (ResourceAmount)costField.GetValue(stone);
            int oldGold = Player.inst.PlayerLandmassOwner.Gold;
            Player.inst.SetCreativeModeOption(Player.CreativeOptions.BuildForFree, false);
            costField.SetValue(stone, ResourceAmount.Make(FreeResourceType.Gold, 5));
            try
            {
                Player.inst.PlayerLandmassOwner.Gold = 10;
                Begin(stone, a); Target(c);
                Check(string.Join(",", Flags()) == "True,True,False" &&
                    mode.GetPlacementCost().Get(FreeResourceType.Gold) == 10, "insufficient budget reserves two segments");
                mode.AbortPlacement(true);
                Check(Player.inst.PlayerLandmassOwner.Gold == 10, "cancel refunds reservations exactly once");
                Player.inst.PlayerLandmassOwner.Gold = 15;
                Begin(stone, a); Target(c);
                Check(Flags().All(v => v) && mode.GetPlacementCost().Get(FreeResourceType.Gold) == 15 &&
                    mode.AcceptPlacement() && Player.inst.PlayerLandmassOwner.Gold == 0, "exact budget commits three segments");
            }
            finally
            {
                costField.SetValue(stone, original);
                Player.inst.PlayerLandmassOwner.Gold = oldGold;
                Player.inst.SetCreativeModeOption(Player.CreativeOptions.BuildForFree, true);
            }
        }

        private void CheckHint()
        {
            Canvas.ForceUpdateCanvases();
            var title = GameUI.inst.islandInfoUI.regionTitleBar;
            Tooltip hint = title.GetComponentsInChildren<Tooltip>(true)
                .First(t => t.name == "ContourWallBuilding Mode");
            var bounds = new Vector3[4];
            hint.rt.GetWorldCorners(bounds);
            var name = new Vector3[4];
            ((RectTransform)title.transform).GetWorldCorners(name);
            Canvas canvas = hint.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, bounds[0]);
            Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, bounds[2]);
            Vector2 titleTop = RectTransformUtility.WorldToScreenPoint(camera, name[1]);
            Check(hint.isActiveAndEnabled && !string.IsNullOrEmpty(hint.tipText.text) && lower.y > titleTop.y &&
                lower.x >= 0 && lower.x < Screen.width / 4 && lower.y < Screen.height / 2 &&
                upper.x <= Screen.width && upper.y <= Screen.height,
                "HUD bounds above city name at " + Screen.width + "x" + Screen.height + ", UI scale " + Assets.Settings.inst.UIScale);
        }

        private void SaveRaised()
        {
            log.Log("Reload tile " + origin.x + "," + origin.z + "," + origin.CurrentStackHeight());
            var thread = LoadSave.Save(directory + "/raised");
            thread.Join();
            log.Log("Save writer completed.");
        }

        private void ProfileLongDrag()
        {
            // Build ordinary one-layer walls on open land in the disposable world.
            var chain = new List<Cell>();
            var visited = new HashSet<Cell>();
            for (int z = 2; z < World.inst.GridHeight - 2 && chain.Count == 0; z++)
                for (int x = 2; x < World.inst.GridWidth - 2 && chain.Count == 0; x++)
                    FindChain(World.inst.GetCellData(x, z), visited, chain);
            Check(chain.Count == 256, "large-city fixture contains a continuous 256-tile route");
            foreach (Cell cell in chain) Place(stone, cell);
            Begin(stone, chain[0]);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 1; i < chain.Count; i++) Target(chain[i]);
            watch.Stop();
            var ghosts = (List<Building>)AccessTools.Field(typeof(PlacementMode), "buildings").GetValue(mode);
            int bad = Flags().IndexOf(false);
            if (bad >= 0)
            {
                Cell tile = ghosts[bad].GetCell();
                log.Log("First blocked preview " + bad + " at " + tile.x + "," + tile.z +
                    " height=" + tile.CurrentStackHeight() + " native=" + World.inst.CanPlace(ghosts[bad]) +
                    " focused=" + Player.inst.FocusedLandMass + " start=" + chain[0].landMassIdx);
            }
            Check(ghosts.Select(g => g.GetCell()).SequenceEqual(chain), "256 real wall previews in cursor order (" + ghosts.Count + ")");
            bool nativePrefix = true;
            for (int i = 0; i < ghosts.Count; i++)
            {
                nativePrefix &= World.inst.CanPlace(ghosts[i]) == PlacementValidationResult.Valid;
                if (Flags()[i] != nativePrefix) throw new Exception("Preview disagrees with native placement at index " + i);
            }
            Check(true, "256-tile preview matches native terrain restrictions through the first blocked tile");
            log.Log("256-tile incremental preview, including native ghost creation: " +
                watch.Elapsed.TotalMilliseconds.ToString("0.0") + " ms total");
            mode.AbortPlacement(true);
        }

        private bool FindChain(Cell cell, HashSet<Cell> seen, List<Cell> chain)
        {
            if (cell == null || cell.landMassIdx != origin.landMassIdx || cell.Type != ResourceType.None ||
                cell.x < 2 || cell.z < 2 || cell.x >= World.inst.GridWidth - 2 || cell.z >= World.inst.GridHeight - 2 ||
                cell.TopStructure != null || cell.TreeIds.Any(id => id >= 0) || !seen.Add(cell)) return false;
            chain.Add(cell);
            if (chain.Count == 256) return true;
            var neighbors = new Cell[4];
            World.inst.GetNeighborCells(cell, ref neighbors);
            foreach (Cell next in neighbors) if (FindChain(next, seen, chain)) return true;
            chain.RemoveAt(chain.Count - 1);
            return false;
        }

        private Cell FindSite()
        {
            for (int z = 2; z < World.inst.GridHeight - 6; z++)
                for (int x = 2; x < World.inst.GridWidth - 6; x++)
                {
                    Cell first = World.inst.GetCellData(x, z);
                    if (!Player.inst.PlayerLandmassOwner.OwnsLandMass(first.landMassIdx) || first.landMassIdx < 0) continue;
                    bool clear = true;
                    for (int j = 0; clear && j < 4; j++)
                        for (int i = 0; clear && i < 4; i++)
                        {
                            Cell cell = World.inst.GetCellData(x + i, z + j);
                            clear = cell.landMassIdx == first.landMassIdx && cell.Type == ResourceType.None &&
                                cell.TopStructure == null && cell.TreeIds.All(id => id < 0);
                        }
                    if (clear) return first;
                }
            throw new Exception("Fixture needs a clear 4x4 site on owned land");
        }

        private static void Patch(HarmonyInstance h, MethodInfo original, string prefix)
        {
            h.Patch(original, new HarmonyMethod(typeof(GameChecks).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)));
        }

        private static bool Point(ref Vector3 __result) { __result = pointer; return false; }
        private static bool Control(ref bool __result) { __result = standard; return false; }
        private static Building Prefab(string name) { return GameState.inst.GetPlaceableByUniqueName(name); }
        private Cell At(int x, int z) { return World.inst.GetCellData(origin.x + x, origin.z + z); }
        private List<bool> Flags() { return (List<bool>)AccessTools.Field(typeof(PlacementMode), "canPlace").GetValue(mode); }
        private void Target(Cell c) { pointer = c.Center; mode.Update(); }
        private void Begin(Building prefab, Cell cell)
        {
            pointer = cell.Center;
            mode.SetCursorObject(prefab, false);
            mode.TryHandlePrimaryDown();
            mode.Update();
        }
        private static Building Place(Building prefab, Cell cell)
        {
            Building b = GameUI.inst.InstantiateFromPrefab(prefab);
            b.transform.position = cell.Position;
            World.inst.Place(b);
            return b;
        }
        private void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException(name);
            log.Log("PASS " + name);
        }
        private void Finish() { stage = -1; log.Log("Test session ended."); }
    }
}
