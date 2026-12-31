using Rucksacks;
using Verse;

namespace RimWorld.Planet
{
    public partial class Caravan
    {
        public Action<Pawn> DuringDespawn;
        public readonly HashSet<Pawn> RejectPawns = new();
        public int Adds, RejectedAdds;
        public bool ContainsPawn(Pawn pawn) => contents.Contains(pawn);

        public void AddPawn(Pawn pawn, bool addCarriedPawnToWorldPawnsIfAny)
        {
            if (pawn == null || pawn.Dead) return;
            Adds++;
            // Match native ordering: capture hands, remove their contents, then
            // despawn the carrier (which runs the backpack's storage hook).
            Pawn carried = pawn.carryTracker.CarriedThing as Pawn;
            if (carried != null) pawn.carryTracker.innerContainer.Remove(carried);
            if (pawn.Spawned)
            {
                pawn.Spawned = false;
                pawn.Map = null;
                DuringDespawn?.Invoke(pawn);
            }
            if (pawn.holdingOwner == null && !RejectPawns.Contains(pawn) && contents.TryAdd(pawn))
            {
                pawn.Caravan = this;
                if (carried != null)
                {
                    AddPawn(carried, addCarriedPawnToWorldPawnsIfAny);
                    if (addCarriedPawnToWorldPawnsIfAny) Find.WorldPawns.PassToWorld(carried, PawnDiscardDecideMode.KeepForever);
                }
            }
            else RejectedAdds++;
            Caravan_AddPawn_RucksackPassengerPatch.Postfix(this, pawn, addCarriedPawnToWorldPawnsIfAny);
        }
    }
}

public class MendingCycleProperties
{
    public int repairIntervalTicks = 300, maxRepairPerCycle = 12;
}
