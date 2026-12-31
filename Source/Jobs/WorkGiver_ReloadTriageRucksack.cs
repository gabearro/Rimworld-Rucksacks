using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class WorkGiver_ReloadTriageRucksack : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            CompTriageRucksack comp = RucksackUtility.GetTriageRucksackComp(pawn);
            if (comp == null || (forced ? !comp.CanReload : !comp.NeedsAutoReload))
            {
                return true;
            }

            return !RucksackUtility.TryFindTriageReloadMedicine(pawn, comp, out _, out _, forced);
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            CompTriageRucksack comp = RucksackUtility.GetTriageRucksackComp(pawn);
            if (comp?.NeedsAutoReload == true &&
                RucksackUtility.TryFindTriageReloadMedicine(pawn, comp, out Thing medicine, out _) && medicine.Spawned)
            {
                yield return medicine;
            }
        }

        public override Job NonScanJob(Pawn pawn)
        {
            CompTriageRucksack comp = RucksackUtility.GetTriageRucksackComp(pawn);
            if (comp?.NeedsAutoReload == true &&
                RucksackUtility.TryFindTriageReloadMedicine(pawn, comp, out Thing medicine, out _) &&
                RucksackUtility.IsInPawnInventory(pawn, medicine))
            {
                return RucksackUtility.MakeReloadTriageRucksackJob(pawn, comp, medicine);
            }
            return null;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            CompTriageRucksack comp = RucksackUtility.GetTriageRucksackComp(pawn);
            return comp != null && (forced || comp.NeedsAutoReload) &&
                RucksackUtility.CanReloadTriageRucksackFrom(pawn, t, out _, forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return HasJobOnThing(pawn, t, forced) &&
                RucksackUtility.TryMakeReloadTriageRucksackJob(pawn, t, out Job job, out _, forced) ? job : null;
        }
    }
}
