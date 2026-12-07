using System;
using System.Collections.Generic;
using Assets.Code;
using Harmony;
using UnityEngine;

namespace ContourWallBuilding
{
    internal static class WallDrag
    {
        private static readonly WallGraph Graph = new WallGraph();
        private static readonly ContourRoute<Cell> Route = new ContourRoute<Cell>(Graph);
        private static PlacementMode owner;
        private static Building brush;
        private static Cell start, cursor;
        private static int referenceHeight, validCount;
        private static bool preview;
        private static float nextRefresh;
        private static ResourceAmount budget, price;
        private static PlacementValidationResult rejection;
        private static Func<PlacementMode, Vector3> cursorPosition;
        private static Func<PlacementMode, Vector3, Building, Vector3> clamp;
        private static Action<PlacementMode, Building, Vector3, bool> position;

        internal static void Bind()
        {
            cursorPosition = Bind<Func<PlacementMode, Vector3>>("GetCursorPos");
            clamp = Bind<Func<PlacementMode, Vector3, Building, Vector3>>("ClampPosForCursorObj");
            position = Bind<Action<PlacementMode, Building, Vector3, bool>>("UpdateBuildingAtPosition");
        }

        private static T Bind<T>(string name) where T : class
        {
            return (T)(object)Delegate.CreateDelegate(typeof(T), AccessTools.Method(typeof(PlacementMode), name));
        }

        internal static bool IsDesktopWall(Building prefab)
        {
            return WallGraph.IsBrush(prefab) && !GamepadControl.isControllerActive && !VR.InVR;
        }

        internal static bool Owns(PlacementMode mode) { return owner == mode; }
        internal static bool StandardHeld()
        {
            return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        }
        internal static bool IsPreview(PlacementMode mode) { return Owns(mode) && preview; }
        internal static PlacementValidationResult Result
        {
            get { return validCount > 0 ? PlacementValidationResult.Valid : rejection; }
        }

        internal static void Begin(PlacementMode mode, Cell anchor, Building prefab)
        {
            if (owner != null) End(owner);
            if (!IsDesktopWall(prefab) || !Graph.IsWall(anchor)) return;
            owner = mode;
            brush = prefab;
            start = anchor;
            referenceHeight = anchor.CurrentStackHeight();
            Route.Begin(anchor);
        }

        internal static void End(PlacementMode mode)
        {
            if (!Owns(mode)) return;
            owner = null;
            brush = null;
            start = cursor = null;
            preview = false;
            validCount = 0;
            Route.Clear();
        }

        internal static void ToStandard(List<Building> ghosts, List<bool> flags)
        {
            if (!preview) return;
            Trim(ghosts, flags, 1);
            preview = false;
            cursor = null;
            validCount = 0;
        }

        internal static void Update(List<Building> ghosts, List<bool> flags, ref bool dragged, ref Building lastValid)
        {
            UpdateSelection(ghosts, flags, ref dragged, ref lastValid);
            // GameUI consumes each outline request in LateUpdate and clears it for the next frame.
            for (int i = 0; i < ghosts.Count; i++)
                ghosts[i].highlight.SetOutlineImmediate(flags[i] ? 1 : 2);
        }

        private static void UpdateSelection(List<Building> ghosts, List<bool> flags, ref bool dragged, ref Building lastValid)
        {
            Cell target = World.inst.GetCellData(clamp(owner, cursorPosition(owner), brush));
            if (target == null) target = start;
            bool refresh = !preview || Time.unscaledTime >= nextRefresh;
            if (!refresh && target == cursor) return;
            int changed = Route.Trace(target);
            if (target != start) dragged = true;
            cursor = target;
            if (refresh)
            {
                if (!preview || price != brush.GetCost(Player.inst.PlayerLandmassOwner))
                    RefreshBudget();
                nextRefresh = Time.unscaledTime + 0.25f;
                changed = 0;
            }
            preview = true;
            int count = Route.Tiles.Count + (Route.Detached == null ? 0 : 1);
            Trim(ghosts, flags, count);
            while (ghosts.Count < count)
            {
                ghosts.Add(GameUI.inst.InstantiateFromPrefab(brush));
                flags.Add(false);
            }
            Validate(ghosts, flags, changed, count, ref lastValid);
        }

        private static void RefreshBudget()
        {
            price = brush.GetCost(Player.inst.PlayerLandmassOwner);
            budget = default(ResourceAmount);
            if (start.landMassIdx < 0 || Player.inst.FocusedLandMass != start.landMassIdx) return;
            // CountResources already deducts this preview and unfinished projects.
            // Add back only our own reservation. Gold is held in the treasury.
            var reserved = owner.GetPlacementCost();
            budget = Player.inst.CountResources(start.landMassIdx);
            budget.Set(FreeResourceType.Gold, Player.inst.PlayerLandmassOwner.Gold);
            budget.Add(reserved);
        }

        internal static void ObserveResources(int landMass, ResourceAmount counted)
        {
            if (!preview || landMass != start.landMassIdx) return;
            counted.Set(FreeResourceType.Gold, Player.inst.PlayerLandmassOwner.Gold);
            counted.Add(price * validCount);
            budget = counted;
        }

        private static void Validate(List<Building> ghosts, List<bool> flags, int first, int count, ref Building lastValid)
        {
            validCount = Math.Min(first, validCount);
            ResourceAmount remaining = budget;
            remaining.Subtract(price * validCount);
            int goldChange = 0;
            for (int i = first; i < count; i++)
            {
                bool attached = i < Route.Tiles.Count;
                Cell cell = attached ? Route.Tiles[i] : Route.Detached;
                Building ghost = ghosts[i];
                position(owner, ghost, cell.Position, false);
                bool valid = false;
                if (i == validCount)
                {
                    rejection = PlacementValidationResult.OnlyStackOnCastleBlocks;
                    if (attached && WallGraph.CanRaise(cell, brush, referenceHeight) &&
                        (i == 0 || WallGraph.Connected(Route.Tiles[i - 1], cell)))
                    {
                        rejection = World.inst.CanPlace(ghost);
                        valid = rejection == PlacementValidationResult.Valid &&
                            start.landMassIdx >= 0 && Player.inst.FocusedLandMass == start.landMassIdx &&
                            remaining.TrySubtract(price);
                        if (!valid && rejection == PlacementValidationResult.Valid)
                            rejection = PlacementValidationResult.ExistingStructure;
                    }
                }
                if (valid) validCount++;
                if (valid != flags[i]) goldChange += valid ? -1 : 1;
                flags[i] = valid;
                ghost.SetValid(valid);
            }
            Player.inst.PlayerLandmassOwner.Gold += goldChange * price.Get(FreeResourceType.Gold);
            lastValid = validCount == 0 ? null : ghosts[validCount - 1];
        }

        internal static bool PrepareCommit(List<Building> ghosts, List<bool> flags, ref Building lastValid)
        {
            // Recheck just the buildable prefix. Newly available resources must not
            // add a tile the player saw as invalid on the release frame.
            int shown = validCount;
            RefreshBudget();
            Validate(ghosts, flags, 0, shown, ref lastValid);
            Trim(ghosts, flags, Math.Max(1, validCount));
            preview = false;
            return validCount > 0;
        }

        private static void Trim(List<Building> ghosts, List<bool> flags, int keep)
        {
            if (ghosts.Count <= keep) return;
            int refunds = 0;
            for (int i = keep; i < ghosts.Count; i++)
            {
                if (flags[i]) refunds++;
                UnityEngine.Object.Destroy(ghosts[i].gameObject);
            }
            flags.RemoveRange(keep, flags.Count - keep);
            ghosts.RemoveRange(keep, ghosts.Count - keep);
            Player.inst.PlayerLandmassOwner.Gold += refunds * price.Get(FreeResourceType.Gold);
        }
    }
}
