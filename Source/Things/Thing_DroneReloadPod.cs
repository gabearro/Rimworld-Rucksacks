using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Thing_DroneReloadPod : ThingWithComps
    {
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
            {
                yield return option;
            }

            if (selPawn == null || selPawn.Faction != Faction.OfPlayer)
            {
                yield break;
            }

            foreach (FloatMenuOption option in GetTakeToInventoryOptions(selPawn))
            {
                yield return option;
            }

            if (!RucksackUtility.TryMakeReloadDroneRucksackJob(selPawn, this, out _, out string reason, forced: true))
            {
                yield return new FloatMenuOption("Rucksacks_CannotReloadDroneRucksackReason".Translate(reason), null);
                yield break;
            }

            yield return new FloatMenuOption("Rucksacks_ReloadDroneRucksack".Translate(), () =>
            {
                RucksackUtility.TryStartReloadDroneRucksackJob(selPawn, this, forced: true, showMessages: true);
            }, MenuOptionPriority.High, revalidateClickTarget: this);
        }

        private IEnumerable<FloatMenuOption> GetTakeToInventoryOptions(Pawn selPawn)
        {
            if (!CanTakeToInventory(selPawn, out string reason))
            {
                yield return new FloatMenuOption("Rucksacks_CannotTakeDroneReloadPodToInventory".Translate(reason), null);
                yield break;
            }

            yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption("Rucksacks_TakeDroneReloadPodToInventory".Translate(), () =>
            {
                StartTakeToInventoryJob(selPawn, 1);
            }, MenuOptionPriority.High, revalidateClickTarget: this), selPawn, this, "ReservedBy");

            if (stackCount > 1)
            {
                yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption("Rucksacks_TakeAllDroneReloadPodsToInventory".Translate(), () =>
                {
                    StartTakeToInventoryJob(selPawn, stackCount);
                }, MenuOptionPriority.High, revalidateClickTarget: this), selPawn, this, "ReservedBy");
            }
        }

        private bool CanTakeToInventory(Pawn pawn, out string reason)
        {
            if (pawn == null || pawn.Dead || pawn.Downed)
            {
                reason = "Rucksacks_SelectedPawnCannotPickItUp".Translate();
                return false;
            }
            if (!Spawned || pawn.Map != Map)
            {
                reason = "Rucksacks_DroneReloadPodNotAvailable".Translate();
                return false;
            }
            if (!pawn.CanReach(this, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_NoPath".Translate();
                return false;
            }
            if (!pawn.CanReserve(this, 1, 1))
            {
                reason = "Rucksacks_Reserved".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        private void StartTakeToInventoryJob(Pawn pawn, int count)
        {
            this.SetForbidden(false, warnOnFail: false);
            Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, this);
            job.count = count <= 0 || count > stackCount ? stackCount : count;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!text.NullOrEmpty())
            {
                text += "\n";
            }
            return text + "Rucksacks_DroneReloadPodInspect".Translate();
        }
    }
}
