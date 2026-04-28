using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Pawn_GetGizmos_RucksackReleasePatch
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (Gizmo gizmo in __result)
            {
                yield return gizmo;
            }

            if (__instance?.Faction != Faction.OfPlayer && !RucksackUtility.IsColonyPrisoner(__instance))
            {
                yield break;
            }

            CompMedicalCarryRucksack carrierComp = RucksackUtility.GetCarrierCompForPassenger(__instance);
            if (carrierComp?.HasPassenger == true)
            {
                Pawn carrier = carrierComp.Wearer;
                string label = "Unstrap from carrier";
                string desc = carrier == null
                    ? "Release this pawn from the medical carry rucksack."
                    : "Order " + carrier.LabelShortCap + " to release this pawn from the medical carry rucksack.";
                yield return RucksackUtility.MakeReleasePassengerCommand(carrierComp, label, desc);
            }
        }
    }
}
