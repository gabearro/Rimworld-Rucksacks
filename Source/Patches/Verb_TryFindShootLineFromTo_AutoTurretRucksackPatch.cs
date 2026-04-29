using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Verb), nameof(Verb.TryFindShootLineFromTo))]
    public static class Verb_TryFindShootLineFromTo_AutoTurretRucksackPatch
    {
        public static void Postfix(
            Verb __instance,
            IntVec3 root,
            LocalTargetInfo targ,
            ref ShootLine resultingLine,
            bool ignoreRange,
            ref bool __result)
        {
            if (__result)
            {
                return;
            }
            if (RucksackCombatExtendedLineOfFireUtility.IsCombatExtendedVerb(__instance))
            {
                return;
            }

            if (RucksackTurretLineOfSightUtility.TryFindShootLineThroughEmbrasures(
                    __instance,
                    root,
                    targ,
                    ignoreRange,
                    out ShootLine shootLine))
            {
                resultingLine = shootLine;
                __result = true;
            }
        }
    }
}
