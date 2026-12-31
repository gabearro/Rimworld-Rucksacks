using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_CryoRucksack : CompProperties
    {
        public int freezeTicks = 240;
        public int autoTriggerLethalThreshold = 6000;
        public int autoTriggerGraceTicks = 600;
        public int autoTriggerEmergencyBufferTicks = 120;
        public float autoTriggerNearbyAllyRadius = 12f;

        public CompProperties_CryoRucksack()
        {
            compClass = typeof(CompCryoRucksack);
        }
    }

    public enum FreezeReason
    {
        AutoSelf,
        ManualSelf,
        ManualTarget
    }

    public class CompCryoRucksack : ThingComp
    {
        private int pendingAutoTriggerStartTick = -1;

        public CompProperties_CryoRucksack Props => (CompProperties_CryoRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref pendingAutoTriggerStartTick, "pendingAutoTriggerStartTick", -1);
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

            Command_Action selfFreezeCommand = new Command_Action
            {
                defaultLabel = "Rucksacks_CryoFreezeSelf".Translate(),
                defaultDesc = "Rucksacks_CryoFreezeSelfDesc".Translate(),
                icon = TexCommand.HoldOpen,
                action = () =>
                {
                    if (!TryFreezePawn(wearer, FreezeReason.ManualSelf))
                    {
                        Messages.Message("Rucksacks_CannotCryoFreezeSelf".Translate(),
                            MessageTypeDefOf.RejectInput, historical: false);
                    }
                }
            };
            yield return selfFreezeCommand;

            Command_Action targetFreezeCommand = new Command_Action
            {
                defaultLabel = "Rucksacks_CryoFreezeTarget".Translate(),
                defaultDesc = "Rucksacks_CryoFreezeTargetDesc".Translate(),
                icon = TexCommand.Attack,
                action = () => new Designator_CryoFreezeTarget(wearer, this).BeginTargeting()
            };
            yield return targetFreezeCommand;
        }

        public void MaintainAutoTrigger()
        {
            Pawn wearer = Wearer;
            if (wearer == null || wearer.Dead || wearer.Destroyed || !wearer.Spawned)
            {
                pendingAutoTriggerStartTick = -1;
                return;
            }

            if (!wearer.Downed)
            {
                pendingAutoTriggerStartTick = -1;
                return;
            }

            if (!TryGetBloodLossDeathTicks(wearer, out int ticksUntilDeath))
            {
                pendingAutoTriggerStartTick = -1;
                return;
            }

            int currentTick = Find.TickManager.TicksGame;
            if (pendingAutoTriggerStartTick == -1)
            {
                pendingAutoTriggerStartTick = currentTick;
                RucksackDebug.Trace("CryoAutoTrigger lethal-down clock started wearer=" +
                    RucksackDebug.PawnSummary(wearer));
            }

            int graceTicks = Props?.autoTriggerGraceTicks ?? 600;
            int emergencyBufferTicks = Math.Max(60, Props?.autoTriggerEmergencyBufferTicks ?? 120);
            bool deathBeforeGrace = ticksUntilDeath <= graceTicks + emergencyBufferTicks;

            if (!deathBeforeGrace && AnyAlliedRescuerEnRoute(wearer))
            {
                RucksackDebug.TraceThrottled("cryo.autotrigger.defer." + wearer.ThingID,
                    "CryoAutoTrigger deferring; ally en route wearer=" +
                    RucksackDebug.PawnSummary(wearer));
                return;
            }

            if (!deathBeforeGrace && currentTick - pendingAutoTriggerStartTick < graceTicks)
            {
                return;
            }

            RucksackDebug.Trace("CryoAutoTrigger firing wearer=" + RucksackDebug.PawnSummary(wearer) +
                " elapsedTicks=" + (currentTick - pendingAutoTriggerStartTick) +
                " ticksUntilDeath=" + ticksUntilDeath +
                " emergency=" + deathBeforeGrace);
            TryFreezePawn(wearer, FreezeReason.AutoSelf);
        }

        private bool TryGetBloodLossDeathTicks(Pawn wearer, out int ticksUntilDeath)
        {
            ticksUntilDeath = int.MaxValue;
            if (wearer.health == null) return false;
            float bleedRate = wearer.health.hediffSet.BleedRateTotal;
            if (bleedRate <= 0f) return false;
            ticksUntilDeath = HealthUtility.TicksUntilDeathDueToBloodLoss(wearer);
            int threshold = Props?.autoTriggerLethalThreshold ?? 6000;
            return ticksUntilDeath <= threshold;
        }

        private bool AnyAlliedRescuerEnRoute(Pawn wearer)
        {
            Map map = wearer.Map;
            if (map == null) return false;
            float radius = Props?.autoTriggerNearbyAllyRadius ?? 12f;
            float radiusSquared = radius * radius;
            JobDef rescue = JobDefOf.Rescue;
            JobDef tend = JobDefOf.TendPatient;
            JobDef strap = RucksackDefOf.Rucksack_StrapPawn;

            foreach (Pawn other in map.mapPawns.AllPawnsSpawned)
            {
                if (other == null || other == wearer) continue;
                if (other.Dead || other.Downed || !other.Spawned) continue;
                if (other.Faction == null || other.Faction != wearer.Faction) continue;
                if (other.Position.DistanceToSquared(wearer.Position) > radiusSquared) continue;

                Job j = other.CurJob;
                if (j == null) continue;
                if (j.def != rescue && j.def != tend && j.def != strap) continue;

                Thing tA = j.targetA.Thing;
                Thing tB = j.targetB.Thing;
                if (tA == wearer || tB == wearer) return true;
            }
            return false;
        }

        public bool TryFreezePawn(Pawn target, FreezeReason reason)
        {
            if (target == null || target.Dead || target.Destroyed)
            {
                RucksackDebug.Trace("CryoTryFreezePawn invalid target reason=" + reason +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            HediffDef cryoDef = RucksackDefOf.Rucksack_CryoStasis;

            if (target.health == null || target.health.hediffSet == null)
            {
                RucksackDebug.Trace("CryoTryFreezePawn target health unavailable reason=" + reason +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            if (target.health.hediffSet.HasHediff(cryoDef))
            {
                if (reason != FreezeReason.AutoSelf)
                {
                    Messages.Message("Rucksacks_AlreadyInCryoStasis".Translate(target.LabelShortCap),
                        target, MessageTypeDefOf.RejectInput, historical: false);
                }
                RucksackDebug.Trace("CryoTryFreezePawn already frozen reason=" + reason +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            Pawn wearer = Wearer;
            if (parent.DestroyedOrNull() || wearer == null || wearer.Dead || !wearer.Spawned ||
                wearer.Map == null || !target.Spawned || target.Map != wearer.Map ||
                RucksackUtility.GetCryoComp(wearer) != this ||
                (reason == FreezeReason.AutoSelf && target != wearer) ||
                (reason == FreezeReason.ManualSelf && (target != wearer || !RucksackUtility.CanUseWornRucksack(wearer, this))) ||
                (reason == FreezeReason.ManualTarget && (!RucksackUtility.CanUseWornRucksack(wearer, this) ||
                    target.RaceProps?.Humanlike != true || !wearer.CanReachImmediate(target, PathEndMode.Touch))))
            {
                RucksackDebug.Trace("CryoTryFreezePawn invalid activation context reason=" + reason +
                    " wearer=" + RucksackDebug.PawnSummary(wearer) +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            RucksackDebug.Trace("CryoTryFreezePawn firing reason=" + reason +
                " wearer=" + RucksackDebug.PawnSummary(wearer) +
                " target=" + RucksackDebug.PawnSummary(target));

            bool stabilizedBefore = RucksackUtility.StabilizeCryoBloodLoss(target);
            target.jobs?.StopAll(ifLayingKeepLaying: false);
            target.pather?.StopDead();

            Hediff cryo = HediffMaker.MakeHediff(cryoDef, target);
            cryo.Severity = 1f;
            target.health.AddHediff(cryo);
            bool stabilizedAfter = RucksackUtility.StabilizeCryoBloodLoss(target);
            if (stabilizedBefore || stabilizedAfter)
            {
                RucksackDebug.Trace("CryoTryFreezePawn stabilized blood loss target=" +
                    RucksackDebug.PawnSummary(target));
            }

            if (target.Map != null && target.Position.IsValid)
            {
                FleckMaker.ThrowDustPuff(target.DrawPos, target.Map, 1.5f);
            }

            Apparel apparel = parent as Apparel;
            if (apparel != null)
            {
                if (wearer.apparel?.WornApparel?.Contains(apparel) == true)
                {
                    wearer.apparel.Remove(apparel);
                }
                if (!apparel.Destroyed)
                {
                    apparel.Destroy(DestroyMode.Vanish);
                }
            }

            Messages.Message("Rucksacks_PlacedInCryoStasis".Translate(target.LabelShortCap),
                target, MessageTypeDefOf.NeutralEvent);
            return true;
        }
    }
}
