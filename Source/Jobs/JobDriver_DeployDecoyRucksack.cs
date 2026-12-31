using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployDecoyRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return RucksackDeploymentUtility.GetSourceComp<CompDecoyRucksack>(pawn, job) != null &&
                pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompDecoyRucksack>(pawn, job) == null);
            CompDecoyRucksack comp = RucksackDeploymentUtility.GetSourceComp<CompDecoyRucksack>(pawn, job);
            if (comp == null)
            {
                yield return Toils_General.Do(() => EndJobWith(JobCondition.Incompletable));
                yield break;
            }

            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompDecoyRucksack>(pawn, job) != comp || !comp.CanDeploy(out _) ||
                !RucksackUtility.CanLaunchDecoyTo(pawn, comp, TargetLocA, out _));

            Toil launchWait = Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            launchWait.tickAction = () => pawn.rotationTracker.FaceCell(TargetLocA);
            yield return launchWait;
            yield return Toils_General.Do(() =>
            {
                if (RucksackDeploymentUtility.GetSourceComp<CompDecoyRucksack>(pawn, job) != comp)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                RucksackUtility.LaunchDecoy(pawn, comp, TargetLocA);
            });
        }
    }
}
