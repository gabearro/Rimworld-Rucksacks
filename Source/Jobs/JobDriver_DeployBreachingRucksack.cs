using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployBreachingRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return RucksackDeploymentUtility.GetSourceComp<CompBreachingRucksack>(pawn, job) != null &&
                pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompBreachingRucksack>(pawn, job) == null);
            CompBreachingRucksack comp = RucksackDeploymentUtility.GetSourceComp<CompBreachingRucksack>(pawn, job);
            if (comp == null)
            {
                yield return Toils_General.Do(() => EndJobWith(JobCondition.Incompletable));
                yield break;
            }

            Thing targetStructure = TargetThingA;
            IntVec3 deployCell = job.targetB.IsValid ? job.targetB.Cell : targetStructure.Position;
            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompBreachingRucksack>(pawn, job) != comp);
            this.FailOn(() => !RucksackUtility.CanDeployBreachingChargeAt(targetStructure, deployCell, Map, comp.DeployedThingDef, out _));

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() =>
            {
                if (RucksackDeploymentUtility.GetSourceComp<CompBreachingRucksack>(pawn, job) != comp)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                Thing charge = RucksackUtility.DeployBreachingCharge(pawn, comp, targetStructure, deployCell);
                if (charge != null && pawn.Faction != Faction.OfPlayer)
                {
                    charge.TryGetComp<CompBreachingCharge>()?.Arm(pawn);
                }
            });
        }
    }
}
