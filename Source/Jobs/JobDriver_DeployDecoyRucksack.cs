using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_DeployDecoyRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompDecoyRucksack comp = RucksackUtility.GetDecoyRucksackComp(pawn);
            if (comp == null)
            {
                yield break;
            }

            this.FailOn(() => !comp.CanDeploy(out _) ||
                !RucksackUtility.CanDeployDecoyAt(TargetLocA, Map, comp.Props.decoyThingDef, out _));

            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() => RucksackUtility.DeployDecoy(pawn, comp, TargetLocA));
        }
    }
}
