using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class WorkGiver_ReloadMendingRucksack : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            CompMendingRucksack comp = RucksackUtility.GetMendingRucksackComp(pawn);
            if (comp == null || !comp.NeedsAutoReload)
            {
                return true;
            }

            if (CompMendingRucksack.FindResourceInInventory(pawn, MendingResourceKind.Steel, comp, automatic: true) != null ||
                CompMendingRucksack.FindResourceInInventory(pawn, MendingResourceKind.Fabric, comp, automatic: true) != null)
            {
                return false;
            }

            return RucksackUtility.FindMapMendingReloadResource(pawn, comp, forced, automatic: true) == null;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            CompMendingRucksack comp = RucksackUtility.GetMendingRucksackComp(pawn);
            if (comp == null)
            {
                yield break;
            }

            Thing inventorySteel = CompMendingRucksack.FindResourceInInventory(pawn, MendingResourceKind.Steel, comp, automatic: true);
            if (inventorySteel != null)
            {
                yield return inventorySteel;
            }

            Thing inventoryFabric = CompMendingRucksack.FindResourceInInventory(pawn, MendingResourceKind.Fabric, comp, automatic: true);
            if (inventoryFabric != null)
            {
                yield return inventoryFabric;
            }

            if (pawn?.Map == null)
            {
                yield break;
            }

            List<ThingDef> thingDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < thingDefs.Count; i++)
            {
                ThingDef thingDef = thingDefs[i];
                if (thingDef == null || CompMendingRucksack.ResourceKindFor(thingDef) == MendingResourceKind.None)
                {
                    continue;
                }

                List<Thing> resources = pawn.Map.listerThings.ThingsOfDef(thingDef);
                for (int j = 0; j < resources.Count; j++)
                {
                    yield return resources[j];
                }
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.CanReloadMendingRucksackFrom(pawn, t, out _, forced, automatic: true);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.TryMakeReloadMendingRucksackJob(pawn, t, out Job job, out _, forced, automatic: true) ? job : null;
        }
    }
}
