using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class WorkGiver_ReloadDroneRucksack : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            if (comp == null || comp.DronesRemaining > 0 || !comp.CanReload)
            {
                return true;
            }

            ThingDef reloadThingDef = comp.Props.reloadThingDef;
            if (reloadThingDef == null)
            {
                return true;
            }

            if (RucksackUtility.FindInventoryDroneReloadPod(pawn, reloadThingDef) != null)
            {
                return false;
            }

            List<Thing> mapPods = pawn.Map?.listerThings.ThingsOfDef(reloadThingDef);
            if (mapPods == null)
            {
                return true;
            }
            for (int i = 0; i < mapPods.Count; i++)
            {
                Thing mapPod = mapPods[i];
                if (mapPod != null && !mapPod.Destroyed && mapPod.stackCount > 0)
                {
                    return false;
                }
            }
            return true;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            ThingDef reloadThingDef = comp?.Props.reloadThingDef;
            if (reloadThingDef == null)
            {
                yield break;
            }

            if (pawn?.Map == null)
            {
                yield break;
            }

            List<Thing> mapPods = pawn.Map.listerThings.ThingsOfDef(reloadThingDef);
            for (int i = 0; i < mapPods.Count; i++)
            {
                yield return mapPods[i];
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            return comp != null &&
                comp.DronesRemaining <= 0 &&
                RucksackUtility.CanReloadDroneRucksackFrom(pawn, t, out _, forced);
        }

        public override Job NonScanJob(Pawn pawn)
        {
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            if (comp == null || comp.DronesRemaining > 0)
            {
                return null;
            }

            Thing pod = RucksackUtility.FindInventoryDroneReloadPod(pawn, comp.Props.reloadThingDef);
            return pod != null && RucksackUtility.TryMakeReloadDroneRucksackJob(pawn, pod, out Job job, out _)
                ? job : null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return RucksackUtility.TryMakeReloadDroneRucksackJob(pawn, t, out Job job, out _, forced) ? job : null;
        }
    }
}
