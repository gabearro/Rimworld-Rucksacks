using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch]
    public static class VehicleFramework_TryAddPawn_MedicalCarryRucksackPatch
    {
        // Harmony otherwise falls back to an untargeted patch when this optional mod is absent.
        public static bool Prepare() => TargetMethods().Any();

        public static IEnumerable<MethodBase> TargetMethods()
        {
            Type vehiclePawnType = AccessTools.TypeByName("Vehicles.VehiclePawn");
            if (vehiclePawnType == null)
            {
                yield break;
            }

            MethodInfo tryAddPawn = AccessTools.Method(vehiclePawnType, "TryAddPawn", new[] { typeof(Pawn) });
            if (tryAddPawn != null)
            {
                yield return tryAddPawn;
            }

            Type vehicleRoleHandlerType = AccessTools.TypeByName("Vehicles.VehicleRoleHandler");
            if (vehicleRoleHandlerType == null)
            {
                yield break;
            }

            MethodInfo tryAddPawnWithHandler = AccessTools.Method(vehiclePawnType, "TryAddPawn",
                new[] { typeof(Pawn), vehicleRoleHandlerType });
            if (tryAddPawnWithHandler != null)
            {
                yield return tryAddPawnWithHandler;
            }
        }

        public static bool Prefix(Pawn pawn, ref bool __result)
        {
            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(pawn);
            if (comp == null || !comp.HasPassenger || comp.PassengerStored || comp.TryPreparePassengerStorage())
            {
                return true;
            }

            __result = false;
            Messages.Message("Rucksacks_CannotBoardWithPassenger".Translate(pawn.LabelShortCap), pawn,
                MessageTypeDefOf.RejectInput, historical: false);
            return false;
        }

        public static void Postfix(Pawn pawn, bool __result)
        {
            if (!__result)
            {
                return;
            }

            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(pawn);
            if (comp == null || !comp.HasPassenger || comp.PassengerStored)
            {
                return;
            }

            if (!comp.TryStashPassengerForCarrierContainer("Vehicle Framework boarding"))
            {
                comp.ReleasePassenger(pawn, forced: true);
                Messages.Message("Rucksacks_PassengerCouldNotTravel".Translate(pawn.LabelShortCap), pawn,
                    MessageTypeDefOf.RejectInput, historical: false);
            }
        }
    }

    [HarmonyPatch]
    public static class VehicleFramework_TryRemovePawn_MedicalCarryRucksackPatch
    {
        // Harmony otherwise falls back to an untargeted patch when this optional mod is absent.
        public static bool Prepare() => TargetMethods().Any();

        public static IEnumerable<MethodBase> TargetMethods()
        {
            Type vehiclePawnType = AccessTools.TypeByName("Vehicles.VehiclePawn");
            if (vehiclePawnType == null)
            {
                yield break;
            }

            Type vehicleRoleHandlerType = AccessTools.TypeByName("Vehicles.VehicleRoleHandler");
            if (vehicleRoleHandlerType == null)
            {
                yield break;
            }

            MethodInfo tryRemovePawnWithHandler = AccessTools.Method(vehiclePawnType, "TryRemovePawn",
                new[] { typeof(Pawn), vehicleRoleHandlerType });
            if (tryRemovePawnWithHandler != null)
            {
                yield return tryRemovePawnWithHandler;
            }
        }

        public static void Postfix(Pawn pawn, bool __result)
        {
            if (!__result)
            {
                return;
            }

            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(pawn);
            if (comp == null || !comp.PassengerStored)
            {
                return;
            }

            comp.UnstashPassengerAtCarrier();
        }
    }
}
