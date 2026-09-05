using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(RecipeWorkerCounter), nameof(RecipeWorkerCounter.CountProducts))]
    public static class RecipeWorkerCounter_CountProducts_DroneReloadPodPatch
    {
        public static bool Prefix(RecipeWorkerCounter __instance, Bill_Production bill, ref int __result)
        {
            ThingDef reloadPodDef = RucksackDefOf.Rucksack_DroneReloadPod;
            if (bill?.recipe?.ProducedThingDef != reloadPodDef)
            {
                return true;
            }

            __result = CountDroneReloadPods(__instance, bill, reloadPodDef);
            return false;
        }

        private static int CountDroneReloadPods(RecipeWorkerCounter counter, Bill_Production bill, ThingDef reloadPodDef)
        {
            int count = 0;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                Map map = maps[i];
                if (map == null || !map.IsPlayerHome)
                {
                    continue;
                }

                count += CountSpawnedPods(counter, bill, reloadPodDef, map);
                count += CountInventoryPods(reloadPodDef, map);
            }

            return count;
        }

        private static int CountSpawnedPods(RecipeWorkerCounter counter, Bill_Production bill, ThingDef reloadPodDef, Map map)
        {
            int count = 0;
            List<Thing> things = map.listerThings.ThingsOfDef(reloadPodDef);
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing != null && !thing.Destroyed && counter.CountValidThing(thing, bill, reloadPodDef))
                {
                    count += thing.stackCount;
                }
            }

            return count;
        }

        private static int CountInventoryPods(ThingDef reloadPodDef, Map map)
        {
            int count = 0;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                ThingOwner<Thing> inventory = pawns[i]?.inventory?.innerContainer;
                if (inventory == null)
                {
                    continue;
                }

                for (int j = 0; j < inventory.Count; j++)
                {
                    Thing thing = inventory[j];
                    if (thing != null && !thing.Destroyed && thing.def == reloadPodDef)
                    {
                        count += thing.stackCount;
                    }
                }
            }

            return count;
        }
    }
}
