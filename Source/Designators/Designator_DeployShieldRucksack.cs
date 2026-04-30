using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Designator_DeployShieldRucksack : Designator_Place
    {
        private readonly Pawn wearer;
        private readonly CompPortableShieldRucksack comp;

        public override BuildableDef PlacingDef => comp?.Props.deployedThingDef;

        public override ThingStyleDef ThingStyleDefForPreview => null;

        public override ThingDef StuffDef => null;

        public Designator_DeployShieldRucksack(Pawn wearer, CompPortableShieldRucksack comp)
        {
            this.wearer = wearer;
            this.comp = comp;
            defaultLabel = "Deploy shield";
            defaultDesc = "Choose where to deploy this rucksack as portable cover.";
            icon = TexCommand.Install;
            useMouseIcon = true;
            placingRot = wearer?.Rotation ?? Rot4.South;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 c)
        {
            if (!CanUseDesignator(out string reason))
            {
                return reason;
            }
            if (wearer.Map != Map)
            {
                return "Cannot deploy portable shield on another map.";
            }
            if (!RucksackUtility.CanDeployShieldAt(c, wearer.Map, comp.Props.deployedThingDef, placingRot, out reason))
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

            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_DeployShield, c);
            job.overrideFacing = placingRot;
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
            if (wearer == null || comp == null || comp.Props.deployedThingDef == null)
            {
                reason = "Missing deployed shield ThingDef.";
                return false;
            }
            if (wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState || !wearer.Spawned)
            {
                reason = "Selected pawn cannot deploy the shield right now.";
                return false;
            }
            if (RucksackUtility.GetPortableShieldComp(wearer) != comp)
            {
                reason = "Selected pawn is no longer wearing this rucksack.";
                return false;
            }
            return true;
        }
    }
}
