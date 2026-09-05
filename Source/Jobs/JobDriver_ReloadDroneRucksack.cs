using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_ReloadDroneRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Thing reloadPod = TargetThingA;
            if (reloadPod != null && RucksackUtility.IsInPawnInventory(pawn, reloadPod))
            {
                return true;
            }
            return pawn.Reserve(TargetA, job, RucksackUtility.DroneReloadPodMaxReservations(reloadPod), 1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => pawn.InMentalState || !RucksackUtility.CanReloadDroneRucksackFrom(pawn, TargetThingA, out _, job.ignoreForbidden));

            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            int reloadTicks = comp?.Props.reloadTicks ?? 180;

            if (!RucksackUtility.IsInPawnInventory(pawn, TargetThingA))
            {
                this.FailOnDespawnedOrNull(TargetIndex.A);

                yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
                yield return Toils_General.Wait(reloadTicks, TargetIndex.A)
                    .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                    .WithProgressBarToilDelay(TargetIndex.A);
            }
            else
            {
                yield return Toils_General.Wait(reloadTicks);
            }
            yield return Toils_General.Do(ReloadRucksack);
        }

        private void ReloadRucksack()
        {
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            Thing reloadPod = TargetThingA;
            if (comp == null || !comp.CanReload || reloadPod == null || reloadPod.Destroyed)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            RucksackUtility.ConsumeDroneReloadPod(reloadPod);
            comp.ReloadToFull();
            Messages.Message("Rucksacks_ReloadedDroneRucksack".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
        }
    }
}
