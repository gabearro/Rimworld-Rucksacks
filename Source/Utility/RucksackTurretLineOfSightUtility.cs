using System;
using System.Collections.Generic;
using Verse;

namespace Rucksacks
{
    internal static class RucksackTurretLineOfSightUtility
    {
        private const string EdEmbrasureDefName = "ED_Embrasure";

        public static bool TryFindShootLineThroughEmbrasures(
            Verb verb,
            IntVec3 root,
            LocalTargetInfo target,
            bool ignoreRange,
            out ShootLine shootLine)
        {
            shootLine = default(ShootLine);

            if (!TryGetAutoTurretContext(verb, out Thing_AutoTurretRucksackMount mount, out Map map))
            {
                return false;
            }
            if (!target.IsValid || target.Cell == root || !root.InBounds(map) || !target.Cell.InBounds(map))
            {
                return false;
            }
            if (target.HasThing && (target.Thing.Destroyed || !target.Thing.Spawned || target.Thing.Map != map))
            {
                return false;
            }
            if (!ignoreRange && !IsInVerbRange(root, target.Cell, verb))
            {
                return false;
            }
            if (!LineBlockedOnlyByEmbrasures(root, target.Cell, map))
            {
                return false;
            }

            shootLine = new ShootLine(root, target.Cell);
            RucksackDebug.TraceThrottled(
                "auto-turret.embrasure-los." + (mount.OwnerComp?.parent?.ThingID ?? mount.ThingID),
                "Auto turret rucksack allowing line of fire through embrasure from " + root + " to " + target.Cell + ".",
                600);
            return true;
        }

        private static bool TryGetAutoTurretContext(Verb verb, out Thing_AutoTurretRucksackMount mount, out Map map)
        {
            mount = verb?.caster as Thing_AutoTurretRucksackMount;
            map = mount?.Map;
            if (mount == null || mount.Destroyed || !mount.Spawned || mount.OwnerComp == null || map == null)
            {
                return false;
            }

            Pawn wearer = mount.OwnerComp.Wearer;
            return wearer != null && wearer.Spawned && !wearer.Dead && wearer.Map == map && mount.Position == wearer.Position;
        }

        private static bool IsInVerbRange(IntVec3 root, IntVec3 targetCell, Verb verb)
        {
            if (verb?.verbProps == null)
            {
                return false;
            }

            float distance = root.DistanceTo(targetCell);
            return distance <= verb.verbProps.range && distance >= verb.verbProps.minRange;
        }

        private static bool LineBlockedOnlyByEmbrasures(IntVec3 root, IntVec3 targetCell, Map map)
        {
            bool foundEmbrasureBlocker = false;
            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(root, targetCell))
            {
                if (cell == root || cell == targetCell)
                {
                    continue;
                }
                if (!cell.InBounds(map))
                {
                    return false;
                }
                if (cell.CanBeSeenOverFast(map))
                {
                    continue;
                }
                if (!CellHasShootThroughEmbrasure(cell, map))
                {
                    return false;
                }

                foundEmbrasureBlocker = true;
            }

            return foundEmbrasureBlocker;
        }

        private static bool CellHasShootThroughEmbrasure(IntVec3 cell, Map map)
        {
            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (IsShootThroughEmbrasure(things[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsShootThroughEmbrasure(Thing thing)
        {
            ThingDef def = thing?.def;
            if (def?.building == null)
            {
                return false;
            }
            if (def.defName == EdEmbrasureDefName)
            {
                return true;
            }

            return ContainsIgnoreCase(def.defName, "embrasure") ||
                ContainsIgnoreCase(def.label, "embrasure") ||
                ContainsIgnoreCase(def.graphicData?.texPath, "embrasure") ||
                ContainsIgnoreCase(def.uiIconPath, "embrasure");
        }

        private static bool ContainsIgnoreCase(string value, string fragment)
        {
            return !value.NullOrEmpty() &&
                value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
