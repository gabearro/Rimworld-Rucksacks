using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_CryoRucksack : CompProperties
    {
        public int freezeTicks = 240;
        public int autoTriggerLethalThreshold = 6000;
        public int autoTriggerGraceTicks = 600;
        public float autoTriggerNearbyAllyRadius = 12f;

        public CompProperties_CryoRucksack()
        {
            compClass = typeof(CompCryoRucksack);
        }
    }

    public enum FreezeReason
    {
        AutoSelf,
        ManualSelf,
        ManualTarget
    }

    public class CompCryoRucksack : ThingComp
    {
        private int pendingAutoTriggerStartTick = -1;

        public CompProperties_CryoRucksack Props => (CompProperties_CryoRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref pendingAutoTriggerStartTick, "pendingAutoTriggerStartTick", -1);
        }
    }
}
