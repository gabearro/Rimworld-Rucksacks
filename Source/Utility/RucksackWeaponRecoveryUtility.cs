using RimWorld;
using Verse;

namespace Rucksacks
{
    public sealed class RucksackWeaponRecoveryContext
    {
        public Map Map;
        public IntVec3 Cell;
        public ThingOwner Container;
        public Pawn Wearer;
    }

    public static class RucksackWeaponRecoveryUtility
    {
        public static RucksackWeaponRecoveryContext Capture(ThingWithComps rucksack)
        {
            Pawn wearer = (rucksack as Apparel)?.Wearer;
            ThingOwner container = wearer?.inventory?.innerContainer;
            if (container == null && !(rucksack?.ParentHolder is Pawn_ApparelTracker))
            {
                container = rucksack?.holdingOwner;
            }
            return new RucksackWeaponRecoveryContext
            {
                Map = rucksack?.MapHeld,
                Cell = rucksack?.PositionHeld ?? IntVec3.Invalid,
                Container = container,
                Wearer = wearer
            };
        }

        public static void Recover(ThingWithComps gun, RucksackWeaponRecoveryContext context, DestroyMode mode)
        {
            if (gun.DestroyedOrNull()) return;
            if (mode == DestroyMode.Vanish)
            {
                gun.Destroy(DestroyMode.Vanish);
                return;
            }

            Map map = context?.Map;
            IntVec3 cell = context?.Cell ?? IntVec3.Invalid;
            if (map != null && cell.InBounds(map) && GenPlace.TryPlaceThing(gun, cell, map, ThingPlaceMode.Near)) return;
            if (context?.Container?.TryAddOrTransfer(gun, canMergeWithExistingStacks: false) == true) return;
            if (map != null)
            {
                map.GetComponent<RucksackWeaponRecoveryMapComponent>().Store(gun, cell);
                return;
            }

            // No map or surviving holder remains, as when an unowned world item is destroyed.
            gun.Destroy(DestroyMode.Vanish);
        }
    }
}
