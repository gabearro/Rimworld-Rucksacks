using RimWorld.Planet;
using Verse;

namespace Rucksacks
{
    public static class RucksackPassengerCaravanUtility
    {
        public static void NotifyCarrierJoinedCaravan(Caravan caravan, Pawn carrier, bool registerPassenger)
        {
            if (caravan == null || carrier == null || !caravan.ContainsPawn(carrier))
            {
                return;
            }

            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(carrier);
            if (comp?.HasPassenger != true)
            {
                return;
            }

            Pawn passenger = comp.CarriedPawn;
            if (!caravan.ContainsPawn(passenger))
            {
                ThingOwner previousOwner = passenger.holdingOwner;
                Map previousMap = passenger.Map;
                IntVec3 previousCell = passenger.Position;
                previousOwner?.Remove(passenger);

                // AddPawn snapshots hand-carried pawns before DeSpawn, whereas our
                // despawn hook stores the medical passenger afterwards.
                caravan.AddPawn(passenger, registerPassenger);
                if (!caravan.ContainsPawn(passenger))
                {
                    if (previousOwner != null)
                    {
                        previousOwner.TryAddOrTransfer(passenger, canMergeWithExistingStacks: false);
                    }
                    else if (!passenger.Spawned && previousMap != null)
                    {
                        GenSpawn.Spawn(passenger, previousCell, previousMap);
                    }
                    return;
                }
            }

            if (registerPassenger && !passenger.IsWorldPawn())
            {
                Find.WorldPawns.PassToWorld(passenger, PawnDiscardDecideMode.KeepForever);
            }
            comp.Notify_PassengerJoinedCaravan();
        }
    }
}
