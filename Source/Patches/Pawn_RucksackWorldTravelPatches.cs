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
            if (mode == DestroyMode.Vanish && !comp.TryStashPassengerForCarrierDespawn(mode))
            {
                comp.ReleasePassenger(__instance, forced: true);
                Messages.Message("Rucksacks_PassengerCouldNotTravel".Translate(__instance.LabelShortCap), __instance,
                    MessageTypeDefOf.RejectInput, historical: false);
            }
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
            if (comp?.PassengerStored == true)
            {
                comp.UnstashPassengerAtCarrier();
            }
            RucksackPassengerReleaseUtility.TryReleaseDetachedPassenger(__instance);
        }
    }
}
