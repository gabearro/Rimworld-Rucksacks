using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployShieldRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return RucksackDeploymentUtility.GetSourceComp<CompPortableShieldRucksack>(pawn, job) != null &&
                pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompPortableShieldRucksack>(pawn, job) == null);
            CompPortableShieldRucksack comp = RucksackDeploymentUtility.GetSourceComp<CompPortableShieldRucksack>(pawn, job);
            if (comp == null)
            {
                yield return Toils_General.Do(() => EndJobWith(JobCondition.Incompletable));
                yield break;
            }

            Rot4 deployRot = job.overrideFacing.IsValid ? job.overrideFacing : pawn.Rotation;
            this.FailOn(() => RucksackDeploymentUtility.GetSourceComp<CompPortableShieldRucksack>(pawn, job) != comp);
            this.FailOn(() => !RucksackUtility.CanDeployShieldAt(TargetLocA, Map, comp.Props.deployedThingDef, deployRot, out _));

            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() =>
            {
                if (RucksackDeploymentUtility.GetSourceComp<CompPortableShieldRucksack>(pawn, job) != comp)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                RucksackUtility.DeployShield(pawn, comp, TargetLocA, deployRot);
            });
        }
    }
}
