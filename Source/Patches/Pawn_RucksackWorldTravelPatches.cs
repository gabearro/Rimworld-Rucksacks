using HarmonyLib;
using RimWorld;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DeSpawn))]
    public static class Pawn_DeSpawn_RucksackCarrierWorldTravelPatch
    {
        public static void Postfix(Pawn __instance, DestroyMode mode)
        {
            if (__instance == null || __instance.Dead)
            {
                return;
            }
            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(__instance);
            if (comp == null || !comp.HasPassenger || comp.PassengerStored)
            {
                return;
            }
            comp.TryStashPassengerForCarrierDespawn(mode);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    public static class Pawn_SpawnSetup_RucksackCarrierWorldTravelPatch
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance == null || !__instance.Spawned)
            {
                return;
            }
            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(__instance);
            if (comp == null || !comp.PassengerStored)
            {
                return;
            }
            comp.UnstashPassengerAtCarrier();
        }
    }
}
