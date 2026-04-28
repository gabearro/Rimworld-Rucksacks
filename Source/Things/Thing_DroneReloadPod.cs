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
                yield return new FloatMenuOption("Cannot reload drone rucksack: " + reason, null);
                yield break;
            }

            yield return new FloatMenuOption("Reload drone rucksack", () =>
            {
                RucksackUtility.TryStartReloadDroneRucksackJob(selPawn, this, forced: true, showMessages: true);
            }, MenuOptionPriority.High, revalidateClickTarget: this);
        }

        private IEnumerable<FloatMenuOption> GetTakeToInventoryOptions(Pawn selPawn)
        {
            if (!CanTakeToInventory(selPawn, out string reason))
            {
                yield return new FloatMenuOption("Cannot take drone reload pod to inventory: " + reason, null);
                yield break;
            }

            yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption("Take drone reload pod to inventory", () =>
            {
                StartTakeToInventoryJob(selPawn, 1);
            }, MenuOptionPriority.High, revalidateClickTarget: this), selPawn, this, "ReservedBy");

            if (stackCount > 1)
            {
                yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption("Take all drone reload pods to inventory", () =>
                {
                    StartTakeToInventoryJob(selPawn, stackCount);
                }, MenuOptionPriority.High, revalidateClickTarget: this), selPawn, this, "ReservedBy");
            }
        }

        private bool CanTakeToInventory(Pawn pawn, out string reason)
        {
            if (pawn == null || pawn.Dead || pawn.Downed)
            {
                reason = "selected pawn cannot pick it up.";
                return false;
            }
            if (!Spawned || pawn.Map != Map)
            {
                reason = "pod is not available.";
                return false;
            }
            if (!pawn.CanReach(this, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "no path.";
                return false;
            }
            if (!pawn.CanReserve(this, 1, 1))
            {
                reason = "reserved.";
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
            return text + "Reloads a drone rucksack to three drones.";
        }
    }
}
