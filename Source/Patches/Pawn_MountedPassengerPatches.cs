using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.StartPath))]
    public static class Pawn_PathFollower_StartPath_RucksackPassengerPatch
    {
        public static bool Prefix(Pawn ___pawn)
        {
            if (!RucksackUtility.IsPassengerMovementLocked(___pawn))
            {
                return true;
            }

            RucksackDebug.TraceThrottled("patch.startpath.block." + (___pawn?.ThingID ?? "null"),
                "Blocked StartPath for locked passenger=" + RucksackDebug.PawnSummary(___pawn));
            ___pawn.pather?.StopDead();
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.PatherTick))]
    public static class Pawn_PathFollower_PatherTick_RucksackCarrierPatch
    {
        public static void Postfix(Pawn ___pawn)
        {
            if (RucksackUtility.TryGetMountedCompForCarrier(___pawn, out CompMedicalCarryRucksack comp))
            {
                RucksackDebug.TraceThrottled("carrier-pather.follow." + ___pawn.ThingID,
                    "Carrier pather tick reassert follow carrier=" + RucksackDebug.PawnSummary(___pawn) +
                    " passenger=" + RucksackDebug.PawnSummary(comp.CarriedPawn));
                comp.Notify_CarrierMoved();
            }
        }
    }

    [HarmonyPatch(typeof(PawnTweener), "get_TweenedPos")]
    public static class PawnTweener_TweenedPos_RucksackPassengerPatch
    {
        public static void Postfix(Pawn ___pawn, ref Vector3 __result)
        {
            if (RucksackUtility.TryGetPassengerVisualDrawPos(___pawn, out Vector3 drawPos))
            {
                __result = drawPos;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_DrawTracker), "get_DrawPos")]
    public static class Pawn_DrawTracker_DrawPos_RucksackPassengerPatch
    {
        public static void Postfix(Pawn ___pawn, ref Vector3 __result)
        {
            if (RucksackUtility.TryGetPassengerVisualDrawPos(___pawn, out Vector3 drawPos))
            {
                __result = drawPos;
            }
        }
    }

    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.PawnBlockingPathAt))]
    public static class PawnUtility_PawnBlockingPathAt_RucksackPassengerPatch
    {
        public static void Postfix(Pawn forPawn, ref Pawn __result)
        {
            if (__result == null || !RucksackUtility.IsPassengerMovementLocked(__result))
            {
                return;
            }

            RucksackDebug.TraceThrottled("path-blocker.ignore." + __result.ThingID,
                "Ignoring mounted passenger as path blocker forPawn=" + RucksackDebug.PawnSummary(forPawn) +
                " blocker=" + RucksackDebug.PawnSummary(__result));
            __result = null;
        }
    }

    [HarmonyPatch(typeof(PawnFlyer), nameof(PawnFlyer.SpawnSetup))]
    public static class PawnFlyer_SpawnSetup_RucksackPassengerPatch
    {
        public static void Postfix(PawnFlyer __instance)
        {
            Pawn carrier = __instance?.FlyingPawn;
            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(carrier);
            if (comp != null && comp.PassengerStored)
            {
                comp.UnstashPassengerAtFlyer(__instance);
            }
            RucksackUtility.RegisterCarrierFlyer(__instance);
        }
    }

    [HarmonyPatch(typeof(PawnFlyer), "TickInterval")]
    public static class PawnFlyer_TickInterval_RucksackPassengerPatch
    {
        public static void Postfix(PawnFlyer __instance)
        {
            RucksackUtility.MaintainCarrierFlyer(__instance);
        }
    }

    [HarmonyPatch(typeof(PawnFlyer), "RespawnPawn")]
    public static class PawnFlyer_RespawnPawn_RucksackPassengerPatch
    {
        public static void Prefix(PawnFlyer __instance)
        {
            RucksackUtility.FinalizeCarrierFlyer(__instance);
        }

        public static void Postfix(PawnFlyer __instance)
        {
            RucksackUtility.UnregisterCarrierFlyer(__instance);
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.TryTakeOrderedJob))]
    public static class Pawn_JobTracker_TryTakeOrderedJob_RucksackPassengerPatch
    {
        public static bool Prefix(Pawn ___pawn, Job job, ref bool __result)
        {
            bool locked = RucksackUtility.IsPassengerMovementLocked(___pawn);
            if (!locked)
            {
                return true;
            }

            if (!RucksackUtility.ShouldBlockPassengerJob(___pawn, job))
            {
                RucksackUtility.PrepareMountedPassengerJob(___pawn, job);
                return true;
            }

            RucksackDebug.Trace("Blocked TryTakeOrderedJob for locked passenger pawn=" + RucksackDebug.PawnSummary(___pawn) +
                " job=" + RucksackDebug.JobSummary(job));
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
    public static class Pawn_JobTracker_StartJob_RucksackPassengerPatch
    {
        public static bool Prefix(Pawn ___pawn, Job newJob)
        {
            bool locked = RucksackUtility.IsPassengerMovementLocked(___pawn);
            if (!locked)
            {
                return true;
            }

            if (!RucksackUtility.ShouldBlockPassengerJob(___pawn, newJob))
            {
                RucksackUtility.PrepareMountedPassengerJob(___pawn, newJob);
                return true;
            }

            RucksackDebug.Trace("Blocked StartJob for locked passenger pawn=" + RucksackDebug.PawnSummary(___pawn) +
                " job=" + RucksackDebug.JobSummary(newJob));
            return false;
        }
    }
}
