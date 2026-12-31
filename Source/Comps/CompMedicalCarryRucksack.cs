using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_MedicalCarryRucksack : CompProperties
    {
        public int strapTicks = 240;
        public int unstrapTicks = 120;
        public float passengerInterceptRearArc = 130f;
        public float passengerInterceptDamageFactor = 0.8f;
        public float passengerInterceptCarrierDamageFactor = 0.2f;
        public float passengerBackDrawOffset = 0.2f;
        public float passengerSideDrawOffset = 0.06f;
        public float passengerAltitudeDrawOffset = 0.025f;

        public CompProperties_MedicalCarryRucksack()
        {
            compClass = typeof(CompMedicalCarryRucksack);
        }
    }

    public class CompMedicalCarryRucksack : ThingComp
    {
        private Pawn carriedPawn;
        private bool passengerStored;

        public CompProperties_MedicalCarryRucksack Props => (CompProperties_MedicalCarryRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public Pawn CarriedPawn => carriedPawn;

        public bool HasPassenger => carriedPawn != null && !carriedPawn.DestroyedOrNull() && !carriedPawn.Dead;

        public bool PassengerStored => passengerStored;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref carriedPawn, "carriedPawn");
            Scribe_Values.Look(ref passengerStored, "passengerStored", defaultValue: false);
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            ReleasePassenger(pawn, forced: true);
        }

        public override void Notify_WearerDied()
        {
            base.Notify_WearerDied();
            ReleasePassenger(Wearer, forced: true);
        }

        public override void Notify_Downed()
        {
            base.Notify_Downed();
            ReleasePassenger(Wearer, forced: true);
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            ReleasePassenger(Wearer, forced: true);
        }

        public override void CompTick()
        {
            base.CompTick();
            MaintainCarry();
        }

        public void MaintainCarry()
        {
            if (passengerStored)
            {
                return;
            }

            Pawn wearer = Wearer;
            if (!HasPassenger)
            {
                if (carriedPawn != null)
                {
                    RucksackDebug.Trace("MaintainCarry clearing invalid passenger carrier=" + RucksackDebug.PawnSummary(wearer) +
                        " passenger=" + RucksackDebug.PawnSummary(carriedPawn));
                }
                RucksackUtility.UnregisterMountedPassenger(this, carriedPawn);
                if (!(wearer?.carryTracker?.CarriedThing is Pawn))
                {
                    RemoveCarrierHediff(wearer);
                }
                carriedPawn = null;
                return;
            }

            PawnFlyer activeFlyer = null;
            bool carrierFlying = wearer != null && RucksackUtility.TryGetActiveCarrierFlyer(wearer, out activeFlyer);
            Map carrierMap = carrierFlying ? activeFlyer.Map : wearer?.Map;
            if (wearer == null || wearer.DestroyedOrNull() || wearer.Dead || wearer.Downed || wearer.InMentalState ||
                (!wearer.Spawned && !carrierFlying) ||
                !carriedPawn.Spawned || carrierMap == null || carriedPawn.Map != carrierMap ||
                (wearer.Faction != carriedPawn.Faction && !carriedPawn.IsPrisonerOfColony) ||
                (!carriedPawn.Downed && carriedPawn.HostileTo(wearer)) ||
                RucksackUtility.GetMedicalCarryComp(carriedPawn)?.HasPassenger == true)
            {
                RucksackDebug.Trace("MaintainCarry releasing invalid mounted state carrier=" + RucksackDebug.PawnSummary(wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(carriedPawn));
                ReleasePassenger(wearer, forced: true);
                return;
            }

            RucksackDebug.TraceThrottled("mounted-state." + carriedPawn.ThingID,
                "MaintainCarry mounted state carrier=" + RucksackDebug.PawnSummary(wearer) +
                " passenger=" + RucksackDebug.PawnSummary(carriedPawn));
            RucksackUtility.RegisterMountedPassenger(this, carriedPawn);
            AddCarrierHediff(wearer);
            if (carrierFlying)
            {
                RucksackUtility.MaintainCarrierFlyer(activeFlyer);
                return;
            }
            KeepPassengerWithCarrier(wearer);
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Faction != Faction.OfPlayer || wearer.Dead || wearer.Downed || wearer.InMentalState)
            {
                yield break;
            }

            if (HasPassenger)
            {
                yield return RucksackUtility.MakeReleasePassengerCommand(this);
                yield break;
            }

            yield return new Command_Action
            {
                defaultLabel = "Rucksacks_StrapPawn".Translate(),
                defaultDesc = "Rucksacks_StrapPawnDesc".Translate(),
                icon = TexCommand.SelectCarriedPawn,
                action = () => BeginTargetingPassenger(wearer)
            };
        }

        public override string CompInspectStringExtra()
        {
            if (!HasPassenger)
            {
                return null;
            }

            return "Rucksacks_StrappedPassengerInspect".Translate(carriedPawn.LabelShortCap);
        }

        public bool TryStrap(Pawn passenger, out string reason)
        {
            Pawn wearer = Wearer;
            RucksackDebug.Trace("TryStrap requested carrier=" + RucksackDebug.PawnSummary(wearer) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));
            if (!RucksackUtility.CanStrapPawn(wearer, passenger, out reason))
            {
                RucksackDebug.Trace("TryStrap rejected reason=" + reason +
                    " carrier=" + RucksackDebug.PawnSummary(wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                return false;
            }

            RucksackUtility.BeginPassengerVisualFollow(wearer, passenger);
            passenger.pather?.StopDead();
            carriedPawn = passenger;
            RucksackUtility.RegisterMountedPassenger(this, passenger);
            RucksackUtility.EndStrapLock(wearer, passenger);
            RucksackUtility.StartPassengerCarriedJob(wearer, passenger);
            AddCarrierHediff(wearer);
            KeepPassengerWithCarrier(wearer);
            RucksackDebug.Trace("TryStrap success carrier=" + RucksackDebug.PawnSummary(wearer) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));
            Messages.Message("Rucksacks_StrappedToCarrier".Translate(passenger.LabelShortCap, wearer.LabelShortCap), new LookTargets(wearer, passenger), MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public void ReleasePassenger(Pawn carrier, bool forced = false)
        {
            carrier = carrier ?? Wearer ?? carriedPawn?.CarriedBy;
            bool releaseDeferred = false;
            if (passengerStored && carriedPawn != null)
            {
                releaseDeferred = !RucksackPassengerReleaseUtility.TryReleaseStoredPassenger(carrier, carriedPawn);
                passengerStored = false;
                RucksackDebug.Trace("ReleasePassenger restored stashed passenger carrier=" + RucksackDebug.PawnSummary(carrier) +
                    " passenger=" + RucksackDebug.PawnSummary(carriedPawn));
            }

            if (!HasPassenger)
            {
                RucksackDebug.Trace("ReleasePassenger ignored; no passenger carrier=" + RucksackDebug.PawnSummary(carrier));
                if (!(carrier?.carryTracker?.CarriedThing is Pawn))
                {
                    RemoveCarrierHediff(carrier);
                }
                carriedPawn = null;
                return;
            }

            Pawn passenger = carriedPawn;
            RucksackDebug.Trace("ReleasePassenger start forced=" + forced +
                " carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));
            carriedPawn = null;
            RucksackUtility.UnregisterMountedPassenger(this, passenger);
            RucksackUtility.EndPassengerVisualFollow(passenger);
            if (!releaseDeferred)
            {
                RemoveCarrierHediff(carrier);
            }
            else
            {
                AddCarrierHediff(carrier);
            }
            RucksackUtility.EndStrapLock(carrier, passenger);
            RucksackUtility.ReleasePassengerCarriedJob(passenger);

            if (carrier != null && carrier.Spawned)
            {
                IntVec3 releaseCell = RucksackUtility.FindReleaseCell(carrier);
                RucksackDebug.Trace("ReleasePassenger releaseCell=" + releaseCell +
                    " passengerCarriedBy=" + RucksackDebug.PawnSummary(passenger.CarriedBy));
                if (passenger.CarriedBy == carrier)
                {
                    carrier.carryTracker.TryDropCarriedThing(releaseCell, ThingPlaceMode.Near, out Thing _);
                }
                else if (passenger.Spawned && passenger.Map == carrier.Map && releaseCell.IsValid)
                {
                    if (passenger.Position != releaseCell)
                    {
                        passenger.Position = releaseCell;
                    }
                    passenger.Notify_Teleported(endCurrentJob: false, resetTweenedPos: true);
                }
            }
            passenger.pather?.StopDead();
            RucksackUtility.WakeReleasedPassenger(passenger);

            if (!forced && carrier != null)
            {
                Messages.Message("Rucksacks_UnstrappedFromCarrier".Translate(passenger.LabelShortCap, carrier.LabelShortCap), new LookTargets(carrier, passenger), MessageTypeDefOf.PositiveEvent);
            }
        }

        public void Notify_PassengerJoinedCaravan()
        {
            passengerStored = false;
            ReleasePassenger(Wearer, forced: true);
        }

        private void BeginTargetingPassenger(Pawn wearer)
        {
            TargetingParameters parameters = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetHumans = true,
                canTargetMechs = false,
                canTargetAnimals = false,
                canTargetBuildings = false,
                canTargetItems = false,
                validator = target =>
                {
                    Pawn passenger = target.Thing as Pawn;
                    return RucksackUtility.CanStrapPawn(wearer, passenger, out _);
                }
            };

            Find.Targeter.BeginTargeting(parameters, target =>
            {
                Pawn passenger = target.Pawn;
                RucksackDebug.Trace("Target selected carrier=" + RucksackDebug.PawnSummary(wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(passenger));
                if (!RucksackUtility.CanStrapPawn(wearer, passenger, out string reason))
                {
                    RucksackDebug.Trace("Target rejected reason=" + reason +
                        " carrier=" + RucksackDebug.PawnSummary(wearer) +
                        " passenger=" + RucksackDebug.PawnSummary(passenger));
                    Messages.Message(reason, MessageTypeDefOf.RejectInput, historical: false);
                    return;
                }

                Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_StrapPawn, passenger);
                job.targetB = wearer;
                job.playerForced = true;
                if (wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                {
                    RucksackDebug.Trace("Carrier accepted strap job carrier=" + RucksackDebug.PawnSummary(wearer) +
                        " passenger=" + RucksackDebug.PawnSummary(passenger) +
                        " job=" + RucksackDebug.JobSummary(job));
                }
                else
                {
                    RucksackDebug.Trace("Carrier rejected strap job carrier=" + RucksackDebug.PawnSummary(wearer) +
                        " passenger=" + RucksackDebug.PawnSummary(passenger) +
                        " job=" + RucksackDebug.JobSummary(job));
                    Messages.Message("Rucksacks_CannotStrapPawnNow".Translate(wearer.LabelShortCap, passenger.LabelShortCap), MessageTypeDefOf.RejectInput, historical: false);
                }
            }, wearer);
        }

        private void KeepPassengerWithCarrier(Pawn wearer)
        {
            if (!HasPassenger || wearer == null || !wearer.Spawned)
            {
                return;
            }

            carriedPawn.pather?.StopDead();
            if (carriedPawn.Position != wearer.Position)
            {
                RucksackDebug.Trace("KeepPassengerWithCarrier syncing passenger cell carrier=" + RucksackDebug.PawnSummary(wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(carriedPawn));
                carriedPawn.Position = wearer.Position;
                carriedPawn.Notify_Teleported(endCurrentJob: false, resetTweenedPos: false);
            }
            carriedPawn.Rotation = wearer.Rotation;

            if (!RucksackUtility.IsPassengerMountedSustainJobForCarrier(carriedPawn, wearer))
            {
                RucksackDebug.Trace("KeepPassengerWithCarrier restarting carried job carrier=" + RucksackDebug.PawnSummary(wearer) +
                    " passenger=" + RucksackDebug.PawnSummary(carriedPawn));
                RucksackUtility.StartPassengerCarriedJob(wearer, carriedPawn);
            }
        }

        public void Notify_CarrierMoved()
        {
            Pawn wearer = Wearer;
            if (HasPassenger && wearer != null && wearer.Spawned)
            {
                KeepPassengerWithCarrier(wearer);
            }
        }

        public bool TryStashPassengerForCarrierDespawn(DestroyMode mode)
        {
            if (mode != DestroyMode.Vanish)
            {
                return false;
            }

            return TryStashPassengerForCarrierContainer("carrier despawn");
        }

        public bool TryPreparePassengerStorage()
        {
            if (passengerStored)
            {
                return true;
            }
            if (!HasPassenger)
            {
                return false;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.carryTracker == null)
            {
                return false;
            }

            Pawn passenger = carriedPawn;
            Thing currentlyCarried = wearer.carryTracker.CarriedThing;
            if (currentlyCarried != null && currentlyCarried != passenger)
            {
                bool movedToInventory = !(currentlyCarried is Pawn) && wearer.inventory?.innerContainer != null &&
                    wearer.inventory.innerContainer.TryAddOrTransfer(currentlyCarried, canMergeWithExistingStacks: false);
                if (!movedToInventory)
                {
                    Map dropMap = wearer.MapHeld ?? passenger.MapHeld;
                    IntVec3 dropCell = wearer.Spawned ? wearer.Position : passenger.PositionHeld;
                    if (dropMap == null || !dropCell.IsValid || !dropCell.InBounds(dropMap) ||
                        !wearer.carryTracker.innerContainer.TryDrop(currentlyCarried, dropCell, dropMap, ThingPlaceMode.Near, out _))
                    {
                        return false;
                    }
                }
            }
            return wearer.carryTracker.innerContainer.Contains(passenger) ||
                wearer.carryTracker.innerContainer.CanAcceptAnyOf(passenger, canMergeWithExistingStacks: false);
        }

        public bool TryStashPassengerForCarrierContainer(string reason)
        {
            if (!HasPassenger || passengerStored || !TryPreparePassengerStorage())
            {
                return false;
            }

            Pawn wearer = Wearer;
            Pawn passenger = carriedPawn;

            RucksackDebug.Trace("StashPassengerForCarrierContainer reason=" + reason +
                " carrier=" + RucksackDebug.PawnSummary(wearer) +
                " passenger=" + RucksackDebug.PawnSummary(passenger));

            RucksackUtility.EndPassengerVisualFollow(passenger);
            Map previousMap = passenger.Map;
            IntVec3 previousPosition = passenger.Position;
            if (passenger.Spawned)
            {
                passenger.DeSpawn(DestroyMode.Vanish);
            }
            if (!wearer.carryTracker.innerContainer.Contains(passenger))
            {
                if (!wearer.carryTracker.innerContainer.TryAddOrTransfer(passenger, canMergeWithExistingStacks: false))
                {
                    if (previousMap != null)
                    {
                        GenSpawn.Spawn(passenger, previousPosition, previousMap);
                        RucksackUtility.BeginPassengerVisualFollow(wearer, passenger);
                    }
                    else if (passenger.holdingOwner == null)
                    {
                        RucksackPassengerReleaseUtility.TryReleaseStoredPassenger(wearer, passenger);
                    }
                    return false;
                }
            }
            passengerStored = true;
            return true;
        }

        public void UnstashPassengerAtCarrier()
        {
            if (!passengerStored)
            {
                return;
            }

            Pawn wearer = Wearer;
            if (wearer == null || !wearer.Spawned || wearer.Map == null)
            {
                return;
            }

            UnstashPassengerAt(wearer, wearer.Position, wearer.Map, restartJob: true);
        }

        public void UnstashPassengerAtFlyer(PawnFlyer flyer)
        {
            if (!passengerStored || flyer == null || flyer.Map == null)
            {
                return;
            }

            UnstashPassengerAt(Wearer, flyer.Position, flyer.Map, restartJob: true);
        }

        private void UnstashPassengerAt(Pawn carrier, IntVec3 spawnCell, Map spawnMap, bool restartJob)
        {
            if (!passengerStored)
            {
                return;
            }

            Pawn passenger = carriedPawn;
            if (passenger == null || passenger.Dead || passenger.Destroyed)
            {
                if (carrier?.carryTracker?.innerContainer != null && passenger != null &&
                    carrier.carryTracker.innerContainer.Contains(passenger))
                {
                    carrier.carryTracker.innerContainer.Remove(passenger);
                }
                passengerStored = false;
                carriedPawn = null;
                RemoveCarrierHediff(carrier);
                return;
            }

            if (carrier?.carryTracker?.innerContainer?.Contains(passenger) == true)
            {
                carrier.carryTracker.innerContainer.Remove(passenger);
            }

            if (!passenger.Spawned && spawnMap != null)
            {
                GenSpawn.Spawn(passenger, spawnCell, spawnMap);
            }

            passengerStored = false;

            if (carrier != null)
            {
                RucksackUtility.BeginPassengerVisualFollow(carrier, passenger);
                AddCarrierHediff(carrier);
            }
            passenger.pather?.StopDead();
            RucksackUtility.RegisterMountedPassenger(this, passenger);
            if (restartJob && carrier != null)
            {
                RucksackUtility.StartPassengerCarriedJob(carrier, passenger);
            }
            if (carrier != null && carrier.Spawned)
            {
                KeepPassengerWithCarrier(carrier);
            }

            RucksackDebug.Trace("UnstashPassengerAt carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(passenger) +
                " cell=" + spawnCell);
        }

        private static void AddCarrierHediff(Pawn pawn)
        {
            if (pawn != null && !pawn.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger))
            {
                pawn.health.AddHediff(RucksackDefOf.Rucksack_CarryingPassenger);
            }
        }

        internal static void RemoveCarrierHediff(Pawn pawn)
        {
            Hediff hediff = pawn?.health?.hediffSet?.GetFirstHediffOfDef(RucksackDefOf.Rucksack_CarryingPassenger);
            if (hediff != null)
            {
                pawn.health.RemoveHediff(hediff);
            }
        }
    }
}
