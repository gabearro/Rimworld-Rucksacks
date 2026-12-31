using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployDroneRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return RucksackDeploymentUtility.GetSourceComp<CompDroneRucksack>(pawn, job) != null &&
                pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompDroneRucksack>(pawn, job) == null);
            CompDroneRucksack comp = RucksackDeploymentUtility.GetSourceComp<CompDroneRucksack>(pawn, job);
            if (comp == null)
            {
                yield return Toils_General.Do(() => EndJobWith(JobCondition.Incompletable));
                yield break;
            }

            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompDroneRucksack>(pawn, job) != comp || !comp.CanDeploy(out _) ||
                !RucksackUtility.CanDeployDroneAt(TargetLocA, Map, comp.Props.droneThingDef, out _));

            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() =>
            {
                if (RucksackDeploymentUtility.GetSourceComp<CompDroneRucksack>(pawn, job) != comp)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                Thing drone = RucksackUtility.DeployDrone(pawn, comp, TargetLocA);
                Thing attackTarget = TargetThingB;
                if (drone is Thing_KamikazeDrone kamikazeDrone && attackTarget != null && pawn.Faction != Faction.OfPlayer)
                {
                    kamikazeDrone.TryOrderAttackTarget(attackTarget, showMessages: false);
                }
            });
        }
    }
}
