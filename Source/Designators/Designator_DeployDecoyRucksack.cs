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
            defaultLabel = "Deploy decoy";
            defaultDesc = "Choose where to deploy a target decoy.";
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
                return "Cannot deploy decoy on another map.";
            }
            if (!RucksackUtility.CanDeployDecoyAt(c, wearer.Map, comp.Props.decoyThingDef, out reason))
            {
                return reason;
            }
            if (!wearer.CanReach(c, PathEndMode.Touch, Danger.Deadly))
            {
                return "No path to deployment site.";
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

            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_DeployDecoy, c);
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
                reason = "Missing decoy ThingDef.";
                return false;
            }
            if (wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState || !wearer.Spawned)
            {
                reason = "Selected pawn cannot deploy a decoy right now.";
                return false;
            }
            if (RucksackUtility.GetDecoyRucksackComp(wearer) != comp)
            {
                reason = "Selected pawn is no longer wearing this rucksack.";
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
