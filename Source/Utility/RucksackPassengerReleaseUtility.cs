using RimWorld.Planet;
using Verse;

namespace Rucksacks
{
    public static class RucksackPassengerReleaseUtility
    {
        public static bool TryReleaseStoredPassenger(Pawn carrier, Pawn passenger)
        {
            if (passenger == null || passenger.Destroyed || passenger.Spawned)
            {
                return true;
            }

            if (carrier?.Spawned == true && carrier.Map != null)
            {
                IntVec3 cell = RucksackUtility.FindReleaseCell(carrier);
                if (passenger.holdingOwner != null)
                {
                    return passenger.holdingOwner.TryDrop(passenger, cell, carrier.Map, ThingPlaceMode.Near, out _);
                }
                GenSpawn.Spawn(passenger, cell, carrier.Map);
                return passenger.Spawned;
            }

            Caravan caravan = carrier?.GetCaravan();
            if (caravan != null)
            {
                ThingOwner caravanPawns = caravan.GetDirectlyHeldThings();
                if (!caravanPawns.Contains(passenger) &&
                    !caravanPawns.TryAddOrTransfer(passenger, canMergeWithExistingStacks: false))
                {
                    return false;
                }
                if (!passenger.IsWorldPawn())
                {
                    Find.WorldPawns.PassToWorld(passenger, PawnDiscardDecideMode.KeepForever);
                }
                return true;
            }

            // A transport or vehicle may still own the carrier. Keep that saveable
            // ownership chain until the carrier can put the passenger on a map.
            if (carrier?.carryTracker?.innerContainer?.Contains(passenger) == true)
            {
                return false;
            }
            if (passenger.holdingOwner == null && !passenger.IsWorldPawn())
            {
                Find.WorldPawns.PassToWorld(passenger, PawnDiscardDecideMode.KeepForever);
            }
            return true;
        }

        public static void TryReleaseDetachedPassenger(Pawn carrier)
        {
            if (carrier?.Spawned != true || !(carrier.carryTracker?.CarriedThing is Pawn passenger) ||
                carrier.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger) != true ||
                RucksackUtility.GetMedicalCarryComp(carrier)?.CarriedPawn == passenger)
            {
                return;
            }

            if (TryReleaseStoredPassenger(carrier, passenger))
            {
                CompMedicalCarryRucksack.RemoveCarrierHediff(carrier);
                RucksackUtility.ReleasePassengerCarriedJob(passenger);
                RucksackUtility.WakeReleasedPassenger(passenger);
            }
        }
    }
}
