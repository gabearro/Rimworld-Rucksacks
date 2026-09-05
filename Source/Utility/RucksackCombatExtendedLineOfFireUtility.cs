using System;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace Rucksacks
{
    internal static class RucksackCombatExtendedLineOfFireUtility
    {
        private const string CombatExtendedLaunchProjectileVerbClassName = "CombatExtended.Verb_LaunchProjectileCE";

        private static readonly BindingFlags InstancePublic = BindingFlags.Instance | BindingFlags.Public;
        private static readonly Dictionary<Type, CombatExtendedLineOfFireAccessors> accessorsByVerbType =
            new Dictionary<Type, CombatExtendedLineOfFireAccessors>();

        public static bool IsCombatExtendedVerb(Verb verb)
        {
            return verb != null && IsCombatExtendedProjectileVerbType(verb.GetType());
        }

        public static bool TryCanHitTarget(
            Verb verb,
            IntVec3 root,
            LocalTargetInfo target,
            out bool canHit,
            out string report)
        {
            canHit = false;
            report = null;

            if (verb == null || !IsCombatExtendedProjectileVerbType(verb.GetType()))
            {
                return false;
            }

            CombatExtendedLineOfFireAccessors accessors = GetAccessors(verb.GetType());
            if (accessors == null)
            {
                return false;
            }

            try
            {
                return accessors.TryCanHitTarget(verb, root, target, out canHit, out report);
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                RucksackDebug.TraceThrottled("auto-turret.ce-los.invoke." + (verb.caster?.ThingID ?? "null"),
                    "Auto turret CE line-of-fire check failed: " + inner.GetType().Name + " " + inner.Message, 1800);
            }
            catch (Exception ex)
            {
                RucksackDebug.TraceThrottled("auto-turret.ce-los.invoke." + (verb.caster?.ThingID ?? "null"),
                    "Auto turret CE line-of-fire check failed: " + ex.GetType().Name + " " + ex.Message, 1800);
            }

            return false;
        }

        private static CombatExtendedLineOfFireAccessors GetAccessors(Type verbType)
        {
            if (verbType == null)
            {
                return null;
            }

            if (accessorsByVerbType.TryGetValue(verbType, out CombatExtendedLineOfFireAccessors accessors))
            {
                return accessors;
            }

            MethodInfo canHitTargetFrom = verbType.GetMethod(
                "CanHitTargetFrom",
                InstancePublic,
                null,
                new[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(string).MakeByRefType() },
                null);
            if (!IsCombatExtendedDeclaringType(canHitTargetFrom?.DeclaringType))
            {
                canHitTargetFrom = null;
            }

            MethodInfo tryFindCeShootLine = verbType.GetMethod(
                "TryFindCEShootLineFromTo",
                InstancePublic,
                null,
                new[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(ShootLine).MakeByRefType() },
                null);
            if (!IsCombatExtendedDeclaringType(tryFindCeShootLine?.DeclaringType))
            {
                tryFindCeShootLine = null;
            }

            accessors = canHitTargetFrom == null && tryFindCeShootLine == null
                ? null
                : new CombatExtendedLineOfFireAccessors(canHitTargetFrom, tryFindCeShootLine);
            accessorsByVerbType[verbType] = accessors;
            return accessors;
        }

        private static bool IsCombatExtendedProjectileVerbType(Type verbType)
        {
            for (Type current = verbType; current != null; current = current.BaseType)
            {
                if (current.FullName == CombatExtendedLaunchProjectileVerbClassName)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsCombatExtendedDeclaringType(Type type)
        {
            return type?.FullName != null &&
                type.FullName.StartsWith("CombatExtended.", StringComparison.Ordinal);
        }

        private sealed class CombatExtendedLineOfFireAccessors
        {
            private readonly MethodInfo canHitTargetFrom;
            private readonly MethodInfo tryFindCeShootLine;

            public CombatExtendedLineOfFireAccessors(MethodInfo canHitTargetFrom, MethodInfo tryFindCeShootLine)
            {
                this.canHitTargetFrom = canHitTargetFrom;
                this.tryFindCeShootLine = tryFindCeShootLine;
            }

            public bool TryCanHitTarget(Verb verb, IntVec3 root, LocalTargetInfo target, out bool canHit, out string report)
            {
                canHit = false;
                report = null;

                if (canHitTargetFrom != null)
                {
                    object[] args = { root, target, null };
                    canHit = (bool)canHitTargetFrom.Invoke(verb, args);
                    report = args[2] as string;
                    return true;
                }

                if (tryFindCeShootLine != null)
                {
                    object[] args = { root, target, default(ShootLine) };
                    canHit = (bool)tryFindCeShootLine.Invoke(verb, args);
                    if (!canHit)
                    {
                        report = "Rucksacks_MountedWeaponNoCeLineOfFire".Translate();
                    }
                    return true;
                }

                return false;
            }
        }
    }
}
