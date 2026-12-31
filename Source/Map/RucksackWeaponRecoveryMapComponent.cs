using System.Collections.Generic;
using Verse;

namespace Rucksacks
{
    public class RucksackWeaponRecoveryMapComponent : MapComponent, IThingHolder
    {
        private ThingOwner<ThingWithComps> pendingWeapons;

        public RucksackWeaponRecoveryMapComponent(Map map) : base(map)
        {
            pendingWeapons = new ThingOwner<ThingWithComps>(this);
        }

        public IThingHolder ParentHolder => null;

        public ThingOwner GetDirectlyHeldThings() => pendingWeapons;

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, pendingWeapons);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref pendingWeapons, "pendingWeapons", this);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && pendingWeapons == null)
            {
                pendingWeapons = new ThingOwner<ThingWithComps>(this);
            }
        }

        public void Store(ThingWithComps gun, IntVec3 cell)
        {
            gun.Position = cell.InBounds(map) ? cell : map.Center;
            if (!pendingWeapons.TryAddOrTransfer(gun, canMergeWithExistingStacks: false))
            {
                Log.Error("[Rucksacks] Could not retain recovered mounted weapon " + gun + ".");
            }
        }

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 60 != 0) return;
            for (int i = pendingWeapons.Count - 1; i >= 0; i--)
            {
                ThingWithComps gun = pendingWeapons[i];
                pendingWeapons.TryDrop(gun, gun.Position, map, ThingPlaceMode.Near, out _);
            }
        }
    }
}
