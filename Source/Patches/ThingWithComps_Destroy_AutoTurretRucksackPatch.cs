using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.Destroy))]
    public static class ThingWithComps_Destroy_AutoTurretRucksackPatch
    {
        public static void Prefix(ThingWithComps __instance)
        {
            if (!__instance.Destroyed)
            {
                __instance.GetComp<CompAutoTurretRucksack>()?.CaptureWeaponRecoveryContext();
            }
        }
    }
}
