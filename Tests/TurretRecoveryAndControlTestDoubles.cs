using Verse;
using Verse.AI;

namespace UnityEngine
{
    public class Texture2D { }
    public struct Color { public static Color white => new(); }
}

namespace Verse
{
    public abstract class MapComponent
    {
        protected Map map;
        protected MapComponent(Map map) { this.map = map; }
        public virtual void ExposeData() { }
        public virtual void MapComponentTick() { }
    }
    public static class Log { public static void Error(string value) { throw new InvalidOperationException(value); } }
    public class Gizmo { }
    public class Command_Action : Gizmo
    {
        public string defaultLabel, defaultDesc, DisabledReason;
        public UnityEngine.Texture2D icon;
        public Action action;
        public void Disable(string reason) { DisabledReason = reason; }
    }
    public class FloatMenuOption
    {
        public string Label;
        public Action action;
        public FloatMenuOption(string label, Action action, MenuOptionPriority priority = MenuOptionPriority.High,
            Thing revalidateClickTarget = null) { Label = label; this.action = action; }
    }
    public enum MenuOptionPriority { High }
    public class FloatMenu
    {
        public List<FloatMenuOption> Options;
        public FloatMenu(List<FloatMenuOption> options) { Options = options; }
    }
    public class WindowStack { public object Last; public void Add(object window) { Last = window; } }
    public static class ContentFinder<T> where T : new()
    { public static T Get(string path, bool reportFailure = true) => new(); }
    public static class TexCommand
    { public static UnityEngine.Texture2D Attack = new(), Install = new(), ClearPrioritizedWork = new(); }
    public class TargetablePawn : Pawn, IAttackTarget { Thing IAttackTarget.Thing => this; }
    public class TargetableStructure : Building, IAttackTarget { Thing IAttackTarget.Thing => this; }
}

namespace CombatExtended
{
    public enum FireMode { SingleFire, BurstFire, FullAuto }
    public class CompFireModes : ThingComp
    {
        public List<FireMode> AvailableFireModes { get; } = new() { FireMode.SingleFire, FireMode.BurstFire, FireMode.FullAuto };
        public FireMode CurrentFireMode { get; set; } = FireMode.BurstFire;
    }
    public class AmmoLink { public ThingDef ammo; }
    public class AmmoSet { public List<AmmoLink> ammoTypes = new(); }
    public class AmmoProps { public bool reloadOneAtATime; public AmmoSet ammoSet = new(); }
    public class CompAmmoUser : ThingComp
    {
        public static bool OwnerPatchEnabled = true;
        public Pawn Wielder
        {
            get
            {
                Pawn caster = parent?.Equippable.PrimaryVerb.caster as Pawn;
                Pawn inventoryOwner = (parent?.holdingOwner?.Owner as Pawn_InventoryTracker)?.pawn;
                Pawn result = inventoryOwner == null || inventoryOwner == caster ? caster : null;
                if (OwnerPatchEnabled) Rucksacks.CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Postfix(this, ref result);
                return result;
            }
        }
        public Pawn Holder
        {
            get
            {
                Pawn result = Wielder ?? (parent?.holdingOwner?.Owner as Pawn_InventoryTracker)?.pawn;
                if (OwnerPatchEnabled) Rucksacks.CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Postfix(this, ref result);
                return result;
            }
        }
        public bool UseAmmo { get; set; } = true;
        public bool HasMagazine => MagSize > 0;
        public bool CanBeFiredNow => HasMagazine ? CurMagCount > 0 : HasAmmo || !UseAmmo;
        public bool HasAmmo => Rucksacks.RucksackCombatExtendedWeaponUtility.CarriedAmmoCount(Holder, SelectedAmmo) > 0;
        public float ReloadTime { get; set; } = 2f;
        public int CurMagCount { get; set; } = 4;
        public int MagSize { get; set; } = 10;
        public ThingDef CurrentAmmo { get; set; }
        public ThingDef SelectedAmmo { get; set; }
        public AmmoSet CurAmmoSet => ((AmmoProps)props).ammoSet;
        public int Loads, Unloads;
        public bool RejectUnload;
        private Thing ammoToBeDeleted;
        public CompAmmoUser() { props = new AmmoProps(); }
        public bool TryPrepareShot()
        {
            if (HasMagazine) return CurMagCount > 0;
            if (!UseAmmo) return true;
            Thing supply = Holder?.inventory.innerContainer.FirstOrDefault(thing => !thing.Destroyed && thing.def == SelectedAmmo);
            if (supply == null) return false;
            ammoToBeDeleted = supply.SplitOff(1);
            return true;
        }
        public void Notify_ShotFired(int ammoConsumed = 1)
        {
            if (Wielder == null) throw new InvalidOperationException("CE shot fired without a wielder.");
            if (HasMagazine) CurMagCount = Math.Max(0, CurMagCount - ammoConsumed);
            else if (ammoToBeDeleted != null)
            {
                ammoToBeDeleted.holdingOwner?.Remove(ammoToBeDeleted);
                ammoToBeDeleted.Destroy();
                ammoToBeDeleted = null;
                Holder.TryGetComp<CompInventory>()?.UpdateInventory();
            }
        }
        public bool TryUnload(bool forceUnload)
        {
            if (Holder == null) throw new InvalidOperationException("Unloading requires the actual wearer as caster.");
            if (RejectUnload) return false;
            Holder.inventory.innerContainer.TryAdd(new Thing { def = CurrentAmmo, stackCount = CurMagCount, Spawned = false, Map = null });
            Unloads++;
            CurMagCount = 0;
            return true;
        }
        public void LoadAmmo(Thing ammo, bool emptyMag)
        {
            if (Holder == null) throw new InvalidOperationException("Loading requires the actual wearer as caster.");
            int count = ((AmmoProps)props).reloadOneAtATime ? 1 : MagSize - CurMagCount;
            if (UseAmmo)
            {
                if (!Holder.inventory.innerContainer.Contains(ammo)) throw new InvalidOperationException("Wrong ammunition owner.");
                count = Math.Min(count, ammo.stackCount);
                ammo.stackCount -= count;
                if (ammo.stackCount == 0) { Holder.inventory.innerContainer.Remove(ammo); ammo.Destroy(); }
                CurrentAmmo = ammo.def;
            }
            CurMagCount += count;
            Loads++;
        }
    }
}
