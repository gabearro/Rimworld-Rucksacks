using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Pawn), "Tick")]
    public static class Pawn_Tick_AutoTurretRucksackPatch
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance == null || !__instance.Spawned || __instance.Destroyed)
            {
                return;
            }

            RucksackUtility.GetAutoTurretRucksackComp(__instance)?.NotifyWearerTick();
            RucksackUtility.GetMendingRucksackComp(__instance)?.NotifyWearerTick();
            RucksackPassengerReleaseUtility.TryReleaseDetachedPassenger(__instance);
        }
    }
}
