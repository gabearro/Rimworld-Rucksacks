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
                if (pawn.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CryoStasis))
                {
                    __result = false;
                }
            }
        }
    }
}
