using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_ReloadMendingRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Thing resource = TargetThingA;
            if (resource != null && RucksackUtility.IsInPawnInventory(pawn, resource))
            {
                return true;
            }
            return pawn.Reserve(TargetA, job, 1, job.count, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => pawn.InMentalState || !RucksackUtility.CanReloadMendingRucksackFrom(pawn, TargetThingA, out _, job.ignoreForbidden));

            CompMendingRucksack comp = RucksackUtility.GetMendingRucksackComp(pawn);
            int reloadTicks = comp?.Props.reloadTicks ?? 120;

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
            CompMendingRucksack comp = RucksackUtility.GetMendingRucksackComp(pawn);
            Thing resource = TargetThingA;
            if (comp == null || !comp.CanReload || resource == null || resource.Destroyed)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            int reloadCount = RucksackUtility.MendingResourceCountNeeded(comp, resource);
            int consumed = comp.ReloadFromResource(resource, reloadCount);
            if (consumed <= 0)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            Messages.Message("Rucksacks_ReloadedMendingRucksack".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
        }
    }
}
