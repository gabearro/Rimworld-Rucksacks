using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace Rucksacks
{
    public static class RucksackCombatExtendedWeaponUtility
    {
        private const BindingFlags PublicInstance = BindingFlags.Instance | BindingFlags.Public;

        private static object Property(object value, string name) => value?.GetType().GetProperty(name, PublicInstance)?.GetValue(value, null);
        private static object Field(object value, string name) => value?.GetType().GetField(name, PublicInstance)?.GetValue(value);

        public static List<object> FireModes(ThingComp comp)
        {
            List<object> modes = new List<object>();
            if (Property(comp, "AvailableFireModes") is IEnumerable available)
            {
                foreach (object mode in available) modes.Add(mode);
            }
            return modes;
        }

        public static object FireMode(ThingComp comp) => Property(comp, "CurrentFireMode");

        public static bool SetFireMode(ThingComp comp, object mode)
        {
            PropertyInfo property = comp?.GetType().GetProperty("CurrentFireMode", PublicInstance);
            if (mode == null || property?.CanWrite != true || !property.PropertyType.IsInstanceOfType(mode) || !FireModes(comp).Contains(mode)) return false;
            property.SetValue(comp, mode, null);
            return true;
        }

        public static bool UsesAmmo(ThingComp comp) => !(Property(comp, "UseAmmo") is bool enabled) || enabled;
        public static int MagazineCount(ThingComp comp) => Property(comp, "CurMagCount") is int count ? count : 0;
        public static int MagazineSize(ThingComp comp) => Property(comp, "MagSize") is int size ? size : 0;
        public static ThingDef CurrentAmmo(ThingComp comp) => Property(comp, "CurrentAmmo") as ThingDef;
        public static ThingDef SelectedAmmo(ThingComp comp) => Property(comp, "SelectedAmmo") as ThingDef;
        public static bool ReloadsOneAtATime(ThingComp comp) => Field(comp?.props, "reloadOneAtATime") is bool single && single;

        public static List<ThingDef> AmmoDefinitions(ThingComp comp)
        {
            List<ThingDef> result = new List<ThingDef>();
            object set = Property(comp, "CurAmmoSet") ?? Field(comp?.props, "ammoSet");
            if (Field(set, "ammoTypes") is IEnumerable links)
            {
                foreach (object link in links)
                {
                    if (Field(link, "ammo") is ThingDef def && !result.Contains(def)) result.Add(def);
                }
            }
            return result;
        }

        public static int CarriedAmmoCount(Pawn pawn, ThingDef def)
        {
            int count = 0;
            if (pawn?.inventory?.innerContainer != null && def != null)
            {
                foreach (Thing thing in pawn.inventory.innerContainer)
                    if (!thing.Destroyed && thing.def == def) count += thing.stackCount;
            }
            return count;
        }

        public static bool SelectAmmo(ThingComp comp, ThingDef def)
        {
            PropertyInfo property = comp?.GetType().GetProperty("SelectedAmmo", PublicInstance);
            if (def == null || property?.CanWrite != true || !property.PropertyType.IsInstanceOfType(def) || !AmmoDefinitions(comp).Contains(def)) return false;
            property.SetValue(comp, def, null);
            return true;
        }

        public static bool CanManualReload(ThingComp comp, Pawn pawn)
        {
            int size = MagazineSize(comp);
            if (comp == null || size <= 0 || comp.GetType().GetMethod("LoadAmmo", PublicInstance, null, new[] { typeof(Thing), typeof(bool) }, null) == null) return false;
            bool switching = UsesAmmo(comp) && CurrentAmmo(comp) != SelectedAmmo(comp);
            if (MagazineCount(comp) >= size && !switching) return false;
            return !UsesAmmo(comp) || CarriedAmmoCount(pawn, SelectedAmmo(comp)) > 0;
        }

        public static bool LoadManually(ThingComp comp, Pawn pawn)
        {
            if (!CanManualReload(comp, pawn)) return false;
            Thing supply = null;
            if (UsesAmmo(comp))
            {
                ThingDef selected = SelectedAmmo(comp);
                foreach (Thing thing in pawn.inventory.innerContainer)
                {
                    if (!thing.Destroyed && thing.stackCount > 0 && thing.def == selected) { supply = thing; break; }
                }
                if (supply == null) return false;
                if (MagazineCount(comp) > 0 && CurrentAmmo(comp) != selected)
                {
                    MethodInfo unload = comp.GetType().GetMethod("TryUnload", PublicInstance, null, new[] { typeof(bool) }, null);
                    if (!(unload?.Invoke(comp, new object[] { true }) is bool unloaded) || !unloaded) return false;
                }
            }
            comp.GetType().GetMethod("LoadAmmo", PublicInstance, null, new[] { typeof(Thing), typeof(bool) }, null)
                .Invoke(comp, new object[] { supply, false });
            return MagazineCount(comp) > 0;
        }
    }
}
