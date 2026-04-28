using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    public static class Pawn_PreApplyDamage_RucksackPatch
    {
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (RucksackUtility.IsCryoStasisDamageImmune(__instance))
            {
                absorbed = true;
                return false;
            }

            if (RucksackDamageUtility.TryRedirectDamageToPassenger(__instance, ref dinfo, out bool absorbedCarrierDamage))
            {
                if (absorbedCarrierDamage)
                {
                    absorbed = true;
                    return false;
                }

                return true;
            }

            RucksackDamageUtility.TryMitigateBackShield(__instance, ref dinfo);
            return true;
        }
    }
}
