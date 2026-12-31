using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Designator_DeployDroneRucksack : Designator_Place
    {
        private readonly Pawn wearer;
        private readonly CompDroneRucksack comp;

        public override BuildableDef PlacingDef => comp?.Props.droneThingDef;

        public override ThingStyleDef ThingStyleDefForPreview => null;

        public override ThingDef StuffDef => null;

        public Designator_DeployDroneRucksack(Pawn wearer, CompDroneRucksack comp)
        {
            this.wearer = wearer;
            this.comp = comp;
            defaultLabel = "Rucksacks_DeployDrone".Translate();
            defaultDesc = "Rucksacks_DeployDroneDesc".Translate();
            icon = TexCommand.Install;
            useMouseIcon = true;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 c)
        {
            if (!CanUseDesignator(out string reason))
            {
                return reason;
            }
            if (wearer.Map != Map)
            {
                return "Rucksacks_CannotDeployDroneOtherMap".Translate();
            }
            if (!RucksackUtility.CanDeployDroneAt(c, wearer.Map, comp.Props.droneThingDef, out reason))
            {
                return reason;
            }
            if (!wearer.CanReach(c, PathEndMode.Touch, Danger.Deadly))
            {
                return "Rucksacks_NoPathDeploymentSite".Translate();
            }
            return AcceptanceReport.WasAccepted;
        }

        public override void DesignateSingleCell(IntVec3 c)
        {
            AcceptanceReport report = CanDesignateCell(c);
            if (!report.Accepted)
            {
                Messages.Message(report.Reason, MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployDrone, comp, c);
            wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            Find.DesignatorManager.Deselect();
        }

        public override bool CanRemainSelected()
        {
            return CanUseDesignator(out _);
        }

        private bool CanUseDesignator(out string reason)
        {
            reason = null;
            if (wearer == null || comp == null || comp.Props.droneThingDef == null)
            {
                reason = "Rucksacks_MissingDroneThingDef".Translate();
                return false;
            }
            if (wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState || !wearer.Spawned)
            {
                reason = "Rucksacks_SelectedPawnCannotDeployDrone".Translate();
                return false;
            }
            if (RucksackUtility.GetDroneRucksackComp(wearer) != comp)
            {
                reason = "Rucksacks_SelectedPawnNoLongerWearingRucksack".Translate();
                return false;
            }
            if (!comp.CanDeploy(out reason))
            {
                return false;
            }
            return true;
        }
    }
}
