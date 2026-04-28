using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    internal static class BreachingChargeThingDefUtility
    {
        internal const string DefName = "Rucksack_DeployedBreachingCharge";

        private const int CountdownTicks = 300;
        private const float ExplosiveRadius = 2.9f;
        private const float ExplosiveDamage = 650f;
        private const float EvacuationRadius = 5f;
        private const string CombatExtendedExplosivePropsClassName = "CombatExtended.CompProperties_ExplosiveCE";
        private const string CombatExtendedFragmentsPropsClassName = "CombatExtended.CompProperties_Fragments";

        private static ThingDef generatedFallbackDef;
        private static bool fallbackLogged;

        internal static ThingDef EnsureRegistered(ModContentPack modContentPack = null)
        {
            modContentPack = modContentPack ?? FindOwnModContentPack();
            ThingDef existingDef = DefDatabase<ThingDef>.GetNamedSilentFail(DefName);
            if (existingDef != null)
            {
                if (existingDef.modContentPack == null && modContentPack != null)
                {
                    existingDef.modContentPack = modContentPack;
                }
                EnsureCombatExtendedStats(existingDef);
                EnsureCombatExtendedComps(existingDef);
                return existingDef;
            }

            if (generatedFallbackDef != null)
            {
                return generatedFallbackDef;
            }

            ThingDef fallbackDef = MakeFallbackDef(modContentPack);
            try
            {
                fallbackDef.PostLoad();
                DefDatabase<ThingDef>.Add(fallbackDef);
                fallbackDef.ResolveReferences();
                RegisterThingCategory(fallbackDef);
            }
            catch (Exception ex)
            {
                Log.Error("[Rucksacks] Failed to register generated breaching charge ThingDef. " + ex);
            }

            generatedFallbackDef = fallbackDef;
            if (!fallbackLogged)
            {
                fallbackLogged = true;
                Log.Message("[Rucksacks] Generated fallback ThingDef for " + DefName + ".");
            }
            return generatedFallbackDef;
        }

        private static ThingDef MakeFallbackDef(ModContentPack modContentPack)
        {
            List<CompProperties> comps = new List<CompProperties>
            {
                new CompProperties_BreachingCharge
                {
                    armTicks = 60,
                    countdownTicks = CountdownTicks,
                    evacuationRadius = EvacuationRadius
                }
            };
            AddCompatibleExplosiveComps(comps);

            ThingDef def = new ThingDef
            {
                defName = DefName,
                label = "breaching charge",
                description = "A shaped explosive charge attached to a structure. Right-click it with a colonist to arm a five second countdown.",
                thingClass = typeof(Thing_BreachingCharge),
                category = ThingCategory.Item,
                tickerType = TickerType.Normal,
                altitudeLayer = AltitudeLayer.BuildingOnTop,
                drawerType = DrawerType.MapMeshOnly,
                selectable = true,
                stackLimit = 1,
                size = IntVec2.One,
                destroyable = true,
                useHitPoints = true,
                isSaveable = true,
                modContentPack = modContentPack,
                generated = true,
                graphicData = new GraphicData
                {
                    texPath = "Things/Rucksacks/DeployedBreachingCharge",
                    graphicClass = typeof(Graphic_Single),
                    drawSize = Vector2.one
                },
                statBases = new List<StatModifier>
                {
                    new StatModifier { stat = StatDefOf.MaxHitPoints, value = 60f },
                    new StatModifier { stat = StatDefOf.Mass, value = 3.5f },
                    new StatModifier { stat = StatDefOf.Flammability, value = 1f }
                },
                comps = comps
            };

            ThingCategoryDef itemsMisc = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("ItemsMisc");
            if (itemsMisc != null)
            {
                def.thingCategories = new List<ThingCategoryDef> { itemsMisc };
            }

            EnsureCombatExtendedStats(def);
            return def;
        }

        private static CompProperties_Explosive MakeExplosiveProps()
        {
            return new CompProperties_Explosive
            {
                explosiveRadius = ExplosiveRadius,
                explosiveDamageType = DamageDefOf.Bomb,
                damageAmountBase = Mathf.RoundToInt(ExplosiveDamage),
                armorPenetrationBase = 2f,
                applyDamageToExplosionCellsNeighbors = true,
                damageFalloff = false,
                chanceToStartFire = 0f,
                startWickHitPointsPercent = -1f,
                wickTicks = new IntRange(CountdownTicks, CountdownTicks),
                drawWick = true
            };
        }

        private static void AddCompatibleExplosiveComps(List<CompProperties> comps)
        {
            if (TryMakeCombatExtendedExplosiveProps(out CompProperties combatExtendedExplosiveProps))
            {
                comps.Add(combatExtendedExplosiveProps);
                if (TryMakeCombatExtendedFragmentsProps(out CompProperties combatExtendedFragmentsProps))
                {
                    comps.Add(combatExtendedFragmentsProps);
                }
                return;
            }

            comps.Add(MakeExplosiveProps());
        }

        private static void EnsureCombatExtendedComps(ThingDef def)
        {
            Type explosivePropsType = FindLoadedType(CombatExtendedExplosivePropsClassName);
            if (explosivePropsType == null)
            {
                return;
            }

            if (def.comps == null)
            {
                def.comps = new List<CompProperties>();
            }

            for (int i = def.comps.Count - 1; i >= 0; i--)
            {
                if (def.comps[i] is CompProperties_Explosive)
                {
                    def.comps.RemoveAt(i);
                }
            }

            if (!HasCompProperties(def, explosivePropsType) &&
                TryMakeCombatExtendedExplosiveProps(out CompProperties combatExtendedExplosiveProps))
            {
                def.comps.Add(combatExtendedExplosiveProps);
                combatExtendedExplosiveProps.ResolveReferences(def);
            }

            Type fragmentsPropsType = FindLoadedType(CombatExtendedFragmentsPropsClassName);
            if (fragmentsPropsType != null &&
                !HasCompProperties(def, fragmentsPropsType) &&
                TryMakeCombatExtendedFragmentsProps(out CompProperties combatExtendedFragmentsProps))
            {
                def.comps.Add(combatExtendedFragmentsProps);
                combatExtendedFragmentsProps.ResolveReferences(def);
            }
        }

        private static bool HasCompProperties(ThingDef def, Type propsType)
        {
            for (int i = 0; i < def.comps.Count; i++)
            {
                if (propsType.IsInstanceOfType(def.comps[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryMakeCombatExtendedExplosiveProps(out CompProperties props)
        {
            props = null;
            Type propsType = FindLoadedType(CombatExtendedExplosivePropsClassName);
            if (propsType == null || !typeof(CompProperties).IsAssignableFrom(propsType))
            {
                return false;
            }

            props = (CompProperties)Activator.CreateInstance(propsType);
            SetField(props, "damageAmountBase", ExplosiveDamage);
            SetField(props, "explosiveRadius", ExplosiveRadius);
            SetField(props, "explosiveDamageType", DamageDefOf.Bomb);
            SetField(props, "applyDamageToExplosionCellsNeighbors", true);
            SetField(props, "damageFalloff", false);
            SetField(props, "chanceToStartFire", 0f);
            SetField(props, "screenShakeFactor", 1f);

            SoundDef explosionSound = DefDatabase<SoundDef>.GetNamedSilentFail("MortarBomb_Explode");
            if (explosionSound != null)
            {
                SetField(props, "explosionSound", explosionSound);
            }

            return true;
        }

        private static bool TryMakeCombatExtendedFragmentsProps(out CompProperties props)
        {
            props = null;
            Type propsType = FindLoadedType(CombatExtendedFragmentsPropsClassName);
            if (propsType == null || !typeof(CompProperties).IsAssignableFrom(propsType))
            {
                return false;
            }

            List<ThingDefCountClass> fragments = new List<ThingDefCountClass>();
            ThingDef largeFragment = DefDatabase<ThingDef>.GetNamedSilentFail("Fragment_Large");
            ThingDef smallFragment = DefDatabase<ThingDef>.GetNamedSilentFail("Fragment_Small");
            if (largeFragment != null)
            {
                fragments.Add(new ThingDefCountClass(largeFragment, 6));
            }
            if (smallFragment != null)
            {
                fragments.Add(new ThingDefCountClass(smallFragment, 18));
            }
            if (fragments.Count == 0)
            {
                return false;
            }

            props = (CompProperties)Activator.CreateInstance(propsType);
            SetField(props, "fragments", fragments);
            SetField(props, "fragSpeedFactor", 1f);
            SetField(props, "fragShadowChance", 0.2f);
            SetField(props, "fragAngleRange", new FloatRange(0.5f, 8f));
            SetField(props, "fragXZAngleRange", new FloatRange(0f, 360f));
            return true;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }

        private static void EnsureCombatExtendedStats(ThingDef def)
        {
            StatDef bulk = DefDatabase<StatDef>.GetNamedSilentFail("Bulk");
            if (bulk != null)
            {
                EnsureStatBase(def, bulk, 5f);
            }
        }

        private static void EnsureStatBase(ThingDef def, StatDef stat, float value)
        {
            if (def.statBases == null)
            {
                def.statBases = new List<StatModifier>();
            }
            for (int i = 0; i < def.statBases.Count; i++)
            {
                if (def.statBases[i].stat == stat)
                {
                    return;
                }
            }
            def.statBases.Add(new StatModifier { stat = stat, value = value });
        }

        private static void RegisterThingCategory(ThingDef def)
        {
            if (def.thingCategories == null)
            {
                return;
            }
            for (int i = 0; i < def.thingCategories.Count; i++)
            {
                ThingCategoryDef category = def.thingCategories[i];
                if (category?.childThingDefs == null || category.childThingDefs.Contains(def))
                {
                    continue;
                }
                category.childThingDefs.Add(def);
                category.ClearCachedData();
            }
        }

        private static ModContentPack FindOwnModContentPack()
        {
            List<ModContentPack> mods = LoadedModManager.RunningModsListForReading;
            if (mods == null)
            {
                return null;
            }

            Assembly ownAssembly = typeof(BreachingChargeThingDefUtility).Assembly;
            for (int i = 0; i < mods.Count; i++)
            {
                ModContentPack mod = mods[i];
                List<Assembly> assemblies = mod?.assemblies?.loadedAssemblies;
                if (assemblies != null && assemblies.Contains(ownAssembly))
                {
                    return mod;
                }
            }
            return null;
        }

        private static Type FindLoadedType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(fullName, throwOnError: false);
                if (type != null)
                {
                    return type;
                }
            }
            return null;
        }
    }
}
