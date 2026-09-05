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
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            if (comp == null)
            {
                yield break;
            }

            this.FailOn(() => pawn.InMentalState || !comp.CanDeploy(out _) ||
                !RucksackUtility.CanDeployDroneAt(TargetLocA, Map, comp.Props.droneThingDef, out _));

            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(comp.Props.deployTicks, TargetIndex.A)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() =>
            {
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
