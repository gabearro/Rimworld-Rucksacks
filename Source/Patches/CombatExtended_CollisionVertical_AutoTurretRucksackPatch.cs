using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch]
    public static class CombatExtended_CollisionVertical_AutoTurretRucksackPatch
    {
        private const string CombatExtendedCollisionVerticalClassName = "CombatExtended.CollisionVertical";

        private static CombatExtendedCollisionVerticalAccessors accessors;
        private static bool accessorsResolved;

        // Harmony otherwise falls back to an untargeted patch when this optional mod is absent.
        public static bool Prepare() => TargetMethods().Any();

        public static IEnumerable<MethodBase> TargetMethods()
        {
            Type collisionVerticalType = AccessTools.TypeByName(CombatExtendedCollisionVerticalClassName);
            if (collisionVerticalType == null)
            {
                yield break;
            }

            MethodInfo calculateHeightRange = AccessTools.Method(
                collisionVerticalType,
                "CalculateHeightRange",
                new[] { typeof(Thing), typeof(FloatRange).MakeByRefType(), typeof(float).MakeByRefType() });
            if (calculateHeightRange != null)
            {
                yield return calculateHeightRange;
            }
        }

        public static bool Prefix(Thing thing, ref FloatRange heightRange, ref float shotHeight)
        {
            Thing_AutoTurretRucksackMount mount = thing as Thing_AutoTurretRucksackMount;
            if (mount?.OwnerComp == null)
            {
                return true;
            }

            Pawn wearer = mount.OwnerComp.Wearer;
            if (wearer != null && TryGetWearerCollisionVertical(wearer, out heightRange, out shotHeight))
            {
                return false;
            }

            float fallbackHeight = wearer == null ? 1f : Math.Min(2f, Math.Max(0.45f, wearer.BodySize));
            heightRange = new FloatRange(0f, fallbackHeight);
            shotHeight = Math.Min(fallbackHeight, Math.Max(0.45f, fallbackHeight * 0.85f));
            return false;
        }

        private static bool TryGetWearerCollisionVertical(Pawn wearer, out FloatRange heightRange, out float shotHeight)
        {
            heightRange = default(FloatRange);
            shotHeight = 0f;

            CombatExtendedCollisionVerticalAccessors resolvedAccessors = GetAccessors();
            if (wearer == null || resolvedAccessors == null)
            {
                return false;
            }

            try
            {
                return resolvedAccessors.TryGetCollisionVertical(wearer, out heightRange, out shotHeight);
            }
            catch (Exception ex)
            {
                RucksackDebug.TraceThrottled("auto-turret.ce-collision-height." + wearer.ThingID,
                    "Auto turret CE collision-height lookup failed: " + ex.GetType().Name + " " + ex.Message, 1800);
                return false;
            }
        }

        private static CombatExtendedCollisionVerticalAccessors GetAccessors()
        {
            if (accessorsResolved)
            {
                return accessors;
            }

            accessorsResolved = true;
            Type collisionVerticalType = AccessTools.TypeByName(CombatExtendedCollisionVerticalClassName);
            if (collisionVerticalType == null)
            {
                return null;
            }

            ConstructorInfo constructor = collisionVerticalType.GetConstructor(new[] { typeof(Thing) });
            FieldInfo heightRangeField = collisionVerticalType.GetField("heightRange", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo shotHeightField = collisionVerticalType.GetField("shotHeight", BindingFlags.Instance | BindingFlags.Public);
            if (constructor == null || heightRangeField == null || shotHeightField == null)
            {
                return null;
            }

            accessors = new CombatExtendedCollisionVerticalAccessors(constructor, heightRangeField, shotHeightField);
            return accessors;
        }

        private sealed class CombatExtendedCollisionVerticalAccessors
        {
            private readonly ConstructorInfo constructor;
            private readonly FieldInfo heightRangeField;
            private readonly FieldInfo shotHeightField;

            public CombatExtendedCollisionVerticalAccessors(
                ConstructorInfo constructor,
                FieldInfo heightRangeField,
                FieldInfo shotHeightField)
            {
                this.constructor = constructor;
                this.heightRangeField = heightRangeField;
                this.shotHeightField = shotHeightField;
            }

            public bool TryGetCollisionVertical(Pawn wearer, out FloatRange heightRange, out float shotHeight)
            {
                object collisionVertical = constructor.Invoke(new object[] { wearer });
                heightRange = (FloatRange)heightRangeField.GetValue(collisionVertical);
                shotHeight = (float)shotHeightField.GetValue(collisionVertical);
                return true;
            }
        }
    }
}
