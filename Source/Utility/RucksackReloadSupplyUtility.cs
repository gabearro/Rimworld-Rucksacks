using Verse;
using Verse.AI;

namespace Rucksacks
{
    public static class RucksackReloadSupplyUtility
    {
        public static T GetSourceComp<T>(Pawn pawn, Job job) where T : ThingComp
        {
            T comp = job?.targetB.Thing?.TryGetComp<T>();
            return RucksackUtility.CanUseWornRucksack(pawn, comp) ? comp : null;
        }

        public static bool CanConsume(Pawn pawn, Thing supply, Job job)
        {
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.InMentalState ||
                supply.DestroyedOrNull() || supply.stackCount <= 0 || job == null || job.count <= 0)
            {
                return false;
            }

            if (RucksackUtility.IsInPawnInventory(pawn, supply))
            {
                return true;
            }

            return supply.Spawned && pawn.Map != null && supply.Map == pawn.Map &&
                pawn.CanReachImmediate(supply, PathEndMode.Touch) &&
                pawn.Map.reservationManager.ReservedBy(supply, pawn, job);
        }
    }
}
