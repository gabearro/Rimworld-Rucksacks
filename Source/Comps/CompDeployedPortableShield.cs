using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_DeployedPortableShield : CompProperties
    {
        public ThingDef packedThingDef;
        public int packTicks = 180;

        public CompProperties_DeployedPortableShield()
        {
            compClass = typeof(CompDeployedPortableShield);
        }
    }

    public class CompDeployedPortableShield : CompPackedRucksack
    {
        public CompProperties_DeployedPortableShield Props => (CompProperties_DeployedPortableShield)props;

        public bool CanPack(Pawn pawn, out string reason)
        {
            reason = null;
            if (parent.DestroyedOrNull() || !parent.Spawned)
            {
                reason = "Rucksacks_PortableShieldInvalid".Translate();
                return false;
            }
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.InMentalState)
            {
                reason = "Rucksacks_PortableShieldCannotPackPawn".Translate();
                return false;
            }
            if (parent.HostileTo(pawn) || pawn.HostileTo(parent))
            {
                reason = "Rucksacks_CannotPackHostilePortableShield".Translate();
                return false;
            }
            if (Props?.packedThingDef == null)
            {
                reason = "Rucksacks_PackPortableShieldMissingRucksackDef".Translate();
                return false;
            }
            if (!pawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_PackPortableShieldNoPath".Translate();
                return false;
            }
            return true;
        }
    }
}
