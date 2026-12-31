using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Caravan), nameof(Caravan.AddPawn))]
    public static class Caravan_AddPawn_RucksackPassengerPatch
    {
        public static void Postfix(Caravan __instance, Pawn __0, bool __1)
        {
            RucksackPassengerCaravanUtility.NotifyCarrierJoinedCaravan(__instance, __0, __1);
        }
    }
}
