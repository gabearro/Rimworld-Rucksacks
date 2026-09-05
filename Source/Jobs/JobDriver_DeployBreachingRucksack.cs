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
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompBreachingRucksack comp = RucksackUtility.GetBreachingRucksackComp(pawn);
            if (comp == null)
            {
                yield break;
            }

            Thing targetStructure = TargetThingA;
            IntVec3 deployCell = job.targetB.IsValid ? job.targetB.Cell : targetStructure.Position;
            this.FailOn(() => pawn.InMentalState);
            this.FailOn(() => !RucksackUtility.CanDeployBreachingChargeAt(targetStructure, deployCell, Map, comp.DeployedThingDef, out _));

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() =>
            {
                Thing charge = RucksackUtility.DeployBreachingCharge(pawn, comp, targetStructure, deployCell);
                if (charge != null && pawn.Faction != Faction.OfPlayer)
                {
                    charge.TryGetComp<CompBreachingCharge>()?.Arm(pawn);
                }
            });
        }
    }
}
