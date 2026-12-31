using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    internal static class CryoStasisHealthTicks
    {
        public static bool TickOnlyStasis(Pawn pawn, int delta = 0)
        {
            if (pawn == null || pawn.Dead)
            {
                return true;
            }

            Hediff stasis = pawn.health?.hediffSet?.GetFirstHediffOfDef(RucksackDefOf.Rucksack_CryoStasis);
            if (stasis == null)
            {
                return true;
            }

            // Keep thawing active without advancing diseases, injuries, or immunity.
            if (delta > 0)
            {
                stasis.TickInterval(delta);
                stasis.PostTickInterval(delta);
            }
            else
            {
                stasis.Tick();
                stasis.PostTick();
            }

            if (stasis.ShouldRemove && pawn.health.hediffSet.hediffs.Contains(stasis))
            {
                pawn.health.RemoveHediff(stasis);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.HealthTick))]
    public static class Pawn_HealthTracker_HealthTick_CryoPatch
    {
        public static bool Prefix(Pawn ___pawn)
        {
            return CryoStasisHealthTicks.TickOnlyStasis(___pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.HealthTickInterval))]
    public static class Pawn_HealthTracker_HealthTickInterval_CryoPatch
    {
        public static bool Prefix(Pawn ___pawn, int delta)
        {
            return CryoStasisHealthTicks.TickOnlyStasis(___pawn, delta);
        }
    }

    [HarmonyPatch(typeof(Pawn_NeedsTracker), nameof(Pawn_NeedsTracker.NeedsTrackerTickInterval))]
    public static class Pawn_NeedsTracker_NeedsTrackerTickInterval_CryoPatch
    {
        public static bool Prefix(Pawn ___pawn)
        {
            return ___pawn?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) != true;
        }
    }

    [HarmonyPatch(typeof(Caravan_NeedsTracker), "TrySatisfyPawnNeeds")]
    public static class Caravan_NeedsTracker_TrySatisfyPawnNeeds_CryoPatch
    {
        public static bool Prefix(Pawn __0)
        {
            return __0?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) != true;
        }
    }

    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.GeneTrackerTick))]
    public static class Pawn_GeneTracker_GeneTrackerTick_CryoPatch
    {
        public static bool Prefix(Pawn ___pawn)
        {
            return ___pawn?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) != true;
        }
    }

    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.GeneTrackerTickInterval))]
    public static class Pawn_GeneTracker_GeneTrackerTickInterval_CryoPatch
    {
        public static bool Prefix(Pawn ___pawn)
        {
            return ___pawn?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) != true;
        }
    }

    [HarmonyPatch(typeof(ToxicUtility), nameof(ToxicUtility.DoPawnToxicDamage))]
    public static class ToxicUtility_DoPawnToxicDamage_CryoPatch
    {
        public static bool Prefix(Pawn __0)
        {
            return __0?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) != true;
        }
    }

    [HarmonyPatch(typeof(GasUtility), nameof(GasUtility.PawnGasEffectsTickInterval))]
    public static class GasUtility_PawnGasEffectsTickInterval_CryoPatch
    {
        public static bool Prefix(Pawn __0)
        {
            return __0?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) != true;
        }
    }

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
