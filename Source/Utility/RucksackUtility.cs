using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public static class RucksackUtility
    {
        private static readonly Dictionary<Pawn, Pawn> strapLockCarriersByPassenger = new Dictionary<Pawn, Pawn>();
        private static readonly Dictionary<Pawn, CompMedicalCarryRucksack> mountedCompsByPassenger = new Dictionary<Pawn, CompMedicalCarryRucksack>();
        private static readonly Dictionary<Pawn, CompMedicalCarryRucksack> mountedCompsByCarrier = new Dictionary<Pawn, CompMedicalCarryRucksack>();
        private static readonly Dictionary<Pawn, PassengerVisualFollowState> visualFollowByPassenger = new Dictionary<Pawn, PassengerVisualFollowState>();
        private static readonly Dictionary<Pawn, PawnFlyer> activeFlyersByCarrier = new Dictionary<Pawn, PawnFlyer>();
        private static readonly Dictionary<PawnFlyer, Pawn> activeCarrierByFlyer = new Dictionary<PawnFlyer, Pawn>();
        private static readonly HashSet<Pawn> cryoWakeDamagePawns = new HashSet<Pawn>();
        private const int HostileRucksackAiIntervalTicks = 120;

        public static bool HasActiveStrapLocks => strapLockCarriersByPassenger.Count > 0;

        private const float PassengerMountBlendSpeed = 6f;
        private const string VanillaReloadJobDefName = "Reload";
        private const string CombatExtendedReloadWeaponJobDefName = "ReloadWeapon";
        private const string CombatExtendedReloadDriverClassName = "CombatExtended.JobDriver_Reload";
        private const float BreachingChargeEvacuationMargin = 0.5f;
        private const float BreachingChargeSearchRadiusExtra = 16f;
        private const string CombatExtendedExplosiveCompClassName = "CombatExtended.CompExplosiveCE";
        private const string CombatExtendedFragmentsCompClassName = "CombatExtended.CompFragments";
        private const float CombatExtendedDirectionalFragmentHalfAngle = 45f;
        private const float CryoStabilizedBloodLossSeverity = 0.95f;

        private static bool startWickMethodsResolved;
        private static MethodInfo startWickMethod;
        private static readonly Dictionary<Type, MethodInfo> combatExtendedExplodeMethodsByType =
            new Dictionary<Type, MethodInfo>();

        public static Command_Action MakeReleasePassengerCommand(CompMedicalCarryRucksack comp, string label = null, string desc = null)
        {
            Command_Action command = new Command_Action
            {
                defaultLabel = label ?? "Rucksacks_UnstrapPassenger".Translate(),
                defaultDesc = desc ?? "Rucksacks_UnstrapPassengerDesc".Translate(),
                icon = TexCommand.DropCarriedPawn,
                action = () => StartReleasePassengerJob(comp)
            };

            Pawn wearer = comp?.Wearer;
            if (wearer == null || wearer.Dead || wearer.Downed || !wearer.Spawned)
            {
                command.Disable("Rucksacks_CarrierCannotReleasePassenger".Translate());
            }
            else if (comp.HasPassenger != true)
            {
                command.Disable("Rucksacks_NoPawnStrapped".Translate());
            }

            return command;
        }

        public static void StartReleasePassengerJob(CompMedicalCarryRucksack comp)
        {
            Pawn wearer = comp?.Wearer;
            if (wearer == null || wearer.Dead || wearer.Downed || comp.HasPassenger != true)
            {
                RucksackDebug.Trace("StartReleasePassengerJob ignored carrier=" + RucksackDebug.PawnSummary(wearer) +
                    " hasPassenger=" + (comp?.HasPassenger == true));
                return;
            }

            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_StrapPawn, wearer);
            bool accepted = wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            RucksackDebug.Trace("StartReleasePassengerJob accepted=" + accepted +
                " carrier=" + RucksackDebug.PawnSummary(wearer) +
                " passenger=" + RucksackDebug.PawnSummary(comp.CarriedPawn) +
                " job=" + RucksackDebug.JobSummary(job));
        }

        public static CompMedicalCarryRucksack GetMedicalCarryComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompMedicalCarryRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompMedicalCarryRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompCryoRucksack GetCryoComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompCryoRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompCryoRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompMedicalCarryRucksack GetCarrierCompForPassenger(Pawn passenger)
        {
            if (TryGetRegisteredCarrierCompForPassenger(passenger, out CompMedicalCarryRucksack registeredComp))
            {
                return registeredComp;
            }

            Pawn carrier = passenger?.CarriedBy;
            if (carrier != null)
            {
                CompMedicalCarryRucksack comp = GetMedicalCarryComp(carrier);
                if (comp?.CarriedPawn == passenger)
                {
                    return comp;
                }
                return null;
            }

            if (passenger?.Map == null)
            {
                return null;
            }

            IReadOnlyList<Pawn> pawns = passenger.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                CompMedicalCarryRucksack comp = GetMedicalCarryComp(pawns[i]);
                if (comp?.CarriedPawn == passenger)
                {
                    return comp;
                }
            }

            return null;
        }

        public static void RegisterMountedPassenger(CompMedicalCarryRucksack comp, Pawn passenger)
        {
            if (comp == null || passenger == null)
            {
                return;
            }

            bool changed = !mountedCompsByPassenger.TryGetValue(passenger, out CompMedicalCarryRucksack existingComp) ||
                existingComp != comp;
            mountedCompsByPassenger[passenger] = comp;
            Pawn carrier = comp.Wearer;
            if (carrier != null)
            {
                mountedCompsByCarrier[carrier] = comp;
                if (passenger.Spawned && !comp.PassengerStored)
                {
                    BeginPassengerVisualFollow(carrier, passenger);
                }
            }
            if (changed)
            {
                RucksackDebug.Trace("RegisterMountedPassenger carrier=" + RucksackDebug.PawnSummary(comp.Wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
            }
        }

        public static void UnregisterMountedPassenger(CompMedicalCarryRucksack comp, Pawn passenger)
        {
            if (passenger == null)
            {
                return;
            }

            if (mountedCompsByPassenger.TryGetValue(passenger, out CompMedicalCarryRucksack registeredComp) &&
                (comp == null || registeredComp == comp))
            {
                mountedCompsByPassenger.Remove(passenger);
                Pawn carrier = registeredComp?.Wearer;
                if (carrier != null && mountedCompsByCarrier.TryGetValue(carrier, out CompMedicalCarryRucksack carrierComp) &&
                    carrierComp == registeredComp)
                {
                    mountedCompsByCarrier.Remove(carrier);
                }
                RucksackDebug.Trace("UnregisterMountedPassenger carrier=" + RucksackDebug.PawnSummary(registeredComp?.Wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
            }
        }

        public static bool TryGetMountedCompForCarrier(Pawn carrier, out CompMedicalCarryRucksack comp)
        {
            comp = null;
            if (carrier == null || !mountedCompsByCarrier.TryGetValue(carrier, out CompMedicalCarryRucksack registeredComp))
            {
                return false;
            }

            if (registeredComp?.HasPassenger == true && registeredComp.Wearer == carrier)
            {
                comp = registeredComp;
                return true;
            }

            mountedCompsByCarrier.Remove(carrier);
            return false;
        }

        public static void BeginPassengerVisualFollow(Pawn carrier, Pawn passenger)
        {
            if (carrier == null || passenger == null)
            {
                return;
            }

            if (visualFollowByPassenger.TryGetValue(passenger, out PassengerVisualFollowState existing) &&
                existing.Carrier == carrier)
            {
                return;
            }

            visualFollowByPassenger[passenger] = new PassengerVisualFollowState
            {
                Carrier = carrier,
                StartDrawPos = passenger.DrawPos,
                Blend = 0f
            };
            RucksackDebug.Trace("BeginPassengerVisualFollow carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));
        }

        public static void EndPassengerVisualFollow(Pawn passenger)
        {
            if (passenger != null && visualFollowByPassenger.Remove(passenger))
            {
                RucksackDebug.Trace("EndPassengerVisualFollow passenger=" + RucksackDebug.PawnSummary(passenger));
            }
        }

        public static bool TryGetPassengerVisualDrawPos(Pawn passenger, out Vector3 drawPos)
        {
            drawPos = default;

            if (passenger == null || !visualFollowByPassenger.TryGetValue(passenger, out PassengerVisualFollowState state))
            {
                return false;
            }

            Pawn carrier = state.Carrier;
            CompMedicalCarryRucksack comp = null;
            if (carrier != null && mountedCompsByPassenger.TryGetValue(passenger, out CompMedicalCarryRucksack registeredComp))
            {
                comp = registeredComp;
            }

            if (comp?.HasPassenger != true || comp.CarriedPawn != passenger || carrier == null ||
                carrier.DestroyedOrNull() ||
                passenger.DestroyedOrNull() || !passenger.Spawned ||
                !TryGetCarrierPassengerDrawBase(carrier, out Vector3 carrierDrawPos, out Map carrierMap) ||
                carrierMap == null || passenger.Map != carrierMap)
            {
                EndPassengerVisualFollow(passenger);
                return false;
            }

            Vector3 targetDrawPos = carrierDrawPos + PassengerBackpackDrawOffset(carrier, comp);
            if (state.Blend < 1f)
            {
                if (state.LastBlendFrame != Time.frameCount)
                {
                    state.Blend = Mathf.Clamp01(state.Blend + Time.deltaTime * PassengerMountBlendSpeed);
                    state.LastBlendFrame = Time.frameCount;
                }
                drawPos = Vector3.Lerp(state.StartDrawPos, targetDrawPos, Mathf.SmoothStep(0f, 1f, state.Blend));
            }
            else
            {
                drawPos = targetDrawPos;
            }

            return true;
        }

        public static void RegisterCarrierFlyer(PawnFlyer flyer)
        {
            if (!TryGetCarrierFlyerState(flyer, out Pawn carrier, out CompMedicalCarryRucksack comp, out Pawn passenger))
            {
                return;
            }

            bool changed = !activeFlyersByCarrier.TryGetValue(carrier, out PawnFlyer existingFlyer) || existingFlyer != flyer;
            activeFlyersByCarrier[carrier] = flyer;
            activeCarrierByFlyer[flyer] = carrier;
            RegisterMountedPassenger(comp, passenger);
            BeginPassengerVisualFollow(carrier, passenger);
            if (changed)
            {
                RucksackDebug.Trace("RegisterCarrierFlyer carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger) +
                    " flyer=" + flyer);
            }
        }

        public static void MaintainCarrierFlyer(PawnFlyer flyer)
        {
            if (!TryGetCarrierFlyerState(flyer, out Pawn carrier, out CompMedicalCarryRucksack comp, out Pawn passenger))
            {
                if (IsCarrierFlyerRegistered(flyer))
                {
                    UnregisterCarrierFlyer(flyer);
                }
                return;
            }

            activeFlyersByCarrier[carrier] = flyer;
            activeCarrierByFlyer[flyer] = carrier;
            RegisterMountedPassenger(comp, passenger);
            BeginPassengerVisualFollow(carrier, passenger);
            SyncPassengerToCarrierFlyer(flyer, carrier, passenger);
        }

        public static void FinalizeCarrierFlyer(PawnFlyer flyer)
        {
            if (TryGetCarrierFlyerState(flyer, out Pawn carrier, out _, out Pawn passenger))
            {
                SyncPassengerToCarrierFlyer(flyer, carrier, passenger);
            }
        }

        public static void UnregisterCarrierFlyer(PawnFlyer flyer)
        {
            if (flyer == null)
            {
                return;
            }

            Pawn carrier = null;
            if (activeCarrierByFlyer.TryGetValue(flyer, out Pawn registeredCarrier))
            {
                carrier = registeredCarrier;
            }
            else
            {
                carrier = flyer.FlyingPawn;
            }

            bool removed = false;
            if (carrier != null && activeFlyersByCarrier.TryGetValue(carrier, out PawnFlyer registeredFlyer) &&
                registeredFlyer == flyer)
            {
                activeFlyersByCarrier.Remove(carrier);
                removed = true;
            }
            removed |= activeCarrierByFlyer.Remove(flyer);
            if (removed)
            {
                RucksackDebug.Trace("UnregisterCarrierFlyer carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " flyer=" + flyer);
            }
        }

        public static bool TryGetActiveCarrierFlyer(Pawn carrier, out PawnFlyer flyer)
        {
            flyer = null;
            if (carrier == null)
            {
                return false;
            }

            if (!activeFlyersByCarrier.TryGetValue(carrier, out PawnFlyer registeredFlyer))
            {
                return false;
            }

            if (registeredFlyer != null && !registeredFlyer.DestroyedOrNull() && registeredFlyer.Spawned &&
                registeredFlyer.FlyingPawn == carrier)
            {
                flyer = registeredFlyer;
                return true;
            }

            activeFlyersByCarrier.Remove(carrier);
            if (registeredFlyer != null)
            {
                activeCarrierByFlyer.Remove(registeredFlyer);
            }
            return false;
        }

        private static bool IsCarrierFlyerRegistered(PawnFlyer flyer)
        {
            return flyer != null && activeCarrierByFlyer.ContainsKey(flyer);
        }

        private static bool TryGetCarrierPassengerDrawBase(Pawn carrier, out Vector3 drawPos, out Map map)
        {
            drawPos = default;
            map = null;
            if (carrier == null || carrier.DestroyedOrNull())
            {
                return false;
            }

            if (carrier.Spawned)
            {
                drawPos = carrier.DrawPos;
                map = carrier.Map;
                return true;
            }

            if (TryGetActiveCarrierFlyer(carrier, out PawnFlyer flyer))
            {
                drawPos = flyer.DrawPos;
                map = flyer.Map;
                return true;
            }

            return false;
        }

        private static bool TryGetCarrierFlyerState(PawnFlyer flyer, out Pawn carrier, out CompMedicalCarryRucksack comp, out Pawn passenger)
        {
            carrier = null;
            comp = null;
            passenger = null;

            if (flyer == null || flyer.DestroyedOrNull() || !flyer.Spawned)
            {
                return false;
            }

            carrier = flyer.FlyingPawn;
            if (carrier == null && activeCarrierByFlyer.TryGetValue(flyer, out Pawn registeredCarrier))
            {
                carrier = registeredCarrier;
            }
            if (carrier == null || carrier.DestroyedOrNull() || carrier.Dead || carrier.Downed)
            {
                return false;
            }

            comp = GetMedicalCarryComp(carrier);
            if (comp?.HasPassenger != true)
            {
                return false;
            }

            passenger = comp.CarriedPawn;
            return passenger != null && !passenger.DestroyedOrNull() && !passenger.Dead &&
                passenger.Spawned && passenger.Map == flyer.Map;
        }

        private static void SyncPassengerToCarrierFlyer(PawnFlyer flyer, Pawn carrier, Pawn passenger)
        {
            if (flyer == null || carrier == null || passenger == null ||
                !passenger.Spawned || flyer.Map == null || passenger.Map != flyer.Map)
            {
                return;
            }

            passenger.pather?.StopDead();
            if (flyer.Position.IsValid && flyer.Position.InBounds(flyer.Map) && passenger.Position != flyer.Position)
            {
                RucksackDebug.TraceThrottled("carrier-flyer.sync." + passenger.ThingID,
                    "SyncPassengerToCarrierFlyer carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger) +
                    " flyerCell=" + flyer.Position);
                passenger.Position = flyer.Position;
                passenger.Notify_Teleported(endCurrentJob: false, resetTweenedPos: false);
            }
            passenger.Rotation = carrier.Rotation;
        }

        private static Vector3 PassengerBackpackDrawOffset(Pawn carrier, CompMedicalCarryRucksack comp)
        {
            if (carrier == null)
            {
                return Vector3.zero;
            }

            float backOffset = comp?.Props.passengerBackDrawOffset ?? 0.2f;
            float sideOffset = comp?.Props.passengerSideDrawOffset ?? 0.06f;
            float altitudeOffset = comp?.Props.passengerAltitudeDrawOffset ?? 0.025f;
            Vector3 offset = new Vector3(0f, altitudeOffset, 0f);

            if (carrier.Rotation == Rot4.North)
            {
                offset.x += sideOffset;
                offset.z -= backOffset;
            }
            else if (carrier.Rotation == Rot4.South)
            {
                offset.x -= sideOffset;
                offset.z += backOffset;
            }
            else if (carrier.Rotation == Rot4.East)
            {
                offset.x -= backOffset;
                offset.z -= sideOffset;
            }
            else if (carrier.Rotation == Rot4.West)
            {
                offset.x += backOffset;
                offset.z += sideOffset;
            }

            return offset;
        }

        private static bool TryGetRegisteredCarrierCompForPassenger(Pawn passenger, out CompMedicalCarryRucksack comp)
        {
            comp = null;
            if (passenger == null)
            {
                return false;
            }

            if (mountedCompsByPassenger.TryGetValue(passenger, out CompMedicalCarryRucksack registeredComp) &&
                registeredComp?.HasPassenger == true && registeredComp.CarriedPawn == passenger &&
                registeredComp.Wearer != null && !registeredComp.Wearer.DestroyedOrNull())
            {
                mountedCompsByCarrier[registeredComp.Wearer] = registeredComp;
                comp = registeredComp;
                return true;
            }

            if (mountedCompsByPassenger.TryGetValue(passenger, out CompMedicalCarryRucksack staleComp))
            {
                Pawn carrier = staleComp?.Wearer;
                if (carrier != null && mountedCompsByCarrier.TryGetValue(carrier, out CompMedicalCarryRucksack carrierComp) &&
                    carrierComp == staleComp)
                {
                    mountedCompsByCarrier.Remove(carrier);
                }
            }
            mountedCompsByPassenger.Remove(passenger);
            return false;
        }

        public static bool IsBeingCarried(Pawn pawn)
        {
            return GetCarrierCompForPassenger(pawn) != null;
        }

        public static bool IsMountedPassenger(Pawn passenger)
        {
            return TryGetRegisteredCarrierCompForPassenger(passenger, out _);
        }

        public static void BeginStrapLock(Pawn carrier, Pawn passenger)
        {
            if (GetMedicalCarryComp(carrier) == null || !CanStrapPawn(carrier, passenger, out _) ||
                !carrier.CanReachImmediate(passenger, PathEndMode.Touch))
            {
                RucksackDebug.Trace("BeginStrapLock ignored carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                return;
            }

            bool changed = !strapLockCarriersByPassenger.TryGetValue(passenger, out Pawn existingCarrier) || existingCarrier != carrier;
            strapLockCarriersByPassenger[passenger] = carrier;
            if (changed)
            {
                RucksackDebug.Trace("BeginStrapLock set carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
            }
            else
            {
                RucksackDebug.TraceThrottled("straplock.keep." + passenger.ThingID,
                    "BeginStrapLock refresh carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
            }
            passenger.pather?.StopDead();
            StartPassengerCarriedJob(carrier, passenger);
        }

        public static void EndStrapLock(Pawn carrier, Pawn passenger)
        {
            if (passenger == null)
            {
                return;
            }

            if (strapLockCarriersByPassenger.TryGetValue(passenger, out Pawn lockedCarrier) &&
                (carrier == null || lockedCarrier == carrier))
            {
                strapLockCarriersByPassenger.Remove(passenger);
                RucksackDebug.Trace("EndStrapLock removed requestedCarrier=" + RucksackDebug.PawnSummary(carrier) +
                    " lockedCarrier=" + RucksackDebug.PawnSummary(lockedCarrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
            }
            else
            {
                RucksackDebug.Trace("EndStrapLock ignored requestedCarrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
            }
        }

        public static void MaintainStrapLock(Pawn passenger)
        {
            if (passenger == null || !strapLockCarriersByPassenger.TryGetValue(passenger, out Pawn carrier))
            {
                return;
            }

            if (passenger.Dead || !passenger.Spawned || carrier.DestroyedOrNull() || carrier.Dead ||
                !carrier.Spawned || passenger.Map != carrier.Map)
            {
                RucksackDebug.Trace("MaintainStrapLock ending invalid lock carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                EndStrapLock(carrier, passenger);
                ReleasePassengerCarriedJob(passenger);
                WakeReleasedPassenger(passenger);
                return;
            }

            CompMedicalCarryRucksack carrierComp = GetMedicalCarryComp(carrier);
            bool mounted = carrierComp?.CarriedPawn == passenger;
            Job carrierJob = carrier.jobs?.curJob;
            bool strapJobActive = carrierJob?.def == RucksackDefOf.Rucksack_StrapPawn && carrierJob.targetA.Thing == passenger;
            if (!mounted && (!strapJobActive || carrierComp == null ||
                !CanStrapPawn(carrier, passenger, out _) || !carrier.CanReachImmediate(passenger, PathEndMode.Touch)))
            {
                RucksackDebug.Trace("MaintainStrapLock ending abandoned lock carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger) +
                    " carrierJob=" + RucksackDebug.JobSummary(carrierJob));
                EndStrapLock(carrier, passenger);
                ReleasePassengerCarriedJob(passenger);
                WakeReleasedPassenger(passenger);
                return;
            }

            RucksackDebug.TraceThrottled("straplock.state." + passenger.ThingID,
                "MaintainStrapLock active carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));
            passenger.pather?.StopDead();
            if (!IsPassengerCarriedJobForCarrier(passenger, carrier))
            {
                RucksackDebug.Trace("MaintainStrapLock restarting passenger job carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                StartPassengerCarriedJob(carrier, passenger);
            }
        }

        public static bool TryGetStrapLockCarrier(Pawn passenger, out Pawn carrier)
        {
            carrier = null;
            if (passenger == null)
            {
                return false;
            }

            if (strapLockCarriersByPassenger.TryGetValue(passenger, out Pawn lockedCarrier) &&
                lockedCarrier != null && !lockedCarrier.DestroyedOrNull() && !lockedCarrier.Dead)
            {
                carrier = lockedCarrier;
                return true;
            }

            if (strapLockCarriersByPassenger.Remove(passenger))
            {
                RucksackDebug.Trace("TryGetStrapLockCarrier removed stale lock passenger=" + RucksackDebug.PawnSummary(passenger) +
                    " staleCarrier=" + RucksackDebug.PawnSummary(lockedCarrier));
            }
            return false;
        }

        public static bool IsPassengerLockedToCarrier(Pawn carrier, Pawn passenger)
        {
            if (carrier == null || passenger == null)
            {
                return false;
            }

            if (IsCarrierCarryingPassenger(carrier, passenger))
            {
                return true;
            }

            return TryGetStrapLockCarrier(passenger, out Pawn lockedCarrier) && lockedCarrier == carrier;
        }

        public static bool IsPassengerMovementLocked(Pawn passenger)
        {
            if (passenger == null || passenger.Dead)
            {
                return false;
            }

            return TryGetStrapLockCarrier(passenger, out _) ||
                TryGetRegisteredCarrierCompForPassenger(passenger, out _);
        }

        public static bool ShouldBlockPassengerJob(Pawn passenger, Job job)
        {
            if (!IsPassengerMovementLocked(passenger))
            {
                return false;
            }

            if (job?.def == RucksackDefOf.Rucksack_PassengerCarried)
            {
                return false;
            }

            if (!CanMountedPassengerUseWeapons(passenger))
            {
                return true;
            }

            return !IsMountedPassenger(passenger) ||
                !(IsMountedPassengerActiveJob(job) || IsMountedPassengerInventoryReloadJob(passenger, job));
        }

        public static bool IsColonyPrisoner(Pawn pawn)
        {
            return pawn?.IsPrisonerOfColony == true;
        }

        public static bool IsCryoStasisDamageImmune(Pawn pawn)
        {
            return pawn?.health?.hediffSet?.HasHediff(RucksackDefOf.Rucksack_CryoStasis) == true &&
                !cryoWakeDamagePawns.Contains(pawn);
        }

        public static void BeginCryoWakeDamage(Pawn pawn)
        {
            if (pawn != null)
            {
                cryoWakeDamagePawns.Add(pawn);
            }
        }

        public static void EndCryoWakeDamage(Pawn pawn)
        {
            if (pawn != null)
            {
                cryoWakeDamagePawns.Remove(pawn);
            }
        }

        public static bool StabilizeCryoBloodLoss(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null)
            {
                return false;
            }

            HediffDef bloodLossDef = DefDatabase<HediffDef>.GetNamedSilentFail("BloodLoss");
            Hediff bloodLoss = bloodLossDef == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(bloodLossDef);
            if (bloodLoss == null || bloodLoss.Severity <= CryoStabilizedBloodLossSeverity)
            {
                return false;
            }

            bloodLoss.Severity = CryoStabilizedBloodLossSeverity;
            return true;
        }

        private static bool CanMountedPassengerUseWeapons(Pawn passenger)
        {
            return !IsColonyPrisoner(passenger);
        }

        public static bool IsMountedPassengerActiveJob(Job job)
        {
            return IsMountedPassengerCombatJob(job) || IsMountedPassengerReloadJob(job);
        }

        private static bool IsMountedPassengerCombatJob(Job job)
        {
            JobDef def = job?.def;
            return def == JobDefOf.AttackStatic ||
                def == JobDefOf.Wait_Combat ||
                def == JobDefOf.UseVerbOnThing ||
                def == JobDefOf.UseVerbOnThingStatic ||
                def == JobDefOf.UseVerbOnThingStaticReserve ||
                def == JobDefOf.CastAbilityOnThing;
        }

        private static bool IsMountedPassengerReloadJob(Job job)
        {
            JobDef def = job?.def;
            if (def == null)
            {
                return false;
            }

            return def.defName == VanillaReloadJobDefName ||
                def.defName == CombatExtendedReloadWeaponJobDefName ||
                def.driverClass?.FullName == CombatExtendedReloadDriverClassName;
        }

        private static bool IsMountedPassengerInventoryReloadJob(Pawn passenger, Job job)
        {
            JobDef def = job?.def;
            return def != null &&
                (def == RucksackDefOf.Rucksack_ReloadDroneRucksack ||
                 def == RucksackDefOf.Rucksack_ReloadTriageRucksack ||
                 def == RucksackDefOf.Rucksack_ReloadMendingRucksack) &&
                IsInPawnInventory(passenger, job.targetA.Thing);
        }

        public static bool IsPassengerMountedSustainJobForCarrier(Pawn passenger, Pawn carrier)
        {
            Job currentJob = passenger?.jobs?.curJob;
            return IsPassengerCarriedJobForCarrier(passenger, carrier) ||
                (CanMountedPassengerUseWeapons(passenger) &&
                    (IsMountedPassengerActiveJob(currentJob) || IsMountedPassengerInventoryReloadJob(passenger, currentJob)));
        }

        public static void PrepareMountedPassengerJob(Pawn passenger, Job job)
        {
            if (job == null)
            {
                return;
            }

            if (job.def == RucksackDefOf.Rucksack_PassengerCarried)
            {
                job.canUseRangedWeapon = CanMountedPassengerUseWeapons(passenger);
            }
            else if (CanMountedPassengerUseWeapons(passenger) && IsMountedPassengerCombatJob(job))
            {
                job.canUseRangedWeapon = true;
            }

            if (job.def == RucksackDefOf.Rucksack_PassengerCarried || IsMountedPassengerActiveJob(job) ||
                IsMountedPassengerInventoryReloadJob(passenger, job))
            {
                RucksackDebug.TraceThrottled("mounted-passenger.allow-job." + (passenger?.ThingID ?? "null") + "." + job.def.defName,
                    "Allowed mounted passenger job pawn=" + RucksackDebug.PawnSummary(passenger) +
                    " job=" + RucksackDebug.JobSummary(job));
            }
        }

        public static CompPortableShieldRucksack GetPortableShieldComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompPortableShieldRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompPortableShieldRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompBreachingRucksack GetBreachingRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompBreachingRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompBreachingRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompDroneRucksack GetDroneRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompDroneRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompDroneRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompAutoTurretRucksack GetAutoTurretRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompAutoTurretRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompAutoTurretRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompDecoyRucksack GetDecoyRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompDecoyRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompDecoyRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompTriageRucksack GetTriageRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompTriageRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompTriageRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompMendingRucksack GetMendingRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompMendingRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompMendingRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static CompRelayRucksack GetRelayRucksackComp(Pawn pawn)
        {
            if (pawn?.apparel == null)
            {
                return null;
            }

            for (int i = 0; i < pawn.apparel.WornApparel.Count; i++)
            {
                CompRelayRucksack comp = pawn.apparel.WornApparel[i].GetComp<CompRelayRucksack>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        public static void MaintainHostileRucksackAI(Pawn pawn)
        {
            if (!IsHostileRucksackUser(pawn))
            {
                return;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if ((ticksGame + pawn.thingIDNumber) % HostileRucksackAiIntervalTicks != 0)
            {
                return;
            }

            GetAutoTurretRucksackComp(pawn)?.TryEnsureHostileGeneratedWeapon(pawn);
            bool hasEnemy = TryFindNearbyRucksackEnemy(pawn, 32f, out Pawn enemy);
            if (TryStartHostileDroneAction(pawn, enemy))
            {
                return;
            }
            if (hasEnemy)
            {
                if (TryStartHostileDecoyLaunch(pawn, enemy) ||
                    TryStartHostileShieldDeploy(pawn, enemy))
                {
                    return;
                }
            }

            TryStartHostileBreachingCharge(pawn);
        }

        public static bool TryFindAutoTurretWeaponDefFor(Pawn pawn, out ThingDef weaponDef)
        {
            weaponDef = null;
            float budget = HostileTurretWeaponBudget(pawn);
            float bestScore = -1f;

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (!IsUsableGeneratedTurretWeaponDef(def))
                {
                    continue;
                }

                float value = Mathf.Max(1f, def.GetStatValueAbstract(StatDefOf.MarketValue));
                if (value > budget)
                {
                    continue;
                }

                float score = value * Rand.Range(0.85f, 1.15f);
                if (score > bestScore)
                {
                    bestScore = score;
                    weaponDef = def;
                }
            }

            return weaponDef != null;
        }

        private static bool IsHostileRucksackUser(Pawn pawn)
        {
            return pawn != null &&
                pawn.Spawned &&
                !pawn.Dead &&
                !pawn.Downed &&
                pawn.Map != null &&
                pawn.Faction != null &&
                pawn.Faction != Faction.OfPlayer &&
                pawn.HostileTo(Faction.OfPlayer) &&
                pawn.jobs != null &&
                pawn.CurJobDef != RucksackDefOf.Rucksack_ArmBreachingCharge &&
                pawn.CurJobDef != RucksackDefOf.Rucksack_DeployBreachingCharge &&
                pawn.CurJobDef != RucksackDefOf.Rucksack_DeployDecoy &&
                pawn.CurJobDef != RucksackDefOf.Rucksack_DeployDrone &&
                pawn.CurJobDef != RucksackDefOf.Rucksack_PackKamikazeDrone &&
                pawn.CurJobDef != RucksackDefOf.Rucksack_DeployShield &&
                !IsRucksackSafetyMovement(pawn) &&
                !pawn.InMentalState;
        }

        private static bool IsRucksackSafetyMovement(Pawn pawn)
        {
            Job job = pawn?.CurJob;
            JobDef jobDef = job?.def;
            if (job?.exitMapOnArrival == true || (jobDef != null &&
                (jobDef == JobDefOf.Flee || jobDef == JobDefOf.FleeAndCower || jobDef == JobDefOf.FleeAndCowerShort)))
            {
                return true;
            }
            // Goto leaves target C unused; keep its destination and look-at target intact.
            if (job?.def == JobDefOf.Goto && job.targetC.Thing?.TryGetComp<CompBreachingCharge>() != null)
            {
                return true;
            }

            DutyDef duty = pawn?.mindState?.duty?.def;
            return duty != null &&
                (duty == DutyDefOf.ExitMapRandom || duty == DutyDefOf.ExitMapBest ||
                 duty == DutyDefOf.ExitMapBestAndDefendSelf || duty == DutyDefOf.ExitMapNearDutyTarget ||
                 duty == DutyDefOf.TravelOrLeave || duty == DutyDefOf.PrisonerEscape ||
                 duty == DutyDefOf.PrisonerEscapeSapper);
        }

        private static bool TryStartHostileDroneAction(Pawn pawn, Pawn enemy)
        {
            CompDroneRucksack comp = GetDroneRucksackComp(pawn);
            if (comp == null)
            {
                return false;
            }

            if (comp.ActiveDrone is Thing_KamikazeDrone drone)
            {
                if (!drone.Spawned || drone.Map != pawn.Map || drone.Faction != pawn.Faction || drone.IsLaunched)
                {
                    return false;
                }
                if (enemy != null && !enemy.Dead && !enemy.Downed && enemy.HostileTo(pawn) &&
                    drone.TryOrderAttackTarget(enemy, showMessages: false))
                {
                    return true;
                }
                if (!drone.CanPackInto(pawn, out _) || !pawn.CanReserve(drone))
                {
                    return false;
                }

                Job recallJob = JobMaker.MakeJob(RucksackDefOf.Rucksack_PackKamikazeDrone, drone);
                recallJob.expiryInterval = 900;
                recallJob.checkOverrideOnExpire = true;
                return pawn.jobs.TryTakeOrderedJob(recallJob, JobTag.Misc);
            }

            if (!comp.CanDeploy(out _) || enemy == null)
            {
                return false;
            }
            if (!TryFindHostileDroneDeployCell(pawn, enemy, comp, out IntVec3 deployCell))
            {
                return false;
            }

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployDrone, comp, deployCell, enemy);
            job.expiryInterval = 900;
            job.checkOverrideOnExpire = true;
            return pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static bool TryStartHostileDecoyLaunch(Pawn pawn, Pawn enemy)
        {
            CompDecoyRucksack comp = GetDecoyRucksackComp(pawn);
            if (comp == null || !comp.CanDeploy(out _) || enemy == null)
            {
                return false;
            }

            Rot4 originalRotation = pawn.Rotation;
            pawn.Rotation = Rot4.FromAngleFlat((enemy.DrawPos - pawn.DrawPos).AngleFlat());
            bool found = TryFindDecoyLaunchCell(pawn, comp, out IntVec3 launchCell, out _);
            pawn.Rotation = originalRotation;
            if (!found)
            {
                return false;
            }

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployDecoy, comp, launchCell);
            job.expiryInterval = 900;
            job.checkOverrideOnExpire = true;
            return pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static bool TryStartHostileShieldDeploy(Pawn pawn, Pawn enemy)
        {
            CompPortableShieldRucksack comp = GetPortableShieldComp(pawn);
            if (comp?.Props.deployedThingDef == null || enemy == null)
            {
                return false;
            }
            if (pawn.Position.DistanceTo(enemy.Position) < 8f || !TryFindHostileShieldCell(pawn, enemy, comp, out IntVec3 cell, out Rot4 rot))
            {
                return false;
            }

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployShield, comp, cell);
            job.overrideFacing = rot;
            job.expiryInterval = 900;
            job.checkOverrideOnExpire = true;
            return pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static bool TryStartHostileBreachingCharge(Pawn pawn)
        {
            CompBreachingRucksack comp = GetBreachingRucksackComp(pawn);
            if (comp?.DeployedThingDef == null)
            {
                return false;
            }
            if (!TryFindHostileBreachingTarget(pawn, comp, out Thing targetStructure, out IntVec3 deployCell))
            {
                return false;
            }

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployBreachingCharge, comp, targetStructure, deployCell);
            job.expiryInterval = 900;
            job.checkOverrideOnExpire = true;
            return pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static bool TryFindNearbyRucksackEnemy(Pawn pawn, float radius, out Pawn enemy)
        {
            enemy = null;
            float bestScore = -1f;
            float radiusSq = radius * radius;
            IReadOnlyList<Pawn> pawns = pawn.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn candidate = pawns[i];
                if (candidate == null || candidate.Dead || candidate.Downed || !candidate.Spawned || !candidate.HostileTo(pawn))
                {
                    continue;
                }

                float distanceSq = candidate.Position.DistanceToSquared(pawn.Position);
                if (distanceSq > radiusSq)
                {
                    continue;
                }

                float score = radiusSq - distanceSq;
                if (candidate.Faction == Faction.OfPlayer)
                {
                    score += radiusSq;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    enemy = candidate;
                }
            }
            return enemy != null;
        }

        private static bool TryFindHostileShieldCell(Pawn pawn, Pawn enemy, CompPortableShieldRucksack comp, out IntVec3 cell, out Rot4 rot)
        {
            cell = IntVec3.Invalid;
            rot = Rot4.FromAngleFlat((enemy.DrawPos - pawn.DrawPos).AngleFlat());
            IntVec3 forward = rot.FacingCell;
            IntVec3[] candidates =
            {
                pawn.Position + forward,
                pawn.Position + forward * 2,
                pawn.Position + forward + rot.RighthandCell,
                pawn.Position + forward + rot.RighthandCell * -1
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (CanDeployShieldAt(candidates[i], pawn.Map, comp.Props.deployedThingDef, rot, out _) &&
                    pawn.CanReserve(candidates[i]))
                {
                    cell = candidates[i];
                    return true;
                }
            }
            return false;
        }

        private static bool TryFindHostileDroneDeployCell(Pawn pawn, Pawn enemy, CompDroneRucksack comp, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            Rot4 rot = Rot4.FromAngleFlat((enemy.DrawPos - pawn.DrawPos).AngleFlat());
            IntVec3 forward = rot.FacingCell;
            IntVec3 side = rot.RighthandCell;
            IntVec3[] candidates =
            {
                pawn.Position + forward,
                pawn.Position + forward + side,
                pawn.Position + forward - side,
                pawn.Position + side,
                pawn.Position + side * -1,
                pawn.Position + forward * -1
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (CanUseHostileDroneDeployCell(pawn, comp, candidates[i]))
                {
                    cell = candidates[i];
                    return true;
                }
            }

            foreach (IntVec3 candidate in GenRadial.RadialCellsAround(pawn.Position, 4f, useCenter: false))
            {
                if (CanUseHostileDroneDeployCell(pawn, comp, candidate))
                {
                    cell = candidate;
                    return true;
                }
            }

            return false;
        }

        private static bool CanUseHostileDroneDeployCell(Pawn pawn, CompDroneRucksack comp, IntVec3 cell)
        {
            return CanDeployDroneAt(cell, pawn.Map, comp.Props.droneThingDef, out _) &&
                pawn.CanReserve(cell) &&
                pawn.CanReach(cell, PathEndMode.Touch, Danger.Deadly);
        }

        private static bool TryFindHostileBreachingTarget(Pawn pawn, CompBreachingRucksack comp, out Thing targetStructure, out IntVec3 deployCell)
        {
            targetStructure = null;
            deployCell = IntVec3.Invalid;
            Map map = pawn.Map;
            if (map == null)
            {
                return false;
            }

            HashSet<Thing> seen = new HashSet<Thing>();
            float bestScore = float.MinValue;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(pawn.Position, 10f, useCenter: false))
            {
                Thing structure = GetBreachableStructureAt(cell, map);
                if (structure == null || !seen.Add(structure) || !IsHostileBreachingStructure(pawn, structure))
                {
                    continue;
                }
                if (!CanDeployBreachingChargeAt(structure, cell, map, comp.DeployedThingDef, out _) ||
                    !pawn.CanReserve(structure) ||
                    !pawn.CanReach(structure, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }

                float score = -pawn.Position.DistanceToSquared(cell);
                if (structure.Faction == Faction.OfPlayer)
                {
                    score += 500f;
                }
                if (structure is Building_Door)
                {
                    score += 250f;
                }
                score += Mathf.Min(200f, Mathf.Max(0f, structure.HitPoints) * 0.05f);

                if (score > bestScore)
                {
                    bestScore = score;
                    targetStructure = structure;
                    deployCell = cell;
                }
            }

            return targetStructure != null && deployCell.IsValid;
        }

        private static bool IsHostileBreachingStructure(Pawn pawn, Thing structure)
        {
            return structure != null &&
                (structure.Faction == Faction.OfPlayer || structure.HostileTo(pawn));
        }

        private static bool IsUsableGeneratedTurretWeaponDef(ThingDef def)
        {
            return def != null &&
                def.category == ThingCategory.Item &&
                def.IsRangedWeapon &&
                def.Verbs != null &&
                def.Verbs.Count > 0 &&
                !def.destroyOnDrop &&
                !def.weaponTags.NullOrEmpty();
        }

        private static float HostileTurretWeaponBudget(Pawn pawn)
        {
            float currentWeaponValue = 0f;
            ThingWithComps primary = pawn?.equipment?.Primary;
            if (primary?.def != null)
            {
                currentWeaponValue = Mathf.Max(0f, primary.def.GetStatValueAbstract(StatDefOf.MarketValue));
            }

            float combatPower = pawn?.kindDef?.combatPower ?? 100f;
            int factionAttackers = CountHostileFactionAttackersForRucksackAI(pawn);
            float raidScale = Mathf.Clamp(factionAttackers / 8f, 0f, 2f);
            float baseline = Mathf.Max(70f, combatPower * 1.2f);
            return Mathf.Clamp(Mathf.Max(currentWeaponValue * 0.75f, baseline) + raidScale * 80f, 80f, 650f);
        }

        public static int CountHostileFactionAttackersForRucksackAI(Pawn pawn)
        {
            if (pawn?.Map == null || pawn.Faction == null)
            {
                return 0;
            }

            int count = 0;
            IReadOnlyList<Pawn> pawns = pawn.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn candidate = pawns[i];
                if (candidate != null &&
                    candidate.Spawned &&
                    !candidate.Dead &&
                    candidate.Faction == pawn.Faction &&
                    candidate.HostileTo(Faction.OfPlayer))
                {
                    count++;
                }
            }
            return count;
        }

        public static bool TryMakeReloadDroneRucksackJob(Pawn pawn, out Job job, out string reason, bool forced = false)
        {
            job = null;
            CompDroneRucksack comp = GetDroneRucksackComp(pawn);
            if (!TryFindDroneReloadPod(pawn, comp, out Thing reloadPod, out reason, forced))
            {
                return false;
            }

            job = MakeReloadDroneRucksackJob(comp, reloadPod, forced);
            return true;
        }

        public static bool TryMakeReloadDroneRucksackJob(Pawn pawn, Thing reloadPod, out Job job, out string reason, bool forced = false)
        {
            job = null;
            if (!CanReloadDroneRucksackFrom(pawn, reloadPod, out reason, forced))
            {
                return false;
            }

            job = MakeReloadDroneRucksackJob(GetDroneRucksackComp(pawn), reloadPod, forced);
            return true;
        }

        public static bool TryStartReloadDroneRucksackJob(Pawn pawn, CompDroneRucksack comp, bool forced, bool showMessages)
        {
            if (!TryFindDroneReloadPod(pawn, comp ?? GetDroneRucksackComp(pawn), out Thing reloadPod, out string reason, forced))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_NoDroneReloadPodAvailable".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            return TryStartReloadDroneRucksackJob(pawn, reloadPod, forced, showMessages);
        }

        public static bool TryStartReloadDroneRucksackJob(Pawn pawn, Thing reloadPod, bool forced, bool showMessages)
        {
            if (!TryMakeReloadDroneRucksackJob(pawn, reloadPod, out Job job, out string reason, forced))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_CannotReloadDroneRucksack".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            bool accepted = pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            if (!accepted && showMessages)
            {
                Messages.Message("Rucksacks_CannotStartReloadJob".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
            return accepted;
        }

        public static bool TryStartRecallDroneJob(Pawn wearer, CompDroneRucksack comp, bool showMessages)
        {
            Thing_KamikazeDrone drone = comp?.ActiveDrone as Thing_KamikazeDrone;
            if (drone == null || drone.Destroyed || !drone.Spawned)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_DroneNoLongerAvailable".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }
            if (!drone.CanPackInto(wearer, out string reason))
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_CannotRecallDroneReason".Translate(reason), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_PackKamikazeDrone, drone);
            job.playerForced = true;
            bool accepted = wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            if (!accepted && showMessages)
            {
                Messages.Message("Rucksacks_CannotStartDroneRecallJob".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
            return accepted;
        }

        public static bool TryMakeReloadTriageRucksackJob(Pawn pawn, out Job job, out string reason, bool forced = false)
        {
            job = null;
            CompTriageRucksack comp = GetTriageRucksackComp(pawn);
            if (!TryFindTriageReloadMedicine(pawn, comp, out Thing medicine, out reason, forced))
            {
                return false;
            }

            job = MakeReloadTriageRucksackJob(pawn, comp, medicine, forced);
            return true;
        }

        public static bool TryMakeReloadTriageRucksackJob(Pawn pawn, Thing medicine, out Job job, out string reason, bool forced = false)
        {
            job = null;
            CompTriageRucksack comp = GetTriageRucksackComp(pawn);
            if (!CanReloadTriageRucksackFrom(pawn, medicine, out reason, forced))
            {
                return false;
            }

            job = MakeReloadTriageRucksackJob(pawn, comp, medicine, forced);
            return true;
        }

        public static bool TryStartReloadTriageRucksackJob(Pawn pawn, CompTriageRucksack comp, bool forced, bool showMessages)
        {
            if (!TryFindTriageReloadMedicine(pawn, comp ?? GetTriageRucksackComp(pawn), out Thing medicine, out string reason, forced))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_NoMedicineAvailable".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            return TryStartReloadTriageRucksackJob(pawn, medicine, forced, showMessages);
        }

        public static bool TryStartReloadTriageRucksackJob(Pawn pawn, Thing medicine, bool forced, bool showMessages)
        {
            if (!TryMakeReloadTriageRucksackJob(pawn, medicine, out Job job, out string reason, forced))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_CannotReloadTriageRucksack".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            bool accepted = pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            if (!accepted && showMessages)
            {
                Messages.Message("Rucksacks_CannotStartTriageReloadJob".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
            return accepted;
        }

        public static Job MakeReloadTriageRucksackJob(Pawn pawn, CompTriageRucksack comp, Thing medicine, bool forced = false)
        {
            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_ReloadTriageRucksack, medicine, comp.parent);
            job.count = TriageMedicineCountNeeded(comp, medicine, automatic: !forced);
            job.ignoreForbidden = forced;
            return job;
        }

        public static bool TryFindTriageReloadMedicine(Pawn pawn, CompTriageRucksack comp, out Thing medicine, out string reason, bool forced = false)
        {
            medicine = null;
            if (!CanReloadTriageRucksack(pawn, comp, out reason))
            {
                return false;
            }

            Thing inventoryMedicine = CompTriageRucksack.FindMedicineInInventory(pawn);
            if (inventoryMedicine != null && CanReloadTriageRucksackFrom(pawn, inventoryMedicine, out reason, forced))
            {
                medicine = inventoryMedicine;
            }

            Thing mapMedicine = FindMapTriageReloadMedicine(pawn, forced);
            if (RucksackReloadPolicyUtility.IsPreferred(mapMedicine, medicine, pawn))
            {
                medicine = mapMedicine;
            }
            if (medicine != null)
            {
                reason = null;
                return true;
            }

            reason = "Rucksacks_NoReachableMedicineAvailable".Translate();
            return false;
        }

        public static Thing FindMapTriageReloadMedicine(Pawn pawn, bool forced = false)
        {
            if (pawn?.Map == null)
            {
                return null;
            }

            Thing best = null;
            CompTriageRucksack comp = GetTriageRucksackComp(pawn);
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (!def.IsMedicine || comp == null || !comp.ReloadFilter.Allows(def))
                {
                    continue;
                }
                foreach (Thing medicine in pawn.Map.listerThings.ThingsOfDef(def))
                {
                    if (RucksackReloadPolicyUtility.IsPreferred(medicine, best, pawn) &&
                        CanReloadTriageRucksackFrom(pawn, medicine, out _, forced))
                    {
                        best = medicine;
                    }
                }
            }
            return best;
        }

        public static bool CanReloadTriageRucksackFrom(Pawn pawn, Thing medicine, out string reason, bool forced = false)
        {
            CompTriageRucksack comp = GetTriageRucksackComp(pawn);
            if (!CanReloadTriageRucksack(pawn, comp, out reason))
            {
                return false;
            }

            if (medicine == null || medicine.Destroyed || medicine.stackCount <= 0)
            {
                reason = "Rucksacks_NoMedicineSelected".Translate();
                return false;
            }
            if (medicine.def == null || !medicine.def.IsMedicine)
            {
                reason = "Rucksacks_NotMedicine".Translate();
                return false;
            }
            if (!comp.ReloadFilter.Allows(medicine))
            {
                reason = "Rucksacks_ReloadSupplyDisallowed".Translate();
                return false;
            }

            if (IsInPawnInventory(pawn, medicine))
            {
                reason = null;
                return true;
            }

            if (IsPassengerMovementLocked(pawn))
            {
                reason = "Rucksacks_MountedReloadInventoryOnly".Translate();
                return false;
            }

            if (!medicine.Spawned || medicine.Map != pawn.Map)
            {
                reason = "Rucksacks_MedicineNotAvailable".Translate();
                return false;
            }
            if (!forced && medicine.IsForbidden(pawn))
            {
                reason = "Rucksacks_MedicineForbidden".Translate();
                return false;
            }
            if (!pawn.CanReserve(medicine, 1, 1, null, forced))
            {
                reason = "Rucksacks_MedicineReserved".Translate();
                return false;
            }
            if (!pawn.CanReach(medicine, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_NoPathToMedicine".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public static bool CanReloadTriageRucksack(Pawn pawn, CompTriageRucksack comp, out string reason)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.InMentalState)
            {
                reason = "Rucksacks_SelectedPawnCannotReload".Translate();
                return false;
            }
            if (pawn.Map == null)
            {
                reason = "Rucksacks_SelectedPawnNotOnMap".Translate();
                return false;
            }
            if (comp == null)
            {
                reason = "Rucksacks_NoWornTriageRucksack".Translate();
                return false;
            }
            if (!comp.CanReload)
            {
                reason = "Rucksacks_TriageKitAlreadyFull".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public static int TriageMedicineCountNeeded(CompTriageRucksack comp, Thing medicine, bool automatic = false)
        {
            if (comp == null || medicine == null || medicine.stackCount <= 0)
            {
                return automatic ? 0 : 1;
            }

            int chargesPerMedicine = Mathf.Max(1, comp.Props.chargesPerMedicine);
            int missingCharges = Mathf.Max(0, comp.Props.maxCharges - comp.Charges);
            int needed = automatic ? missingCharges / chargesPerMedicine :
                Mathf.CeilToInt((float)missingCharges / chargesPerMedicine);
            return Mathf.Clamp(needed, automatic ? 0 : 1, medicine.stackCount);
        }

        public static bool TryMakeReloadMendingRucksackJob(Pawn pawn, out Job job, out string reason, bool forced = false, bool automatic = false)
        {
            job = null;
            CompMendingRucksack comp = GetMendingRucksackComp(pawn);
            if (!TryFindMendingReloadResource(pawn, comp, out Thing resource, out reason, forced, automatic))
            {
                return false;
            }

            job = MakeReloadMendingRucksackJob(comp, resource, forced);
            return true;
        }

        public static bool TryMakeReloadMendingRucksackJob(Pawn pawn, Thing resource, out Job job, out string reason, bool forced = false, bool automatic = false)
        {
            job = null;
            CompMendingRucksack comp = GetMendingRucksackComp(pawn);
            if (!CanReloadMendingRucksackFrom(pawn, resource, out reason, forced, automatic))
            {
                return false;
            }

            job = MakeReloadMendingRucksackJob(comp, resource, forced);
            return true;
        }

        public static bool TryStartReloadMendingRucksackJob(Pawn pawn, CompMendingRucksack comp, bool forced, bool showMessages)
        {
            if (!TryFindMendingReloadResource(pawn, comp ?? GetMendingRucksackComp(pawn), out Thing resource, out string reason, forced, automatic: false))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_NoMendingSuppliesAvailable".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            return TryStartReloadMendingRucksackJob(pawn, resource, forced, showMessages);
        }

        public static bool TryStartReloadMendingRucksackJob(Pawn pawn, Thing resource, bool forced, bool showMessages)
        {
            if (!TryMakeReloadMendingRucksackJob(pawn, resource, out Job job, out string reason, forced, automatic: false))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_CannotReloadMendingRucksack".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            bool accepted = pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            if (!accepted && showMessages)
            {
                Messages.Message("Rucksacks_CannotStartMendingReloadJob".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
            return accepted;
        }

        public static Job MakeReloadMendingRucksackJob(CompMendingRucksack comp, Thing resource, bool forced = false)
        {
            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_ReloadMendingRucksack, resource, comp.parent);
            job.count = MendingResourceCountNeeded(comp, resource);
            job.ignoreForbidden = forced;
            return job;
        }

        public static bool TryFindMendingReloadResource(Pawn pawn, CompMendingRucksack comp, out Thing resource, out string reason, bool forced = false, bool automatic = false)
        {
            resource = null;
            if (!CanReloadMendingRucksack(pawn, comp, out reason, automatic))
            {
                return false;
            }

            foreach (MendingResourceKind kind in MendingReloadKinds(comp, automatic))
            {
                Thing inventoryResource = CompMendingRucksack.FindResourceInInventory(pawn, kind, comp, automatic);
                if (inventoryResource != null && CanReloadMendingRucksackFrom(pawn, inventoryResource, out reason, forced, automatic))
                {
                    if (RucksackReloadPolicyUtility.IsPreferred(inventoryResource, resource, pawn))
                    {
                        resource = inventoryResource;
                    }
                }
            }

            Thing mapResource = FindMapMendingReloadResource(pawn, comp, forced, automatic);
            if (RucksackReloadPolicyUtility.IsPreferred(mapResource, resource, pawn))
            {
                resource = mapResource;
            }
            if (resource != null)
            {
                reason = null;
                return true;
            }

            reason = "Rucksacks_NoReachableMendingSuppliesAvailable".Translate();
            return false;
        }

        public static Thing FindMapMendingReloadResource(Pawn pawn, CompMendingRucksack comp, bool forced = false, bool automatic = false)
        {
            if (pawn?.Map == null || comp == null)
            {
                return null;
            }

            Thing best = null;
            foreach (MendingResourceKind kind in MendingReloadKinds(comp, automatic))
            {
                List<ThingDef> thingDefs = DefDatabase<ThingDef>.AllDefsListForReading;
                for (int i = 0; i < thingDefs.Count; i++)
                {
                    ThingDef thingDef = thingDefs[i];
                    if (thingDef == null || CompMendingRucksack.ResourceKindFor(thingDef) != kind || !comp.ReloadFilter.Allows(thingDef))
                    {
                        continue;
                    }

                    List<Thing> resources = pawn.Map.listerThings.ThingsOfDef(thingDef);
                    for (int j = 0; j < resources.Count; j++)
                    {
                        Thing candidate = resources[j];
                        if (!RucksackReloadPolicyUtility.IsPreferred(candidate, best, pawn) ||
                            !CanReloadMendingRucksackFrom(pawn, candidate, out _, forced, automatic))
                        {
                            continue;
                        }

                        best = candidate;
                    }
                }
            }
            return best;
        }

        public static bool CanReloadMendingRucksackFrom(Pawn pawn, Thing resource, out string reason, bool forced = false, bool automatic = false)
        {
            CompMendingRucksack comp = GetMendingRucksackComp(pawn);
            if (!CanReloadMendingRucksack(pawn, comp, out reason, automatic))
            {
                return false;
            }

            if (!comp.CanReloadFrom(resource, out reason, automatic))
            {
                return false;
            }

            if (IsInPawnInventory(pawn, resource))
            {
                reason = null;
                return true;
            }

            if (IsPassengerMovementLocked(pawn))
            {
                reason = "Rucksacks_MountedReloadInventoryOnly".Translate();
                return false;
            }

            if (!resource.Spawned || resource.Map != pawn.Map)
            {
                reason = "Rucksacks_MendingSupplyNotAvailable".Translate();
                return false;
            }
            if (!forced && resource.IsForbidden(pawn))
            {
                reason = "Rucksacks_MendingSupplyForbidden".Translate();
                return false;
            }
            if (!pawn.CanReserve(resource, 1, 1, null, forced))
            {
                reason = "Rucksacks_MendingSupplyReserved".Translate();
                return false;
            }
            if (!pawn.CanReach(resource, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_NoPathToMendingSupply".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public static bool CanReloadMendingRucksack(Pawn pawn, CompMendingRucksack comp, out string reason, bool automatic = false)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.InMentalState)
            {
                reason = "Rucksacks_SelectedPawnCannotReload".Translate();
                return false;
            }
            if (pawn.Map == null)
            {
                reason = "Rucksacks_SelectedPawnNotOnMap".Translate();
                return false;
            }
            if (comp == null)
            {
                reason = "Rucksacks_NoWornMendingRucksack".Translate();
                return false;
            }
            if (!comp.CanReload)
            {
                reason = "Rucksacks_MendingRucksackAlreadyFull".Translate();
                return false;
            }
            if (automatic && !comp.NeedsAutoReload)
            {
                reason = "Rucksacks_MendingRucksackNotLow".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public static int MendingResourceCountNeeded(CompMendingRucksack comp, Thing resource)
        {
            if (comp == null)
            {
                return 1;
            }
            return comp.ResourceCountNeeded(resource);
        }

        private static IEnumerable<MendingResourceKind> MendingReloadKinds(CompMendingRucksack comp, bool automatic)
        {
            if (comp == null)
            {
                yield break;
            }

            bool steel = automatic ? comp.ShouldAutoReloadKind(MendingResourceKind.Steel) : comp.CanReloadKind(MendingResourceKind.Steel);
            bool fabric = automatic ? comp.ShouldAutoReloadKind(MendingResourceKind.Fabric) : comp.CanReloadKind(MendingResourceKind.Fabric);
            if (steel && fabric)
            {
                float steelPercent = comp.ChargesFor(MendingResourceKind.Steel) / (float)Mathf.Max(1, comp.MaxChargesFor(MendingResourceKind.Steel));
                float fabricPercent = comp.ChargesFor(MendingResourceKind.Fabric) / (float)Mathf.Max(1, comp.MaxChargesFor(MendingResourceKind.Fabric));
                if (steelPercent <= fabricPercent)
                {
                    yield return MendingResourceKind.Steel;
                    yield return MendingResourceKind.Fabric;
                }
                else
                {
                    yield return MendingResourceKind.Fabric;
                    yield return MendingResourceKind.Steel;
                }
                yield break;
            }

            if (steel)
            {
                yield return MendingResourceKind.Steel;
            }
            if (fabric)
            {
                yield return MendingResourceKind.Fabric;
            }
        }

        public static Job MakeReloadDroneRucksackJob(CompDroneRucksack comp, Thing reloadPod, bool forced = false)
        {
            Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_ReloadDroneRucksack, reloadPod, comp.parent);
            job.count = 1;
            job.ignoreForbidden = forced;
            return job;
        }

        public static bool TryFindDroneReloadPod(Pawn pawn, CompDroneRucksack comp, out Thing reloadPod, out string reason, bool forced = false)
        {
            reloadPod = null;
            if (!CanReloadDroneRucksack(pawn, comp, out reason))
            {
                return false;
            }

            Thing inventoryPod = FindInventoryDroneReloadPod(pawn, comp.Props.reloadThingDef);
            if (inventoryPod != null && CanReloadDroneRucksackFrom(pawn, inventoryPod, out reason, forced))
            {
                reloadPod = inventoryPod;
                return true;
            }

            Thing mapPod = FindMapDroneReloadPod(pawn, comp.Props.reloadThingDef, forced);
            if (mapPod != null)
            {
                reloadPod = mapPod;
                reason = null;
                return true;
            }

            reason = "Rucksacks_NoReachableDroneReloadPodAvailable".Translate();
            return false;
        }

        public static Thing FindInventoryDroneReloadPod(Pawn pawn, ThingDef reloadThingDef)
        {
            if (pawn?.inventory?.innerContainer == null || reloadThingDef == null)
            {
                return null;
            }

            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing != null && !thing.Destroyed && thing.def == reloadThingDef && thing.stackCount > 0)
                {
                    return thing;
                }
            }
            return null;
        }

        public static Thing FindMapDroneReloadPod(Pawn pawn, ThingDef reloadThingDef, bool forced = false)
        {
            if (pawn?.Map == null || reloadThingDef == null)
            {
                return null;
            }

            return GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForDef(reloadThingDef),
                PathEndMode.Touch, TraverseParms.For(pawn), validator: thing =>
                    CanReloadDroneRucksackFrom(pawn, thing, out _, forced));
        }

        public static bool CanReloadDroneRucksackFrom(Pawn pawn, Thing reloadPod, out string reason, bool forced = false)
        {
            CompDroneRucksack comp = GetDroneRucksackComp(pawn);
            if (!CanReloadDroneRucksack(pawn, comp, out reason))
            {
                return false;
            }

            if (reloadPod == null || reloadPod.Destroyed || reloadPod.stackCount <= 0)
            {
                reason = "Rucksacks_NoDroneReloadPodSelected".Translate();
                return false;
            }
            if (reloadPod.def != comp.Props.reloadThingDef)
            {
                reason = "Rucksacks_NotDroneReloadPod".Translate();
                return false;
            }

            if (IsInPawnInventory(pawn, reloadPod))
            {
                reason = null;
                return true;
            }

            if (IsPassengerMovementLocked(pawn))
            {
                reason = "Rucksacks_MountedReloadInventoryOnly".Translate();
                return false;
            }

            if (!reloadPod.Spawned || reloadPod.Map != pawn.Map)
            {
                reason = "Rucksacks_DroneReloadPodNotAvailable".Translate();
                return false;
            }
            if (!forced && reloadPod.IsForbidden(pawn))
            {
                reason = "Rucksacks_DroneReloadPodForbidden".Translate();
                return false;
            }
            if (!pawn.CanReserve(reloadPod, DroneReloadPodMaxReservations(reloadPod), 1, null, forced))
            {
                reason = "Rucksacks_DroneReloadPodReserved".Translate();
                return false;
            }
            if (!pawn.CanReach(reloadPod, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_NoPathToDroneReloadPod".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public static bool CanReloadDroneRucksack(Pawn pawn, CompDroneRucksack comp, out string reason)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.InMentalState)
            {
                reason = "Rucksacks_SelectedPawnCannotReload".Translate();
                return false;
            }
            if (pawn.Map == null)
            {
                reason = "Rucksacks_SelectedPawnNotOnMap".Translate();
                return false;
            }
            if (comp == null)
            {
                reason = "Rucksacks_NoWornDroneRucksack".Translate();
                return false;
            }
            if (comp.Props.reloadThingDef == null)
            {
                reason = "Rucksacks_MissingDroneReloadPodThingDef".Translate();
                return false;
            }
            if (comp.HasActiveDrone)
            {
                reason = "Rucksacks_DroneIsDeployed".Translate();
                return false;
            }
            if (!comp.CanReload)
            {
                reason = "Rucksacks_DroneRucksackMagazineFull".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public static bool IsInPawnInventory(Pawn pawn, Thing thing)
        {
            if (pawn?.inventory?.innerContainer == null || thing == null)
            {
                return false;
            }

            foreach (Thing inventoryThing in pawn.inventory.innerContainer)
            {
                if (inventoryThing == thing)
                {
                    return true;
                }
            }
            return false;
        }

        public static int DroneReloadPodMaxReservations(Thing reloadPod)
        {
            return Mathf.Max(1, reloadPod?.stackCount ?? 0);
        }

        public static void ConsumeDroneReloadPod(Thing reloadPod)
        {
            if (reloadPod == null || reloadPod.Destroyed)
            {
                return;
            }

            Thing consumed = reloadPod.SplitOff(1);
            if (consumed != null && !consumed.Destroyed)
            {
                consumed.Destroy(DestroyMode.Vanish);
            }
        }

        public static void StopPassengerForStrapping(Pawn passenger)
        {
            if (passenger == null || passenger.Dead || passenger.Downed || passenger.jobs == null)
            {
                passenger?.pather?.StopDead();
                return;
            }

            passenger.pather?.StopDead();
            if (TryGetStrapLockCarrier(passenger, out Pawn lockedCarrier))
            {
                RucksackDebug.TraceThrottled("stop-passenger.locked." + passenger.ThingID,
                    "StopPassengerForStrapping locked carrier=" + RucksackDebug.PawnSummary(lockedCarrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                if (!IsPassengerCarriedJobForCarrier(passenger, lockedCarrier))
                {
                    StartPassengerCarriedJob(lockedCarrier, passenger);
                }
                return;
            }

            RucksackDebug.Trace("StopPassengerForStrapping StopAll passenger=" + RucksackDebug.PawnSummary(passenger));
            passenger.jobs.StopAll(ifLayingKeepLaying: true);
        }

        public static void StartPassengerCarriedJob(Pawn carrier, Pawn passenger)
        {
            if (passenger == null || passenger.Dead || passenger.Downed || passenger.jobs == null)
            {
                RucksackDebug.Trace("StartPassengerCarriedJob ignored carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                passenger?.pather?.StopDead();
                return;
            }

            passenger.pather?.StopDead();
            if (IsPassengerCarriedJobForCarrier(passenger, carrier))
            {
                RucksackDebug.TraceThrottled("passenger-job.already." + passenger.ThingID,
                    "StartPassengerCarriedJob already current carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                return;
            }

            Job carriedJob = JobMaker.MakeJob(RucksackDefOf.Rucksack_PassengerCarried, carrier);
            carriedJob.canUseRangedWeapon = CanMountedPassengerUseWeapons(passenger);
            RucksackDebug.Trace("StartPassengerCarriedJob starting carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(passenger) +
                " newJob=" + RucksackDebug.JobSummary(carriedJob));
            passenger.jobs.StartJob(carriedJob, JobCondition.InterruptForced, resumeCurJobAfterwards: false, tag: JobTag.Misc);
        }

        public static bool IsPassengerCarriedJobForCarrier(Pawn passenger, Pawn carrier)
        {
            Job currentJob = passenger?.jobs?.curJob;
            return currentJob?.def == RucksackDefOf.Rucksack_PassengerCarried && currentJob.targetA.Thing == carrier;
        }

        public static void ReleasePassengerCarriedJob(Pawn passenger)
        {
            if (passenger?.jobs == null)
            {
                RucksackDebug.Trace("ReleasePassengerCarriedJob ignored passenger=" + RucksackDebug.PawnSummary(passenger));
                return;
            }

            Job currentJob = passenger.jobs.curJob;
            if (currentJob?.def != RucksackDefOf.Rucksack_PassengerCarried)
            {
                RucksackDebug.Trace("ReleasePassengerCarriedJob ignored passenger=" + RucksackDebug.PawnSummary(passenger) +
                    " currentJob=" + RucksackDebug.JobSummary(currentJob));
                return;
            }

            RucksackDebug.Trace("ReleasePassengerCarriedJob stopping passenger=" + RucksackDebug.PawnSummary(passenger));
            passenger.pather?.StopDead();
            passenger.jobs.StopAll(ifLayingKeepLaying: false);
            if (passenger.jobs.curJob?.def == RucksackDefOf.Rucksack_PassengerCarried)
            {
                RucksackDebug.Trace("ReleasePassengerCarriedJob force-ending lingering job passenger=" + RucksackDebug.PawnSummary(passenger));
                passenger.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }

        public static void WakeReleasedPassenger(Pawn passenger)
        {
            if (passenger == null || !passenger.Spawned || passenger.Dead || passenger.Downed || passenger.jobs == null)
            {
                return;
            }

            passenger.pather?.StopDead();
            RucksackDebug.Trace("WakeReleasedPassenger passenger=" + RucksackDebug.PawnSummary(passenger) +
                " locked=" + IsPassengerMovementLocked(passenger));
            passenger.jobs.CheckForJobOverride();
        }

        public static bool IsCarrierCarryingPassenger(Pawn carrier, Pawn passenger)
        {
            return passenger != null && GetMedicalCarryComp(carrier)?.CarriedPawn == passenger;
        }

        public static bool CanStrapPawn(Pawn carrier, Pawn passenger, out string reason)
        {
            reason = null;

            if (carrier == null || passenger == null)
            {
                reason = "Rucksacks_NoPawnSelected".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (carrier == passenger)
            {
                reason = "Rucksacks_CannotStrapSelf".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (!carrier.Spawned || carrier.Dead || carrier.Downed || carrier.InMentalState)
            {
                reason = "Rucksacks_CarrierCannotUseRucksack".Translate(carrier.LabelShortCap);
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (IsBeingCarried(carrier) || TryGetStrapLockCarrier(carrier, out _))
            {
                reason = "Rucksacks_MountedCarrierCannotStrap".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (passenger.Dead || !passenger.Spawned)
            {
                reason = "Rucksacks_InvalidPassenger".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (carrier.Map != passenger.Map)
            {
                reason = "Rucksacks_PassengerNotSameMap".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (passenger.RaceProps?.Humanlike != true)
            {
                reason = "Rucksacks_OnlyHumanlikeStrapped".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (carrier.Faction != passenger.Faction && !IsColonyPrisoner(passenger))
            {
                reason = "Rucksacks_OnlyAlliedOrPrisonerStrapped".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (!passenger.Downed && passenger.HostileTo(carrier))
            {
                reason = "Rucksacks_PassengerResisting".Translate();
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (GetMedicalCarryComp(carrier)?.HasPassenger == true)
            {
                reason = "Rucksacks_CarrierAlreadyCarrying".Translate(carrier.LabelShortCap);
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (GetMedicalCarryComp(passenger)?.HasPassenger == true)
            {
                reason = "Rucksacks_PassengerAlreadyCarrying".Translate(passenger.LabelShortCap);
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (IsBeingCarried(passenger))
            {
                reason = "Rucksacks_PassengerAlreadyStrapped".Translate(passenger.LabelShortCap);
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (TryGetStrapLockCarrier(passenger, out Pawn lockedCarrier) && lockedCarrier != carrier)
            {
                reason = "Rucksacks_PassengerAlreadyBeingStrapped".Translate(passenger.LabelShortCap);
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }
            if (!carrier.CanReach(passenger, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_NoPathToPawn".Translate(passenger.LabelShortCap);
                TraceCanStrapRejected(carrier, passenger, reason);
                return false;
            }

            return true;
        }

        private static void TraceCanStrapRejected(Pawn carrier, Pawn passenger, string reason)
        {
            string carrierId = carrier?.ThingID ?? "null";
            string passengerId = passenger?.ThingID ?? "null";
            RucksackDebug.TraceThrottled("can-strap-reject." + carrierId + "." + passengerId + "." + reason,
                "CanStrapPawn rejected reason=" + reason +
                " carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));
        }

        public static bool CanDeployShieldAt(IntVec3 cell, Map map, ThingDef deployedThingDef, Rot4 rot, out string reason)
        {
            reason = null;

            if (deployedThingDef == null)
            {
                reason = "Rucksacks_MissingDeployedShieldThingDef".Translate();
                return false;
            }
            if (map == null || !cell.InBounds(map))
            {
                reason = "Rucksacks_TargetCellOutsideMap".Translate();
                return false;
            }
            foreach (IntVec3 occupiedCell in GenAdj.OccupiedRect(cell, rot, deployedThingDef.size))
            {
                if (!occupiedCell.InBounds(map))
                {
                    reason = "Rucksacks_PortableShieldFootprintOutsideMap".Translate();
                    return false;
                }
                if (occupiedCell.Fogged(map))
                {
                    reason = "Rucksacks_CannotDeployInFog".Translate();
                    return false;
                }
                if (!occupiedCell.Standable(map))
                {
                    reason = "Rucksacks_PortableShieldNeedsClearStandableCells".Translate();
                    return false;
                }
                if (occupiedCell.GetEdifice(map) != null)
                {
                    reason = "Rucksacks_BuildingAlreadyThere".Translate();
                    return false;
                }
            }
            if (!GenSpawn.CanSpawnAt(deployedThingDef, cell, map, rot, canWipeEdifices: false))
            {
                reason = "Rucksacks_PortableShieldCannotBePlacedThere".Translate();
                return false;
            }

            return true;
        }

        public static bool CanUseWornRucksack(Pawn pawn, ThingComp comp)
        {
            return pawn != null && pawn.Spawned && !pawn.Destroyed && !pawn.Dead && !pawn.Downed && !pawn.InMentalState &&
                comp?.parent is Apparel apparel && !apparel.Destroyed && apparel.Wearer == pawn &&
                pawn.apparel?.WornApparel?.Contains(apparel) == true;
        }

        public static void DeployShield(Pawn pawn, CompPortableShieldRucksack comp, IntVec3 cell, Rot4 rot)
        {
            string reason = null;
            Apparel apparel = comp?.parent as Apparel;
            if (!CanUseWornRucksack(pawn, comp) || apparel == null ||
                !CanDeployShieldAt(cell, pawn.Map, comp.Props.deployedThingDef, rot, out reason))
            {
                Messages.Message(reason ?? "Rucksacks_CannotDeployPortableShield".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            Thing shield = ThingMaker.MakeThing(comp.Props.deployedThingDef);
            if (shield.TryGetComp<CompDeployedPortableShield>()?.TryStorePackedApparel(apparel) != true)
            {
                shield.Destroy(DestroyMode.Vanish);
                Messages.Message("Rucksacks_CannotDeployPortableShield".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            GenSpawn.Spawn(shield, cell, pawn.Map, rot, WipeMode.Vanish);
            shield.SetFaction(pawn.Faction);
            if (pawn.Faction == Faction.OfPlayer && pawn.Map == Find.CurrentMap &&
                Find.Selector != null && Find.Selector.IsSelected(pawn))
            {
                Find.Selector.ClearSelection();
                Find.Selector.Select(shield);
            }
            Messages.Message("Rucksacks_DeployedPortableShield".Translate(pawn.LabelShortCap), shield, MessageTypeDefOf.PositiveEvent);
        }

        public static Thing GetBreachableStructureAt(IntVec3 cell, Map map)
        {
            if (map == null || !cell.InBounds(map))
            {
                return null;
            }

            Thing edifice = cell.GetEdifice(map);
            return IsBreachableStructure(edifice) ? edifice : null;
        }

        public static bool CanDeployBreachingChargeAt(Thing targetStructure, IntVec3 cell, Map map, ThingDef deployedThingDef, out string reason)
        {
            reason = null;

            if (deployedThingDef == null)
            {
                reason = "Rucksacks_MissingBreachingChargeThingDef".Translate();
                return false;
            }
            if (map == null || !cell.InBounds(map))
            {
                reason = "Rucksacks_TargetCellOutsideMap".Translate();
                return false;
            }
            if (cell.Fogged(map))
            {
                reason = "Rucksacks_CannotDeployInFog".Translate();
                return false;
            }
            if (!IsBreachableStructure(targetStructure) || targetStructure.Map != map)
            {
                reason = "Rucksacks_ChooseStructureToBreach".Translate();
                return false;
            }
            if (!targetStructure.OccupiedRect().Contains(cell))
            {
                reason = "Rucksacks_BreachingChargeMustAttachToTarget".Translate();
                return false;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing.def == deployedThingDef || thing.TryGetComp<CompBreachingCharge>() != null)
                {
                    reason = "Rucksacks_BreachingChargeAlreadyAttached".Translate();
                    return false;
                }
            }

            return true;
        }

        public static Thing DeployBreachingCharge(Pawn pawn, CompBreachingRucksack comp, Thing targetStructure, IntVec3 cell)
        {
            string reason = null;
            Apparel apparel = comp?.parent as Apparel;
            if (!CanUseWornRucksack(pawn, comp) || apparel == null ||
                !CanDeployBreachingChargeAt(targetStructure, cell, pawn.Map, comp.DeployedThingDef, out reason))
            {
                Messages.Message(reason ?? "Rucksacks_CannotDeployBreachingCharge".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return null;
            }

            Thing charge = ThingMaker.MakeThing(comp.DeployedThingDef);
            CompBreachingCharge chargeComp = charge.TryGetComp<CompBreachingCharge>();
            if (chargeComp?.TryStorePackedApparel(apparel) != true)
            {
                charge.Destroy(DestroyMode.Vanish);
                Messages.Message("Rucksacks_CannotDeployBreachingCharge".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return null;
            }
            chargeComp?.StoreTargetStructure(targetStructure, pawn.Position);
            GenSpawn.Spawn(charge, cell, pawn.Map, WipeMode.Vanish);
            if (charge.def.CanHaveFaction)
            {
                charge.SetFaction(pawn.Faction);
            }
            Messages.Message("Rucksacks_DeployedBreachingCharge".Translate(pawn.LabelShortCap), charge, MessageTypeDefOf.PositiveEvent);
            return charge;
        }

        public static bool CanDeployDroneAt(IntVec3 cell, Map map, ThingDef droneThingDef, out string reason)
        {
            reason = null;

            if (droneThingDef == null)
            {
                reason = "Rucksacks_MissingDroneThingDef".Translate();
                return false;
            }
            if (map == null || !cell.InBounds(map))
            {
                reason = "Rucksacks_TargetCellOutsideMap".Translate();
                return false;
            }
            if (cell.Fogged(map))
            {
                reason = "Rucksacks_CannotDeployInFog".Translate();
                return false;
            }
            if (!cell.Standable(map))
            {
                reason = "Rucksacks_DroneNeedsClearStandableCell".Translate();
                return false;
            }
            if (cell.GetEdifice(map) != null)
            {
                reason = "Rucksacks_StructureAlreadyThere".Translate();
                return false;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Thing_KamikazeDrone)
                {
                    reason = "Rucksacks_DroneAlreadyDeployedThere".Translate();
                    return false;
                }
            }

            if (!GenSpawn.CanSpawnAt(droneThingDef, cell, map, Rot4.North, canWipeEdifices: false))
            {
                reason = "Rucksacks_DroneCannotBePlacedThere".Translate();
                return false;
            }

            return true;
        }

        public static Thing DeployDrone(Pawn pawn, CompDroneRucksack comp, IntVec3 cell)
        {
            string reason = null;
            if (!CanUseWornRucksack(pawn, comp) || !comp.CanDeploy(out reason) ||
                !CanDeployDroneAt(cell, pawn.Map, comp.Props.droneThingDef, out reason))
            {
                Messages.Message(reason ?? "Rucksacks_CannotDeployDrone".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return null;
            }
            if (!comp.TryConsumeDrone())
            {
                Messages.Message("Rucksacks_NoDronesLoaded".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return null;
            }

            Thing drone = ThingMaker.MakeThing(comp.Props.droneThingDef);
            if (drone == null)
            {
                comp.TryAddDrone();
                Messages.Message("Rucksacks_CannotDeployDroneMissing".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return null;
            }

            GenSpawn.Spawn(drone, cell, pawn.Map, WipeMode.Vanish);
            if (drone.def.CanHaveFaction)
            {
                drone.SetFaction(pawn.Faction);
            }

            Thing_KamikazeDrone kamikazeDrone = drone as Thing_KamikazeDrone;
            if (kamikazeDrone != null)
            {
                kamikazeDrone.InitializeDeployed(pawn, comp);
            }
            else
            {
                comp.NotifyDroneDeployed(drone);
            }

            Messages.Message("Rucksacks_DeployedDrone".Translate(pawn.LabelShortCap), drone, MessageTypeDefOf.PositiveEvent);
            return drone;
        }

        public static bool CanDeployDecoyAt(IntVec3 cell, Map map, ThingDef decoyThingDef, out string reason)
        {
            reason = null;

            if (decoyThingDef == null)
            {
                reason = "Rucksacks_MissingDecoyThingDef".Translate();
                return false;
            }
            if (map == null || !cell.InBounds(map))
            {
                reason = "Rucksacks_TargetCellOutsideMap".Translate();
                return false;
            }
            if (cell.Fogged(map))
            {
                reason = "Rucksacks_CannotDeployInFog".Translate();
                return false;
            }
            if (!cell.Standable(map))
            {
                reason = "Rucksacks_DecoyNeedsClearStandableCell".Translate();
                return false;
            }
            if (cell.GetEdifice(map) != null)
            {
                reason = "Rucksacks_StructureAlreadyThere".Translate();
                return false;
            }

            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Thing_RucksackDecoy)
                {
                    reason = "Rucksacks_DecoyAlreadyDeployedThere".Translate();
                    return false;
                }
            }

            if (!GenSpawn.CanSpawnAt(decoyThingDef, cell, map, Rot4.North, canWipeEdifices: false))
            {
                reason = "Rucksacks_DecoyCannotBePlacedThere".Translate();
                return false;
            }

            return true;
        }

        public static bool TryStartLaunchDecoyJob(Pawn pawn, CompDecoyRucksack comp, bool showMessages)
        {
            if (!TryFindDecoyLaunchCell(pawn, comp, out IntVec3 launchCell, out string reason))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Rucksacks_CannotLaunchDecoy".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            Job job = RucksackDeploymentUtility.MakeJob(RucksackDefOf.Rucksack_DeployDecoy, comp, launchCell);
            job.playerForced = true;
            bool accepted = pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            if (!accepted && showMessages)
            {
                Messages.Message("Rucksacks_CannotStartDecoyLaunchJob".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            }
            return accepted;
        }

        public static bool TryFindDecoyLaunchCell(Pawn pawn, CompDecoyRucksack comp, out IntVec3 launchCell, out string reason)
        {
            launchCell = IntVec3.Invalid;
            reason = null;
            if (pawn == null || comp == null || !comp.CanDeploy(out reason))
            {
                return false;
            }
            if (pawn.Map == null || !pawn.Spawned || pawn.InMentalState)
            {
                reason = "Rucksacks_SelectedPawnCannotLaunchDecoy".Translate();
                return false;
            }

            IntVec3 direction = pawn.Rotation.FacingCell;
            int launchDistance = Mathf.Max(1, comp.Props.launchDistance);
            for (int distance = launchDistance; distance >= 1; distance--)
            {
                IntVec3 candidate = pawn.Position + direction * distance;
                if (CanLaunchDecoyTo(pawn, comp, candidate, out _))
                {
                    launchCell = candidate;
                    return true;
                }
            }

            reason = "Rucksacks_NoClearLandingCellFront".Translate(pawn.LabelShortCap);
            return false;
        }

        public static bool CanLaunchDecoyTo(Pawn pawn, CompDecoyRucksack comp, IntVec3 cell, out string reason)
        {
            if (pawn == null || comp == null)
            {
                reason = "Rucksacks_NoPawnSelected".Translate();
                return false;
            }
            if (!CanDeployDecoyAt(cell, pawn.Map, comp.Props.decoyThingDef, out reason))
            {
                return false;
            }
            if (cell == pawn.Position)
            {
                reason = "Rucksacks_DecoyNeedsClearLandingCell".Translate();
                return false;
            }
            if (!GenSight.LineOfSight(pawn.Position, cell, pawn.Map, skipFirstCell: true))
            {
                reason = "Rucksacks_NoClearLaunchPath".Translate();
                return false;
            }
            return true;
        }

        public static void LaunchDecoy(Pawn pawn, CompDecoyRucksack comp, IntVec3 cell)
        {
            string reason = null;
            if (!CanUseWornRucksack(pawn, comp) || !comp.CanDeploy(out reason) ||
                !CanLaunchDecoyTo(pawn, comp, cell, out reason))
            {
                Messages.Message(reason ?? "Rucksacks_CannotLaunchDecoy".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            Thing_LaunchedDecoy launchedDecoy = ThingMaker.MakeThing(RucksackDefOf.Rucksack_LaunchedDecoy) as Thing_LaunchedDecoy;
            if (launchedDecoy == null)
            {
                DeployDecoy(pawn, comp, cell);
                return;
            }

            GenSpawn.Spawn(launchedDecoy, pawn.Position, pawn.Map, WipeMode.Vanish);
            if (launchedDecoy.def.CanHaveFaction)
            {
                launchedDecoy.SetFaction(pawn.Faction);
            }
            launchedDecoy.InitializeLaunch(pawn, comp, cell);
            comp.NotifyDecoyDeployed(launchedDecoy);
            Messages.Message("Rucksacks_LaunchedDecoy".Translate(pawn.LabelShortCap), launchedDecoy, MessageTypeDefOf.NeutralEvent);
        }

        public static void DeployDecoy(Pawn pawn, CompDecoyRucksack comp, IntVec3 cell)
        {
            string reason = null;
            if (!CanUseWornRucksack(pawn, comp) || !comp.CanDeploy(out reason) ||
                !CanDeployDecoyAt(cell, pawn.Map, comp.Props.decoyThingDef, out reason))
            {
                Messages.Message(reason ?? "Rucksacks_CannotDeployDecoy".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            Thing decoy = ThingMaker.MakeThing(comp.Props.decoyThingDef);
            if (decoy == null)
            {
                Messages.Message("Rucksacks_CannotDeployDecoyMissing".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            GenSpawn.Spawn(decoy, cell, pawn.Map, WipeMode.Vanish);
            if (decoy.def.CanHaveFaction)
            {
                decoy.SetFaction(pawn.Faction);
            }

            Thing_RucksackDecoy rucksackDecoy = decoy as Thing_RucksackDecoy;
            if (rucksackDecoy != null)
            {
                rucksackDecoy.InitializeDeployed(pawn, comp);
            }
            else
            {
                comp.NotifyDecoyDeployed(decoy);
            }

            Messages.Message("Rucksacks_DeployedDecoy".Translate(pawn.LabelShortCap), decoy, MessageTypeDefOf.PositiveEvent);
        }

        public static bool TryStartExplosiveWick(CompExplosive explosive, Thing instigator, int countdownTicks)
        {
            if (explosive == null)
            {
                return false;
            }
            if (!explosive.wickStarted)
            {
                ResolveStartWickMethods();
                try
                {
                    if (startWickMethod != null)
                    {
                        startWickMethod.Invoke(explosive, MakeStartWickArgs(startWickMethod, instigator, countdownTicks));
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[Rucksacks] Could not call CompExplosive.StartWick by reflection; falling back to direct wick state. " + ex);
                }
            }

            explosive.wickStarted = true;
            explosive.wickTicksLeft = Mathf.Max(1, countdownTicks);
            if (explosive.parent?.Spawned == true)
            {
                GenExplosion.NotifyNearbyPawnsOfDangerousExplosive(explosive.parent, DamageDefOf.Bomb, Faction.OfPlayer, instigator);
            }
            return explosive.wickStarted;
        }

        public static bool HasCombatExtendedExplosive(ThingWithComps thing)
        {
            return GetCombatExtendedExplosiveComp(thing) != null;
        }

        public static bool TryDetonateCombatExtendedExplosive(ThingWithComps thing, Thing instigator, float? direction)
        {
            ThingComp explosiveComp = GetCombatExtendedExplosiveComp(thing);
            if (explosiveComp == null || thing?.Map == null)
            {
                return false;
            }

            MethodInfo explodeMethod = GetCombatExtendedExplodeMethod(explosiveComp.GetType());
            if (explodeMethod == null)
            {
                return false;
            }

            List<FragmentAngleRestore> fragmentAngleRestores = direction.HasValue
                ? SetCombatExtendedFragmentDirection(thing, direction.Value)
                : null;

            try
            {
                explodeMethod.Invoke(explosiveComp, new object[]
                {
                    instigator ?? thing,
                    thing.Position.ToVector3Shifted(),
                    thing.Map,
                    1f,
                    direction.HasValue ? (object)direction.Value : null,
                    new List<Thing> { thing }
                });
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[Rucksacks] Could not detonate Combat Extended explosive comp. " + ex);
                return false;
            }
            finally
            {
                RestoreCombatExtendedFragmentAngles(fragmentAngleRestores);
            }
        }

        public static void EvacuatePawnsFromBlastRadius(Thing charge, float blastRadius, Pawn instigator)
        {
            if (charge == null || !charge.Spawned || charge.Map == null)
            {
                return;
            }

            Map map = charge.Map;
            List<CompBreachingCharge> armedCharges = FindArmedBreachingCharges(map);
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!ShouldEvacuateFromBreachingCharge(pawn, charge, blastRadius, instigator))
                {
                    continue;
                }
                if (ExistingGotoJobLeavesBlastRadius(pawn, charge, blastRadius, armedCharges))
                {
                    pawn.CurJob.targetC = charge;
                    continue;
                }
                if (!TryFindBreachingChargeEvacuationCell(pawn, charge, blastRadius, out IntVec3 destination, armedCharges))
                {
                    continue;
                }

                Job fleeJob = JobMaker.MakeJob(JobDefOf.Goto, destination);
                fleeJob.targetC = charge;
                fleeJob.expiryInterval = Mathf.Max(120, Mathf.RoundToInt(blastRadius * 60f));
                fleeJob.playerForced = pawn.Faction == Faction.OfPlayer;
                fleeJob.locomotionUrgency = LocomotionUrgency.Sprint;
                fleeJob.ignoreForbidden = true;
                pawn.pather?.StopDead();
                pawn.jobs.StartJob(fleeJob, JobCondition.InterruptForced, resumeCurJobAfterwards: false, tag: JobTag.Misc);
            }
        }

        private static bool IsBreachableStructure(Thing thing)
        {
            return thing != null &&
                !thing.Destroyed &&
                thing.Spawned &&
                thing.def.category == ThingCategory.Building &&
                thing.def.building?.isEdifice == true &&
                thing.def.useHitPoints;
        }

        private static void ResolveStartWickMethods()
        {
            if (startWickMethodsResolved)
            {
                return;
            }

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo[] methods = typeof(CompExplosive).GetMethods(flags);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (method.Name != "StartWick" || !CanSatisfyStartWickParameters(method))
                {
                    continue;
                }
                if (startWickMethod == null || method.GetParameters().Length > startWickMethod.GetParameters().Length)
                {
                    startWickMethod = method;
                }
            }
            startWickMethodsResolved = true;
        }

        private static ThingComp GetCombatExtendedExplosiveComp(ThingWithComps thing)
        {
            if (thing?.AllComps == null)
            {
                return null;
            }

            List<ThingComp> comps = thing.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                ThingComp comp = comps[i];
                if (IsTypeNamed(comp?.GetType(), CombatExtendedExplosiveCompClassName))
                {
                    return comp;
                }
            }
            return null;
        }

        private static MethodInfo GetCombatExtendedExplodeMethod(Type compType)
        {
            if (compType == null)
            {
                return null;
            }

            if (combatExtendedExplodeMethodsByType.TryGetValue(compType, out MethodInfo cachedMethod))
            {
                return cachedMethod;
            }

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo[] methods = compType.GetMethods(flags);
            MethodInfo resolvedMethod = null;
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (method.Name != "Explode")
                {
                    continue;
                }

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 6 &&
                    typeof(Thing).IsAssignableFrom(parameters[0].ParameterType) &&
                    parameters[1].ParameterType == typeof(Vector3) &&
                    parameters[2].ParameterType == typeof(Map) &&
                    parameters[3].ParameterType == typeof(float) &&
                    parameters[4].ParameterType == typeof(float?) &&
                    parameters[5].ParameterType == typeof(List<Thing>))
                {
                    resolvedMethod = method;
                    break;
                }
            }

            combatExtendedExplodeMethodsByType[compType] = resolvedMethod;
            return resolvedMethod;
        }

        private static List<FragmentAngleRestore> SetCombatExtendedFragmentDirection(ThingWithComps thing, float direction)
        {
            List<FragmentAngleRestore> restores = null;
            if (thing?.AllComps == null)
            {
                return null;
            }

            List<ThingComp> comps = thing.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                ThingComp comp = comps[i];
                if (!IsTypeNamed(comp?.GetType(), CombatExtendedFragmentsCompClassName) || comp.props == null)
                {
                    continue;
                }

                FieldInfo field = comp.props.GetType().GetField("fragXZAngleRange", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null || field.FieldType != typeof(FloatRange))
                {
                    continue;
                }

                FloatRange oldRange = (FloatRange)field.GetValue(comp.props);
                field.SetValue(comp.props, new FloatRange(direction - CombatExtendedDirectionalFragmentHalfAngle, direction + CombatExtendedDirectionalFragmentHalfAngle));
                if (restores == null)
                {
                    restores = new List<FragmentAngleRestore>();
                }
                restores.Add(new FragmentAngleRestore(comp.props, field, oldRange));
            }

            return restores;
        }

        private static void RestoreCombatExtendedFragmentAngles(List<FragmentAngleRestore> restores)
        {
            if (restores == null)
            {
                return;
            }

            for (int i = 0; i < restores.Count; i++)
            {
                FragmentAngleRestore restore = restores[i];
                restore.Field.SetValue(restore.Props, restore.Range);
            }
        }

        private static bool IsTypeNamed(Type type, string fullName)
        {
            while (type != null)
            {
                if (type.FullName == fullName)
                {
                    return true;
                }
                type = type.BaseType;
            }
            return false;
        }

        private static bool CanSatisfyStartWickParameters(MethodInfo method)
        {
            ParameterInfo[] parameters = method.GetParameters();
            for (int i = 0; i < parameters.Length; i++)
            {
                Type parameterType = parameters[i].ParameterType;
                if (typeof(Thing).IsAssignableFrom(parameterType) ||
                    parameterType == typeof(int) ||
                    parameterType == typeof(bool) ||
                    parameters[i].HasDefaultValue)
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        private static object[] MakeStartWickArgs(MethodInfo method, Thing instigator, int countdownTicks)
        {
            ParameterInfo[] parameters = method.GetParameters();
            object[] args = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                Type parameterType = parameters[i].ParameterType;
                if (typeof(Thing).IsAssignableFrom(parameterType))
                {
                    args[i] = instigator;
                }
                else if (parameterType == typeof(int))
                {
                    args[i] = countdownTicks;
                }
                else if (parameterType == typeof(bool))
                {
                    args[i] = false;
                }
                else if (parameters[i].HasDefaultValue)
                {
                    args[i] = parameters[i].DefaultValue;
                }
                else
                {
                    args[i] = parameterType.IsValueType ? Activator.CreateInstance(parameterType) : null;
                }
            }
            return args;
        }

        private static bool ShouldEvacuateFromBreachingCharge(Pawn pawn, Thing charge, float blastRadius, Pawn instigator)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.Map != charge.Map)
            {
                return false;
            }
            if (pawn.RaceProps?.Humanlike != true)
            {
                return false;
            }
            Faction armingFaction = charge.Faction ?? instigator?.Faction;
            bool friendlyToArmingFaction = armingFaction != null && pawn.Faction != null &&
                !pawn.Faction.HostileTo(armingFaction);
            if (pawn != instigator && pawn.Faction != Faction.OfPlayer && !friendlyToArmingFaction)
            {
                return false;
            }
            if (pawn.Position.DistanceTo(charge.Position) > blastRadius + BreachingChargeEvacuationMargin)
            {
                return false;
            }
            return pawn.jobs != null;
        }

        private static List<CompBreachingCharge> FindArmedBreachingCharges(Map map)
        {
            List<CompBreachingCharge> charges = new List<CompBreachingCharge>();
            foreach (Thing thing in map.listerThings.AllThings)
            {
                CompBreachingCharge comp = thing.TryGetComp<CompBreachingCharge>();
                if (comp?.IsArmed == true && !thing.Destroyed && thing.Spawned && thing.Map == map)
                {
                    charges.Add(comp);
                }
            }
            return charges;
        }

        private static bool IsOutsideBreachingChargeBlastRadii(IntVec3 cell, Thing charge, float blastRadius,
            List<CompBreachingCharge> armedCharges)
        {
            if (cell.DistanceTo(charge.Position) <= blastRadius + BreachingChargeEvacuationMargin)
            {
                return false;
            }
            foreach (CompBreachingCharge other in armedCharges)
            {
                if (other.parent != charge &&
                    cell.DistanceTo(other.parent.Position) <= other.Props.evacuationRadius + BreachingChargeEvacuationMargin)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool ExistingGotoJobLeavesBlastRadius(Pawn pawn, Thing charge, float blastRadius,
            List<CompBreachingCharge> armedCharges)
        {
            Job currentJob = pawn.jobs?.curJob;
            return currentJob?.def == JobDefOf.Goto &&
                currentJob.targetA.IsValid &&
                IsValidBreachingChargeEvacuationCell(pawn, charge, currentJob.targetA.Cell, blastRadius, armedCharges);
        }

        private static bool TryFindBreachingChargeEvacuationCell(Pawn pawn, Thing charge, float blastRadius,
            out IntVec3 destination, List<CompBreachingCharge> armedCharges)
        {
            destination = IntVec3.Invalid;
            Map map = pawn.Map;
            float searchRadius = blastRadius + BreachingChargeSearchRadiusExtra;
            float bestScore = float.MaxValue;

            foreach (IntVec3 cell in GenRadial.RadialCellsAround(charge.Position, searchRadius, useCenter: false))
            {
                if (!IsValidBreachingChargeEvacuationCell(pawn, charge, cell, blastRadius, armedCharges))
                {
                    continue;
                }

                float distanceFromCharge = cell.DistanceTo(charge.Position);
                float travelDistance = cell.DistanceTo(pawn.Position);
                float score = travelDistance + distanceFromCharge * 0.01f;
                if (score < bestScore)
                {
                    bestScore = score;
                    destination = cell;
                }
            }

            return destination.IsValid && destination.InBounds(map);
        }

        private static bool IsValidBreachingChargeEvacuationCell(Pawn pawn, Thing charge, IntVec3 cell, float blastRadius,
            List<CompBreachingCharge> armedCharges)
        {
            Map map = pawn.Map;
            return cell.InBounds(map) &&
                !cell.Fogged(map) &&
                cell.Standable(map) &&
                IsOutsideBreachingChargeBlastRadii(cell, charge, blastRadius, armedCharges) &&
                pawn.CanReach(cell, PathEndMode.OnCell, Danger.Deadly);
        }

        public static IntVec3 FindReleaseCell(Pawn carrier)
        {
            Map map = carrier.Map;
            if (CellFinder.TryFindRandomAdjacentCell(carrier.Position, map, c => c.Standable(map), out IntVec3 result))
            {
                return result;
            }
            return carrier.Position;
        }

        private class PassengerVisualFollowState
        {
            public Pawn Carrier;
            public Vector3 StartDrawPos;
            public float Blend;
            public int LastBlendFrame;
        }

        private struct FragmentAngleRestore
        {
            public readonly CompProperties Props;
            public readonly FieldInfo Field;
            public readonly FloatRange Range;

            public FragmentAngleRestore(CompProperties props, FieldInfo field, FloatRange range)
            {
                Props = props;
                Field = field;
                Range = range;
            }
        }
    }
}
