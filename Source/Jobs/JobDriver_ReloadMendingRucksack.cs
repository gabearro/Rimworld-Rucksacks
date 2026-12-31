using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_ReloadMendingRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (RucksackReloadSupplyUtility.GetSourceComp<CompMendingRucksack>(pawn, job) == null)
            {
                return false;
            }
            Thing resource = TargetThingA;
            if (resource != null && RucksackUtility.IsInPawnInventory(pawn, resource))
            {
                return true;
            }
            return pawn.Reserve(TargetA, job, 1, job.count, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => RucksackReloadSupplyUtility.GetSourceComp<CompMendingRucksack>(pawn, job) == null ||
                !RucksackUtility.CanReloadMendingRucksackFrom(pawn, TargetThingA, out _, job.ignoreForbidden));

            CompMendingRucksack comp = RucksackReloadSupplyUtility.GetSourceComp<CompMendingRucksack>(pawn, job);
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
                yield return Toils_General.Wait(reloadTicks)
                    .FailOn(() => !RucksackUtility.IsInPawnInventory(pawn, TargetThingA));
            }

            yield return Toils_General.Do(ReloadRucksack);
        }

        private void ReloadRucksack()
        {
            CompMendingRucksack comp = RucksackReloadSupplyUtility.GetSourceComp<CompMendingRucksack>(pawn, job);
            Thing resource = TargetThingA;
            if (comp == null || !comp.CanReload || !RucksackReloadSupplyUtility.CanConsume(pawn, resource, job) ||
                !RucksackUtility.CanReloadMendingRucksackFrom(pawn, resource, out _, job.ignoreForbidden))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            int reloadCount = Mathf.Min(job.count, RucksackUtility.MendingResourceCountNeeded(comp, resource));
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
