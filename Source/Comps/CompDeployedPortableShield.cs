using RimWorld;
using UnityEngine;
using Verse;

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

    public class CompDeployedPortableShield : ThingComp
    {
        private bool storedQualityValid;
        private QualityCategory storedQuality = QualityCategory.Normal;

        public CompProperties_DeployedPortableShield Props => (CompProperties_DeployedPortableShield)props;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref storedQualityValid, "storedQualityValid");
            Scribe_Values.Look(ref storedQuality, "storedQuality", QualityCategory.Normal);
        }

        public void StorePackedApparelState(Apparel apparel, Thing shield)
        {
            TransferHitPoints(apparel, shield);

            CompQuality quality = apparel?.TryGetComp<CompQuality>();
            storedQualityValid = quality != null;
            if (storedQualityValid)
            {
                storedQuality = quality.Quality;
            }
        }

        public void ApplyPackedApparelState(Apparel apparel, Thing shield)
        {
            TransferHitPoints(shield, apparel);

            CompQuality quality = apparel?.TryGetComp<CompQuality>();
            if (storedQualityValid && quality != null)
            {
                quality.SetQuality(storedQuality, ArtGenerationContext.Colony);
            }
        }

        private static void TransferHitPoints(Thing source, Thing target)
        {
            if (source == null || target == null || source.MaxHitPoints <= 0 || target.MaxHitPoints <= 0)
            {
                return;
            }

            float hitPointPercent = Mathf.Clamp01((float)source.HitPoints / source.MaxHitPoints);
            target.HitPoints = Mathf.Clamp(Mathf.RoundToInt(target.MaxHitPoints * hitPointPercent), 1, target.MaxHitPoints);
        }
    }
}
