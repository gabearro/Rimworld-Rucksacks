using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch]
    public static class CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch
    {
        // Harmony otherwise falls back to an untargeted patch when this optional mod is absent.
        public static bool Prepare() => TargetMethods().Any();

        public static IEnumerable<MethodBase> TargetMethods()
        {
            Type ammoUserType = AccessTools.TypeByName("CombatExtended.CompAmmoUser");
            if (ammoUserType == null)
            {
                yield break;
            }

            foreach (string property in new[] { "Wielder", "Holder" })
            {
                MethodInfo getter = AccessTools.PropertyGetter(ammoUserType, property);
                if (getter?.ReturnType == typeof(Pawn))
                {
                    yield return getter;
                }
            }
        }

        public static void Postfix(ThingComp __instance, ref Pawn __result)
        {
            if (__result != null || __instance?.parent == null || __instance.parent.Destroyed)
            {
                return;
            }

            ThingWithComps gun = __instance.parent;
            Thing_AutoTurretRucksackMount mount = gun.TryGetComp<CompEquippable>()?.PrimaryVerb?.caster as Thing_AutoTurretRucksackMount;
            CompAutoTurretRucksack owner = mount?.OwnerComp as CompAutoTurretRucksack;
            Pawn wearer = owner?.Wearer;
            if (mount == null || mount.Destroyed || !mount.Spawned || owner == null || owner.MountedGun != gun ||
                owner.parent.DestroyedOrNull() || gun.holdingOwner != null ||
                wearer == null || wearer.Destroyed || wearer.Dead || !wearer.Spawned || wearer.Map != mount.Map)
            {
                return;
            }

            // Keep the hidden ballistic caster while CE resolves ammunition ownership
            // during shot preparation, burst ticks, and post-shot inventory updates.
            __result = wearer;
        }
    }
}
