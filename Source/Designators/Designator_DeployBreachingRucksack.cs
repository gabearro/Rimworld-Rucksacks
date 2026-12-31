using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Designator_DeployBreachingRucksack : Designator
    {
        private readonly Pawn wearer;
        private readonly CompBreachingRucksack comp;

        public Designator_DeployBreachingRucksack(Pawn wearer, CompBreachingRucksack comp)
        {
            this.wearer = wearer;
            this.comp = comp;
            defaultLabel = "Rucksacks_DeployBreachingCharge".Translate();
            defaultDesc = "Rucksacks_DeployBreachingChargeDesc".Translate();
            icon = TexCommand.Install;
            useMouseIcon = true;
            soundDragSustain = SoundDefOf.Designate_DragStandard;
            soundDragChanged = SoundDefOf.Designate_DragStandard_Changed;
            soundSucceeded = SoundDefOf.Designate_Claim;
            hotKey = KeyBindingDefOf.Misc1;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 c)
        {
            if (!CanUseDesignator(out string reason))
            {
                return reason;
            }
            if (wearer.Map != Map)
            {
                return "Rucksacks_CannotDeployBreachingChargeOtherMap".Translate();
            }

            Thing structure = RucksackUtility.GetBreachableStructureAt(c, wearer.Map);
            if (!RucksackUtility.CanDeployBreachingChargeAt(structure, c, wearer.Map, comp.DeployedThingDef, out reason))
            {
                return reason;
            }
            if (!wearer.CanReach(structure, PathEndMode.Touch, Danger.Deadly))
            {
                return "Rucksacks_NoPathTargetStructure".Translate();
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

            Thing structure = RucksackUtility.GetBreachableStructureAt(c, wearer.Map);
            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployBreachingCharge, comp, structure, c);
            wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            Find.DesignatorManager.Deselect();
        }

        public override void SelectedUpdate()
        {
            GenDraw.DrawNoBuildEdgeLines();
            GenUI.RenderMouseoverBracket();
            DrawPlacementGhost();
        }

        public override bool CanRemainSelected()
        {
            return CanUseDesignator(out _);
        }

        private bool CanUseDesignator(out string reason)
        {
            reason = null;
            if (wearer == null || comp == null || comp.DeployedThingDef == null)
            {
                reason = "Rucksacks_MissingBreachingChargeThingDef".Translate();
                return false;
            }
            if (wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState || !wearer.Spawned)
            {
                reason = "Rucksacks_SelectedPawnCannotDeployCharge".Translate();
                return false;
            }
            if (RucksackUtility.GetBreachingRucksackComp(wearer) != comp)
            {
                reason = "Rucksacks_SelectedPawnNoLongerWearingRucksack".Translate();
                return false;
            }
            return true;
        }

        private void DrawPlacementGhost()
        {
            if (wearer?.Map == null || Map != wearer.Map || comp?.DeployedThingDef == null)
            {
                return;
            }

            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(wearer.Map))
            {
                return;
            }

            Color ghostColor = CanDesignateCell(cell).Accepted
                ? Designator_Place.CanPlaceColor
                : Designator_Place.CannotPlaceColor;
            GhostDrawer.DrawGhostThing(cell, Rot4.North, comp.DeployedThingDef, null, ghostColor, AltitudeLayer.Blueprint);
        }
    }
}
