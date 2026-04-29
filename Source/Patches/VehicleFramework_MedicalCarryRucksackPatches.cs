using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [HarmonyPatch]
    public static class VehicleFramework_TryAddPawn_MedicalCarryRucksackPatch
    {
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

            comp.TryStashPassengerForCarrierContainer("Vehicle Framework boarding");
        }
    }

    [HarmonyPatch]
    public static class VehicleFramework_TryRemovePawn_MedicalCarryRucksackPatch
    {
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
