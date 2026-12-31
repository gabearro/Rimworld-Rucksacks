using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Designator_DeployDecoyRucksack : Designator_Place
    {
        private readonly Pawn wearer;
        private readonly CompDecoyRucksack comp;

        public override BuildableDef PlacingDef => comp?.Props.decoyThingDef;

        public override ThingStyleDef ThingStyleDefForPreview => null;

        public override ThingDef StuffDef => null;

        public Designator_DeployDecoyRucksack(Pawn wearer, CompDecoyRucksack comp)
        {
            this.wearer = wearer;
            this.comp = comp;
            defaultLabel = "Rucksacks_DeployDecoy".Translate();
            defaultDesc = "Rucksacks_DeployDecoyDesc".Translate();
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
                return "Rucksacks_CannotDeployDecoyOtherMap".Translate();
            }
            if (!RucksackUtility.CanDeployDecoyAt(c, wearer.Map, comp.Props.decoyThingDef, out reason))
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

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployDecoy, comp, c);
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
            if (wearer == null || comp == null || comp.Props.decoyThingDef == null)
            {
                reason = "Rucksacks_MissingDecoyThingDef".Translate();
                return false;
            }
            if (wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState || !wearer.Spawned)
            {
                reason = "Rucksacks_SelectedPawnCannotDeployDecoy".Translate();
                return false;
            }
            if (RucksackUtility.GetDecoyRucksackComp(wearer) != comp)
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
