using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public abstract class CompPackedRucksack : ThingComp, IThingHolder
    {
        private ThingOwner<Apparel> packedApparel;
        private bool packedApparelStored;
        private bool storedQualityValid;
        private QualityCategory storedQuality = QualityCategory.Normal;

        protected CompPackedRucksack()
        {
            packedApparel = new ThingOwner<Apparel>(this);
        }

        public ThingOwner GetDirectlyHeldThings()
        {
            return packedApparel;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, packedApparel);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref packedApparel, "packedApparel", this);
            Scribe_Values.Look(ref packedApparelStored, "packedApparelStored");
            // Retain the old fields for charges and shields deployed by earlier saves.
            Scribe_Values.Look(ref storedQualityValid, "storedQualityValid");
            Scribe_Values.Look(ref storedQuality, "storedQuality", QualityCategory.Normal);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && packedApparel == null)
            {
                packedApparel = new ThingOwner<Apparel>(this);
            }
        }

        public bool TryStorePackedApparel(Apparel apparel)
        {
            if (apparel == null || apparel.Destroyed || packedApparel.Count != 0)
            {
                return false;
            }
            TransferHitPoints(apparel, parent);
            if (!packedApparel.TryAddOrTransfer(apparel, canMergeWithExistingStacks: false))
            {
                return false;
            }

            packedApparelStored = true;
            return true;
        }

        public Apparel TakePackedApparel(ThingDef fallbackDef)
        {
            Apparel apparel;
            if (packedApparel.Count > 0)
            {
                apparel = packedApparel[0];
                packedApparel.Remove(apparel);
            }
            else
            {
                if (packedApparelStored || fallbackDef == null)
                {
                    return null;
                }

                apparel = ThingMaker.MakeThing(fallbackDef) as Apparel;
                if (apparel == null)
                {
                    return null;
                }
                if (storedQualityValid)
                {
                    apparel.TryGetComp<CompQuality>()?.SetQuality(storedQuality, ArtGenerationContext.Colony);
                }
            }

            packedApparelStored = false;
            TransferHitPoints(parent, apparel);
            return apparel;
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            packedApparel?.ClearAndDestroyContents();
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
