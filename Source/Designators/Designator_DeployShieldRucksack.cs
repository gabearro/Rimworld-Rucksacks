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
            defaultLabel = "Rucksacks_DeployShield".Translate();
            defaultDesc = "Rucksacks_DeployShieldDesc".Translate();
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
                return "Rucksacks_CannotDeployShieldOtherMap".Translate();
            }
            if (!RucksackUtility.CanDeployShieldAt(c, wearer.Map, comp.Props.deployedThingDef, placingRot, out reason))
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

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployShield, comp, c);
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
                reason = "Rucksacks_MissingDeployedShieldThingDef".Translate();
                return false;
            }
            if (wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState || !wearer.Spawned)
            {
                reason = "Rucksacks_SelectedPawnCannotDeployShield".Translate();
                return false;
            }
            if (RucksackUtility.GetPortableShieldComp(wearer) != comp)
            {
                reason = "Rucksacks_SelectedPawnNoLongerWearingRucksack".Translate();
                return false;
            }
            return true;
        }
    }
}
