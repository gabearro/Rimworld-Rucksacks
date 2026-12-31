using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public static class RucksackReloadPolicyUtility
    {
        public static ThingFilter CreateFilter(Predicate<ThingDef> allows)
        {
            ThingFilter filter = new ThingFilter();
            filter.SetDisallowAll();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (allows(def))
                {
                    filter.SetAllow(def, true);
                }
            }
            return filter;
        }

        public static bool IsDefaultMedicine(ThingDef def)
        {
            return def.IsMedicine && def.GetStatValueAbstract(StatDefOf.MarketValue) <=
                ThingDefOf.MedicineIndustrial.GetStatValueAbstract(StatDefOf.MarketValue);
        }

        public static bool IsMendingSupply(ThingDef def)
        {
            return CompMendingRucksack.ResourceKindFor(def) != MendingResourceKind.None;
        }

        public static bool IsDefaultMendingSupply(ThingDef def)
        {
            return def == ThingDefOf.Steel || def == ThingDefOf.Cloth;
        }

        public static bool IsPreferred(Thing candidate, Thing current, Pawn pawn)
        {
            if (candidate == null)
            {
                return false;
            }
            if (current == null)
            {
                return true;
            }

            int valueComparison = candidate.MarketValue.CompareTo(current.MarketValue);
            if (valueComparison != 0)
            {
                return valueComparison < 0;
            }

            float candidateDistance = RucksackUtility.IsInPawnInventory(pawn, candidate)
                ? 0f : pawn.Position.DistanceToSquared(candidate.Position);
            float currentDistance = RucksackUtility.IsInPawnInventory(pawn, current)
                ? 0f : pawn.Position.DistanceToSquared(current.Position);
            return candidateDistance < currentDistance ||
                (candidateDistance == currentDistance && candidate.thingIDNumber < current.thingIDNumber);
        }

        public static Command_Action MakeCommand(Thing parent, ThingFilter filter, Predicate<ThingDef> supplyType)
        {
            return new Command_Action
            {
                defaultLabel = "Rucksacks_ReloadSupplies".Translate(),
                defaultDesc = "Rucksacks_ReloadSuppliesDesc".Translate(),
                icon = TexCommand.ForbidOff,
                action = () => Find.WindowStack.Add(new Dialog_RucksackReloadPolicy(parent, filter, supplyType))
            };
        }
    }

    public class Dialog_RucksackReloadPolicy : Window
    {
        private readonly Thing rucksack;
        private readonly ThingFilter filter;
        private readonly ThingFilter parentFilter;
        private readonly ThingFilterUI.UIState filterState = new ThingFilterUI.UIState();

        public override Vector2 InitialSize => new Vector2(420f, 620f);

        public Dialog_RucksackReloadPolicy(Thing rucksack, ThingFilter filter, Predicate<ThingDef> supplyType)
        {
            this.rucksack = rucksack;
            this.filter = filter;
            parentFilter = RucksackReloadPolicyUtility.CreateFilter(supplyType);
            doCloseX = true;
            doCloseButton = true;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 28f, 54f),
                "Rucksacks_ReloadSuppliesTitle".Translate(rucksack.LabelCap));
            ThingFilterUI.DoThingFilterConfigWindow(
                new Rect(inRect.x, inRect.y + 58f, inRect.width, inRect.height - 108f),
                filterState, filter, parentFilter, forceHideHitPointsConfig: true, forceHideQualityConfig: true);
        }
    }
}
