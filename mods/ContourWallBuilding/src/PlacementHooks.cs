using System;
using System.Collections.Generic;
using Harmony;
using UnityEngine;

namespace ContourWallBuilding
{
    public sealed class Mod
    {
        private static bool installed;
        public void Preload(KCModHelper helper)
        {
            if (installed) return;
            const string id = "ContourWallBuilding";
            var harmony = HarmonyInstance.Create(id);
            try
            {
                WallDrag.Bind();
                harmony.PatchAll(typeof(Mod).Assembly);
                installed = true;
                helper.Log("Contour Wall Building ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchAll(id);
                helper.Log("Could not attach to the game's placement mode. " + error);
            }
        }
    }

    [HarmonyPatch(typeof(PlacementMode), "TryHandlePrimaryDown")]
    internal static class StartDrag
    {
        private static void Postfix(PlacementMode __instance, Cell ___mouseDownCell, Building ___heldPrefab)
        {
            WallDrag.Begin(__instance, ___mouseDownCell, ___heldPrefab);
        }
    }

    [HarmonyPatch(typeof(PlacementMode), "Update")]
    internal static class UpdateDrag
    {
        private static bool Prefix(PlacementMode __instance, Building ___heldPrefab, List<Building> ___buildings,
            List<bool> ___canPlace, ref bool ___attemptedDrag, ref Building ___lastValidBuilding)
        {
            bool relevant = WallDrag.IsDesktopWall(___heldPrefab);
            bool standard = relevant && WallDrag.StandardHeld();
            ModeHint.Show(relevant, standard);
            if (!WallDrag.Owns(__instance)) return true;
            if (!relevant || standard)
            {
                WallDrag.ToStandard(___buildings, ___canPlace);
                return true;
            }
            WallDrag.Update(___buildings, ___canPlace, ref ___attemptedDrag, ref ___lastValidBuilding);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlacementMode), "CanPlace")]
    internal static class ValidatePreview
    {
        private static bool Prefix(PlacementMode __instance, ref PlacementValidationResult __result)
        {
            if (!WallDrag.IsPreview(__instance)) return true;
            __result = WallDrag.Result;
            return false;
        }
    }

    [HarmonyPatch(typeof(PlacementMode), "AcceptPlacement")]
    internal static class ConfirmDrag
    {
        private static bool Prefix(PlacementMode __instance, List<Building> ___buildings, List<bool> ___canPlace,
            ref bool ___attemptedDrag, ref Building ___lastValidBuilding, ref bool __result)
        {
            if (!WallDrag.Owns(__instance)) return true;
            if (WallDrag.StandardHeld())
            {
                if (WallDrag.IsPreview(__instance)) __instance.Update();
                return true;
            }
            if (!WallDrag.IsPreview(__instance))
                WallDrag.Update(___buildings, ___canPlace, ref ___attemptedDrag, ref ___lastValidBuilding);
            if (WallDrag.PrepareCommit(___buildings, ___canPlace, ref ___lastValidBuilding))
            {
                // The route may legitimately have only one affordable tile.
                ___attemptedDrag = false;
                return true;
            }
            __instance.Reset();
            __result = false;
            return false;
        }

        private static void Postfix(PlacementMode __instance) { WallDrag.End(__instance); }
    }

    [HarmonyPatch(typeof(PlacementMode), "Reset")]
    internal static class ResetDrag
    {
        private static void Postfix(PlacementMode __instance) { WallDrag.End(__instance); }
    }

    [HarmonyPatch(typeof(Player), "CountResources")]
    internal static class ResourceCount
    {
        // Observe the game's existing accounting pass while a contour is live.
        // This avoids doing another settlement-wide count for every mouse move.
        private static void Postfix(int landMass, Assets.Code.ResourceAmount __result)
        {
            WallDrag.ObserveResources(landMass, __result);
        }
    }
}
