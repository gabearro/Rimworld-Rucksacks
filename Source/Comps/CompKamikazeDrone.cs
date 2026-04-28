using Verse;

namespace Rucksacks
{
    public class CompProperties_KamikazeDrone : CompProperties
    {
        public float moveSpeedPerTick = 0.12f;
        public float impactRadius = 0.45f;
        public int packTicks = 120;
        public float explosionRadius = 3.1f;
        public int explosionDamage = 150;
        public float armorPenetration = 0.65f;
        public int shrapnelCount = 24;
        public float shrapnelDamage = 9f;
        public float shrapnelRadius = 4.5f;
        public float shrapnelArmorPenetration = 0.35f;

        public CompProperties_KamikazeDrone()
        {
            compClass = typeof(CompKamikazeDrone);
        }
    }

    public class CompKamikazeDrone : ThingComp
    {
        public CompProperties_KamikazeDrone Props => (CompProperties_KamikazeDrone)props;
    }
}
