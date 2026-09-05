using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_ReloadTriageRucksack : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            Thing medicine = TargetThingA;
            if (medicine != null && RucksackUtility.IsInPawnInventory(pawn, medicine))
            {
                return true;
            }
            return pawn.Reserve(TargetA, job, 1, job.count, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => pawn.InMentalState || !RucksackUtility.CanReloadTriageRucksackFrom(pawn, TargetThingA, out _, job.ignoreForbidden));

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
                yield return Toils_General.Wait(120);
            }

            yield return Toils_General.Do(ReloadRucksack);
        }

        private void ReloadRucksack()
        {
            CompTriageRucksack comp = RucksackUtility.GetTriageRucksackComp(pawn);
            Thing medicine = TargetThingA;
            if (comp == null || !comp.CanReload || medicine == null || medicine.Destroyed)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            int reloads = RucksackUtility.TriageMedicineCountNeeded(comp, medicine);
            bool reloaded = false;
            for (int i = 0; i < reloads && comp.CanReload; i++)
            {
                if (!comp.ReloadFromMedicine(medicine))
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
