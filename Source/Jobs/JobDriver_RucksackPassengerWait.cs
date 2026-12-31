using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public abstract class JobDriver_RucksackPassengerWait : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            RucksackDebug.Trace("PassengerWait MakeNewToils pawn=" + RucksackDebug.PawnSummary(pawn) +
                " carrier=" + RucksackDebug.PawnSummary(TargetPawnA) +
                " job=" + RucksackDebug.JobSummary(job));
            this.FailOn(() =>
            {
                Pawn carrier = TargetPawnA;
                return carrier == null || carrier.DestroyedOrNull() ||
                    (!carrier.Spawned && !RucksackUtility.TryGetActiveCarrierFlyer(carrier, out _));
            });
            this.FailOn(() => !ShouldKeepWaiting(TargetPawnA));
            pawn.pather?.StopDead();

            Toil wait = ToilMaker.MakeToil("RucksackPassengerWait");
            wait.defaultCompleteMode = ToilCompleteMode.Never;
            wait.initAction = () =>
            {
                RucksackDebug.Trace("PassengerWait init pawn=" + RucksackDebug.PawnSummary(pawn) +
                    " carrier=" + RucksackDebug.PawnSummary(TargetPawnA));
                pawn.pather?.StopDead();
                RucksackPassengerCombatUtility.TryAutoAttack(pawn, TargetPawnA);
            };
            wait.tickAction = () =>
            {
                RucksackDebug.TraceThrottled("passenger-wait.tick." + pawn.ThingID,
                    "PassengerWait tick pawn=" + RucksackDebug.PawnSummary(pawn) +
                    " carrier=" + RucksackDebug.PawnSummary(TargetPawnA));
                pawn.pather?.StopDead();
                if (pawn.IsHashIntervalTick(4))
                {
                    RucksackPassengerCombatUtility.TryAutoAttack(pawn, TargetPawnA);
                }
            };
            yield return wait;
        }

        protected abstract bool ShouldKeepWaiting(Pawn carrier);
    }

    public class JobDriver_RucksackPassengerCarried : JobDriver_RucksackPassengerWait
    {
        protected override bool ShouldKeepWaiting(Pawn carrier)
        {
            return RucksackUtility.IsPassengerLockedToCarrier(carrier, pawn);
        }
    }
}
