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
            if (comp == null || (forced ? !comp.CanReload : !comp.NeedsAutoReload))
            {
                return true;
            }

            return !RucksackUtility.TryFindMendingReloadResource(pawn, comp, out _, out _, forced, automatic: !forced);
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            CompMendingRucksack comp = RucksackUtility.GetMendingRucksackComp(pawn);
            if (RucksackUtility.TryFindMendingReloadResource(pawn, comp, out Thing resource, out _, automatic: true) && resource.Spawned)
            {
                yield return resource;
            }
        }

        public override Job NonScanJob(Pawn pawn)
        {
            CompMendingRucksack comp = RucksackUtility.GetMendingRucksackComp(pawn);
            if (RucksackUtility.TryFindMendingReloadResource(pawn, comp, out Thing resource, out _, automatic: true) &&
                RucksackUtility.IsInPawnInventory(pawn, resource))
            {
                return RucksackUtility.MakeReloadMendingRucksackJob(comp, resource);
            }
            return null;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.CanReloadMendingRucksackFrom(pawn, t, out _, forced, automatic: !forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.TryMakeReloadMendingRucksackJob(pawn, t, out Job job, out _, forced, automatic: !forced) ? job : null;
        }
    }
}
