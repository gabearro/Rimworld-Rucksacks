using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Rucksacks
{
    public class CompProperties_PortableShieldRucksack : CompProperties
    {
        public ThingDef deployedThingDef;
        public int deployTicks = 180;
        public float backShotDamageFactor = 0.45f;
        public float backShotMitigationRearArc = 130f;

        public CompProperties_PortableShieldRucksack()
        {
            compClass = typeof(CompPortableShieldRucksack);
        }
    }

    public class CompPortableShieldRucksack : ThingComp
    {
        public CompProperties_PortableShieldRucksack Props => (CompProperties_PortableShieldRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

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
                defaultLabel = "Deploy shield",
                defaultDesc = "Choose where to deploy this rucksack as portable cover. Deployment takes a short time.",
                icon = TexCommand.Install,
                action = () => Find.DesignatorManager.Select(new Designator_DeployShieldRucksack(wearer, this))
            };

            if (Props.deployedThingDef == null)
            {
                command.Disable("Missing deployed shield ThingDef.");
            }

            yield return command;
        }
    }
}
