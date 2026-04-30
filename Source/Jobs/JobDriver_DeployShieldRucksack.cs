using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployShieldRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompPortableShieldRucksack comp = RucksackUtility.GetPortableShieldComp(pawn);
            if (comp == null)
            {
                yield break;
            }

            Rot4 deployRot = job.overrideFacing.IsValid ? job.overrideFacing : pawn.Rotation;
            this.FailOn(() => pawn.InMentalState);
            this.FailOn(() => !RucksackUtility.CanDeployShieldAt(TargetLocA, Map, comp.Props.deployedThingDef, deployRot, out _));

            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() => RucksackUtility.DeployShield(pawn, comp, TargetLocA, deployRot));
        }
    }
}
