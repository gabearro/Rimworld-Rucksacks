using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_PackKamikazeDrone : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            RucksackDebug.Trace("PackDroneJob start pawn=" + RucksackDebug.PawnSummary(pawn) +
                " drone=" + RucksackDebug.TargetSummary(TargetA) +
                " job=" + RucksackDebug.JobSummary(job));

            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => pawn.InMentalState);
            this.FailOn(() =>
            {
                Thing_KamikazeDrone drone = TargetThingA as Thing_KamikazeDrone;
                return drone == null || drone.IsLaunched;
            });

            yield return Toils_Reserve.Reserve(TargetIndex.A);

            Toil gotoDrone = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            gotoDrone.AddPreInitAction(() =>
                RucksackDebug.Trace("PackDroneJob Goto pawn=" + RucksackDebug.PawnSummary(pawn) +
                    " drone=" + RucksackDebug.TargetSummary(TargetA)));
            yield return gotoDrone;

            Toil waitToil = Toils_General.Wait(GetPackTicks(), TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.A);
            waitToil.AddPreInitAction(() =>
                RucksackDebug.Trace("PackDroneJob Wait pawn=" + RucksackDebug.PawnSummary(pawn) +
                    " drone=" + RucksackDebug.TargetSummary(TargetA)));
            yield return waitToil;

            yield return Toils_General.Do(PackDrone);
        }

        private int GetPackTicks()
        {
            return (TargetThingA as Thing_KamikazeDrone)?.GetComp<CompKamikazeDrone>()?.Props?.packTicks ?? 120;
        }

        private void PackDrone()
        {
            Thing_KamikazeDrone drone = TargetThingA as Thing_KamikazeDrone;
            RucksackDebug.Trace("PackDroneJob PackDrone pawn=" + RucksackDebug.PawnSummary(pawn) +
                " drone=" + RucksackDebug.TargetSummary(TargetA));
            if (drone == null || !drone.PackInto(pawn))
            {
                EndJobWith(JobCondition.Incompletable);
            }
        }
    }
}
