using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployDecoyRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompDecoyRucksack comp = RucksackUtility.GetDecoyRucksackComp(pawn);
            if (comp == null)
            {
                yield break;
            }

            this.FailOn(() => pawn.InMentalState || !comp.CanDeploy(out _) ||
                !RucksackUtility.CanLaunchDecoyTo(pawn, comp, TargetLocA, out _));

            Toil launchWait = Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            launchWait.tickAction = () => pawn.rotationTracker.FaceCell(TargetLocA);
            yield return launchWait;
            yield return Toils_General.Do(() => RucksackUtility.LaunchDecoy(pawn, comp, TargetLocA));
        }
    }
}
