using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_ReloadTriageRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (RucksackReloadSupplyUtility.GetSourceComp<CompTriageRucksack>(pawn, job) == null)
            {
                return false;
            }
            Thing medicine = TargetThingA;
            if (medicine != null && RucksackUtility.IsInPawnInventory(pawn, medicine))
            {
                return true;
            }
            return pawn.Reserve(TargetA, job, 1, job.count, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => RucksackReloadSupplyUtility.GetSourceComp<CompTriageRucksack>(pawn, job) == null ||
                !RucksackUtility.CanReloadTriageRucksackFrom(pawn, TargetThingA, out _, job.ignoreForbidden));

            if (!RucksackUtility.IsInPawnInventory(pawn, TargetThingA))
            {
                this.FailOnDespawnedOrNull(TargetIndex.A);

                yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
                yield return Toils_General.Wait(120, TargetIndex.A)
                    .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                    .WithProgressBarToilDelay(TargetIndex.A);
            }
            else
            {
                yield return Toils_General.Wait(120)
                    .FailOn(() => !RucksackUtility.IsInPawnInventory(pawn, TargetThingA));
            }

            yield return Toils_General.Do(ReloadRucksack);
        }

        private void ReloadRucksack()
        {
            CompTriageRucksack comp = RucksackReloadSupplyUtility.GetSourceComp<CompTriageRucksack>(pawn, job);
            Thing medicine = TargetThingA;
            if (comp == null || !comp.CanReload || !RucksackReloadSupplyUtility.CanConsume(pawn, medicine, job) ||
                !RucksackUtility.CanReloadTriageRucksackFrom(pawn, medicine, out _, job.ignoreForbidden))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            int reloads = Mathf.Min(job.count,
                RucksackUtility.TriageMedicineCountNeeded(comp, medicine, automatic: !job.ignoreForbidden));
            bool reloaded = false;
            for (int i = 0; i < reloads && comp.CanReload; i++)
            {
                if ((!job.ignoreForbidden && !comp.NeedsAutoReload) || !comp.ReloadFromMedicine(medicine))
                {
                    break;
                }
                reloaded = true;
            }

            if (!reloaded)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            Messages.Message("Rucksacks_ReloadedTriageRucksack".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
        }
    }
}
