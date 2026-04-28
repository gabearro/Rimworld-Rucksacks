using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras))]
    public static class PawnRenderUtility_DrawEquipmentAndApparelExtras_AutoTurretRucksackPatch
    {
        public static void Postfix(Pawn pawn, Vector3 drawPos, Rot4 facing, PawnRenderFlags flags)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned)
            {
                return;
            }

            RucksackUtility.GetAutoTurretRucksackComp(pawn)?.DrawMountedGun(drawPos, facing);
        }
    }

    [HarmonyPatch(typeof(Pawn), "DrawExtraSelectionOverlays")]
    public static class Pawn_DrawExtraSelectionOverlays_AutoTurretRucksackPatch
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance == null || __instance.Dead || !__instance.Spawned)
            {
                return;
            }

            RucksackUtility.GetAutoTurretRucksackComp(__instance)?.DrawSelectionOverlays();
        }
    }
}
