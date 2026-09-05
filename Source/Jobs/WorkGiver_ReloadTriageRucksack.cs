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
            if (comp == null || !comp.CanReload)
            {
                return true;
            }

            if (CompTriageRucksack.FindMedicineInInventory(pawn) != null)
            {
                return false;
            }

            return RucksackUtility.FindMapTriageReloadMedicine(pawn, forced) == null;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            Thing inventoryMedicine = CompTriageRucksack.FindMedicineInInventory(pawn);
            if (inventoryMedicine != null)
            {
                yield return inventoryMedicine;
            }

            if (pawn?.Map == null)
            {
                yield break;
            }

            List<ThingDef> thingDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < thingDefs.Count; i++)
            {
                ThingDef thingDef = thingDefs[i];
                if (thingDef == null || !thingDef.IsMedicine)
                {
                    continue;
                }

                List<Thing> medicines = pawn.Map.listerThings.ThingsOfDef(thingDef);
                for (int j = 0; j < medicines.Count; j++)
                {
                    yield return medicines[j];
                }
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.CanReloadTriageRucksackFrom(pawn, t, out _, forced);
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.TryMakeReloadTriageRucksackJob(pawn, t, out Job job, out _, forced) ? job : null;
        }
    }
}
