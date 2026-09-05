using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch(typeof(GenUI), nameof(GenUI.ThingsUnderMouse))]
    public static class GenUI_ThingsUnderMouse_AutoTurretRucksackMountPatch
    {
        public static void Postfix(ref List<Thing> __result)
        {
            RemoveAutoTurretMounts(__result);
        }

        private static void RemoveAutoTurretMounts(List<Thing> things)
        {
            if (things == null)
            {
                return;
            }

            for (int i = things.Count - 1; i >= 0; i--)
            {
                if (things[i] is Thing_AutoTurretRucksackMount)
                {
                    things.RemoveAt(i);
                }
            }
        }
    }

    [HarmonyPatch(typeof(ThingSelectionUtility), nameof(ThingSelectionUtility.SelectableByMapClick))]
    public static class ThingSelectionUtility_SelectableByMapClick_AutoTurretRucksackMountPatch
    {
        public static bool Prefix(Thing t, ref bool __result)
        {
            if (t is Thing_AutoTurretRucksackMount)
            {
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Selector), "SelectableObjectsUnderMouse")]
    public static class Selector_SelectableObjectsUnderMouse_AutoTurretRucksackMountPatch
    {
        public static void Postfix(ref IEnumerable<object> __result)
        {
            __result = FilterAutoTurretMounts(__result);
        }

        private static IEnumerable<object> FilterAutoTurretMounts(IEnumerable<object> objects)
        {
            if (objects == null)
            {
                yield break;
            }

            foreach (object obj in objects)
            {
                if (obj is Thing_AutoTurretRucksackMount)
                {
                    continue;
                }

                yield return obj;
            }
        }
    }

    [HarmonyPatch(typeof(Selector), "SelectableObjectsAt", typeof(IntVec3), typeof(Map))]
    public static class Selector_SelectableObjectsAt_AutoTurretRucksackMountPatch
    {
        public static void Postfix(ref IEnumerable<object> __result)
        {
            __result = FilterAutoTurretMounts(__result);
        }

        private static IEnumerable<object> FilterAutoTurretMounts(IEnumerable<object> objects)
        {
            if (objects == null)
            {
                yield break;
            }

            foreach (object obj in objects)
            {
                if (obj is Thing_AutoTurretRucksackMount)
                {
                    continue;
                }

                yield return obj;
            }
        }
    }
}
