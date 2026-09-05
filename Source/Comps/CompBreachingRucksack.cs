using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Rucksacks
{
    public class CompProperties_BreachingRucksack : CompProperties
    {
        public ThingDef deployedThingDef;
        public int deployTicks = 180;

        public CompProperties_BreachingRucksack()
        {
            compClass = typeof(CompBreachingRucksack);
        }
    }

    public class CompBreachingRucksack : ThingComp
    {
        public CompProperties_BreachingRucksack Props => (CompProperties_BreachingRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public ThingDef DeployedThingDef
        {
            get
            {
                if (Props.deployedThingDef == null)
                {
                    Props.deployedThingDef = BreachingChargeThingDefUtility.EnsureRegistered(parent.def?.modContentPack);
                }
                return Props.deployedThingDef;
            }
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Faction != Faction.OfPlayer || wearer.Dead || wearer.Downed || wearer.InMentalState)
            {
                yield break;
            }

            Command_Action command = new Command_Action
            {
                defaultLabel = "Rucksacks_DeployBreachingCharge".Translate(),
                defaultDesc = "Rucksacks_DeployBreachingChargeTimedDesc".Translate(),
                icon = TexCommand.Install,
                action = () => Find.DesignatorManager.Select(new Designator_DeployBreachingRucksack(wearer, this))
            };

            if (DeployedThingDef == null)
            {
                command.Disable("Rucksacks_MissingBreachingChargeThingDef".Translate());
            }

            yield return command;
        }
    }
}
