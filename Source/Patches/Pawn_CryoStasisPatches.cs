using HarmonyLib;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    [HarmonyPatch(typeof(AttackTargetFinder), nameof(AttackTargetFinder.IsAutoTargetable))]
    public static class AttackTargetFinder_IsAutoTargetable_CryoPatch
    {
        public static void Postfix(IAttackTarget target, ref bool __result)
        {
            if (!__result)
            {
                return;
            }
            if (target?.Thing is Pawn pawn && pawn.health?.hediffSet != null)
            {
                HediffDef cryoDef = DefDatabase<HediffDef>.GetNamedSilentFail("Rucksack_CryoStasis");
                if (cryoDef != null && pawn.health.hediffSet.HasHediff(cryoDef))
                {
                    __result = false;
                }
            }
        }
    }
}
