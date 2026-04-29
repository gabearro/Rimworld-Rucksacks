using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Thing_KamikazeDrone : Building, IAttackTarget
    {
        private const float InvalidHeading = -1f;
        private const int RepathIntervalTicks = 90;

        private Thing targetThing;
        private Thing sourceRucksack;
        private Pawn launcher;
        private Vector3 exactPosition;
        private PawnPath currentPath;
        private IntVec3 nextPathCell = IntVec3.Invalid;
        private IntVec3 pathTargetCell = IntVec3.Invalid;
        private int nextRepathTick;
        private bool detonating;
        private bool packingAway;
        private float lastHeading = InvalidHeading;

        private CompKamikazeDrone DroneComp => GetComp<CompKamikazeDrone>();

        private CompProperties_KamikazeDrone DroneProps => DroneComp?.Props;

        public bool IsLaunched => targetThing != null && !targetThing.DestroyedOrNull();

        public override Vector3 DrawPos => exactPosition == Vector3.zero ? base.DrawPos : exactPosition;

        Thing IAttackTarget.Thing => this;

        public LocalTargetInfo TargetCurrentlyAimingAt
        {
            get
            {
                if (targetThing.DestroyedOrNull())
                {
                    return LocalTargetInfo.Invalid;
                }
                return new LocalTargetInfo(targetThing);
            }
        }

        public float TargetPriorityFactor => IsLaunched ? 1.8f : 1.1f;

        public bool ThreatDisabled(IAttackTargetSearcher disabledFor)
        {
            return Destroyed || !Spawned || detonating;
        }

        public void InitializeDeployed(Pawn launcherPawn, CompDroneRucksack sourceComp)
        {
            launcher = launcherPawn;
            sourceRucksack = sourceComp?.parent;
            exactPosition = Position.ToVector3Shifted();
            sourceComp?.NotifyDroneDeployed(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref targetThing, "targetThing");
            Scribe_References.Look(ref sourceRucksack, "sourceRucksack");
            Scribe_References.Look(ref launcher, "launcher");
            Scribe_Values.Look(ref detonating, "detonating");
            Scribe_Values.Look(ref lastHeading, "lastHeading", InvalidHeading);

            float exactX = exactPosition.x;
            float exactZ = exactPosition.z;
            Scribe_Values.Look(ref exactX, "exactX", 0f);
            Scribe_Values.Look(ref exactZ, "exactZ", 0f);
            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                exactPosition = new Vector3(exactX, 0f, exactZ);
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (exactPosition == Vector3.zero)
            {
                exactPosition = Position.ToVector3Shifted();
            }
            if (respawningAfterLoad)
            {
                GetSourceComp()?.NotifyDroneDeployed(this);
            }
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (!detonating && !packingAway)
            {
                GetSourceComp()?.NotifyDroneGone(this);
                ReleasePath();
            }
            base.DeSpawn(mode);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            GetSourceComp()?.NotifyDroneGone(this);
            ReleasePath();
            base.Destroy(mode);
        }

        protected override void Tick()
        {
            base.Tick();
            if (detonating || targetThing.DestroyedOrNull())
            {
                if (targetThing.DestroyedOrNull())
                {
                    targetThing = null;
                    ReleasePath();
                }
                return;
            }
            if (targetThing.Map != Map)
            {
                targetThing = null;
                ReleasePath();
                return;
            }

            MoveTowardTarget();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                yield return gizmo;
            }

            if (Faction != Faction.OfPlayer || !Spawned || detonating)
            {
                yield break;
            }

            Command_Action attackCommand = new Command_Action
            {
                defaultLabel = "Attack target",
                defaultDesc = "Order the drone to race into a target and detonate.",
                icon = TexCommand.Attack,
                action = BeginTargetingAttack
            };
            if (IsLaunched)
            {
                attackCommand.Disable("Drone is already attacking.");
            }
            yield return attackCommand;
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
            {
                yield return option;
            }

            if (selPawn == null || selPawn.Faction != Faction.OfPlayer)
            {
                yield break;
            }

            if (!CanPackInto(selPawn, out string reason))
            {
                yield return new FloatMenuOption("Cannot pack drone: " + reason, null);
                yield break;
            }

            yield return new FloatMenuOption("Pack drone into rucksack", () =>
            {
                Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_PackKamikazeDrone, this);
                job.playerForced = true;
                selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }, MenuOptionPriority.High, revalidateClickTarget: this);
        }

        public bool CanPackInto(Pawn pawn, out string reason)
        {
            reason = null;
            if (pawn == null || pawn.Dead || pawn.Downed)
            {
                reason = "selected pawn cannot pack the drone.";
                return false;
            }
            if (IsLaunched)
            {
                reason = "drone is already attacking.";
                return false;
            }
            if (detonating)
            {
                reason = "drone is detonating.";
                return false;
            }
            if (!Spawned || pawn.Map != Map)
            {
                reason = "drone is not available.";
                return false;
            }
            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            if (comp == null)
            {
                reason = "no worn drone rucksack.";
                return false;
            }
            if (comp.HasActiveDrone && comp.ActiveDrone != this)
            {
                reason = "another drone from this rucksack is deployed.";
                return false;
            }
            if (!comp.CanAcceptPackedDrone)
            {
                reason = "rucksack magazine is full.";
                return false;
            }
            if (!pawn.CanReach(this, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "no path.";
                return false;
            }
            return true;
        }

        public bool PackInto(Pawn pawn)
        {
            if (!CanPackInto(pawn, out string reason))
            {
                Messages.Message(reason ?? "Cannot pack drone.", MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            CompDroneRucksack comp = RucksackUtility.GetDroneRucksackComp(pawn);
            if (!comp.TryAddDrone())
            {
                Messages.Message("Cannot pack drone: rucksack magazine is full.", MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            GetSourceComp()?.NotifyDroneGone(this);
            comp.NotifyDroneGone(this);
            packingAway = true;
            Destroy(DestroyMode.Vanish);
            Messages.Message(pawn.LabelShortCap + " packed the drone into the rucksack.", pawn, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public override void Kill(DamageInfo? dinfo = null, Hediff exactCulprit = null)
        {
            if (!detonating && Spawned)
            {
                Thing instigator = dinfo.HasValue ? dinfo.Value.Instigator : null;
                if (DetonateNow(instigator))
                {
                    return;
                }
            }
            base.Kill(dinfo, exactCulprit);
        }

        public bool DetonateNow(Thing instigator)
        {
            if (detonating || !Spawned || Map == null)
            {
                return false;
            }

            detonating = true;
            Map map = Map;
            IntVec3 cell = Position;
            Thing blamedThing = instigator ?? (Thing)launcher ?? this;
            GetSourceComp()?.NotifyDroneGone(this);

            if (RucksackUtility.TryDetonateCombatExtendedExplosive(this, blamedThing, DirectionForExplosion()))
            {
                if (!Destroyed)
                {
                    Destroy(DestroyMode.Vanish);
                }
                return true;
            }

            CompExplosive explosive = GetComp<CompExplosive>();
            if (explosive != null)
            {
                CompProperties_Explosive props = explosive.Props;
                explosive.destroyedThroughDetonation = true;
                GenExplosion.DoExplosion(cell, map, explosive.ExplosiveRadius(), props.explosiveDamageType, blamedThing,
                    damAmount: props.damageAmountBase,
                    armorPenetration: props.armorPenetrationBase,
                    explosionSound: props.explosionSound,
                    applyDamageToExplosionCellsNeighbors: props.applyDamageToExplosionCellsNeighbors,
                    chanceToStartFire: props.chanceToStartFire,
                    damageFalloff: props.damageFalloff,
                    ignoredThings: new List<Thing> { this });
                ApplyVanillaShrapnel(cell, map, blamedThing, explosive.ExplosiveRadius());
                if (!Destroyed)
                {
                    Destroy(DestroyMode.Vanish);
                }
                return true;
            }

            CompProperties_KamikazeDrone propsFallback = DroneProps;
            GenExplosion.DoExplosion(cell, map, propsFallback?.explosionRadius ?? 2.2f, DamageDefOf.Bomb, blamedThing,
                damAmount: propsFallback?.explosionDamage ?? 120,
                armorPenetration: propsFallback?.armorPenetration ?? 0.5f,
                applyDamageToExplosionCellsNeighbors: true,
                chanceToStartFire: 0f,
                damageFalloff: true,
                ignoredThings: new List<Thing> { this });
            ApplyVanillaShrapnel(cell, map, blamedThing, propsFallback?.explosionRadius ?? 2.2f);
            if (!Destroyed)
            {
                Destroy(DestroyMode.Vanish);
            }
            return true;
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!text.NullOrEmpty())
            {
                text += "\n";
            }
            return text + (IsLaunched ? "Attacking: " + targetThing.LabelShortCap : "Idle. Can be ordered to attack or packed into a drone rucksack.");
        }

        private void BeginTargetingAttack()
        {
            TargetingParameters parameters = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetBuildings = true,
                canTargetItems = true,
                canTargetFires = false,
                canTargetLocations = false,
                canTargetSelf = false,
                canTargetAnimals = true,
                canTargetHumans = true,
                canTargetMechs = true,
                canTargetSubhumans = true,
                canTargetEntities = true,
                validator = target => CanAttackTarget(target.Thing)
            };

            Find.Targeter.BeginTargeting(parameters, OrderAttackTarget);
        }

        private void OrderAttackTarget(LocalTargetInfo target)
        {
            if (!CanAttackTarget(target.Thing))
            {
                Messages.Message("Drone cannot attack that target.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            targetThing = target.Thing;
            ReleasePath();
            if (!TryEnsurePathToTarget(showFailureMessage: true))
            {
                targetThing = null;
                ReleasePath();
                return;
            }
            Messages.Message("Drone attacking " + targetThing.LabelShortCap + ".", new LookTargets(this, targetThing), MessageTypeDefOf.NeutralEvent);
        }

        private bool CanAttackTarget(Thing target)
        {
            return target != null &&
                target != this &&
                !target.Destroyed &&
                target.Spawned &&
                target.Map == Map &&
                !target.Position.Fogged(Map);
        }

        private void MoveTowardTarget()
        {
            if (ReachedTarget())
            {
                DetonateNow(targetThing);
                return;
            }
            if (!TryEnsurePathToTarget(showFailureMessage: false))
            {
                if (CanDetonateFromCurrentPosition())
                {
                    DetonateNow(targetThing);
                    return;
                }

                targetThing = null;
                ReleasePath();
                return;
            }

            if (!nextPathCell.IsValid || nextPathCell == Position)
            {
                if (!TryConsumeNextPathCell())
                {
                    if (ReachedTarget() || CanDetonateFromCurrentPosition())
                    {
                        DetonateNow(targetThing);
                    }
                    else
                    {
                        ReleasePath();
                    }
                    return;
                }
            }

            Vector3 targetPos = nextPathCell.ToVector3Shifted();
            Vector3 current = DrawPos;
            Vector3 delta = targetPos - current;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= 0.001f)
            {
                MoveToCell(nextPathCell);
                nextPathCell = IntVec3.Invalid;
                return;
            }

            float speed = Mathf.Max(0.01f, DroneProps?.moveSpeedPerTick ?? 0.12f);
            Vector3 direction = delta / distance;
            lastHeading = direction.AngleFlat();
            if (distance <= speed)
            {
                exactPosition = targetPos;
                MoveToCell(nextPathCell);
                nextPathCell = IntVec3.Invalid;
                if (ReachedTarget())
                {
                    DetonateNow(targetThing);
                }
                return;
            }

            exactPosition = current + direction * speed;
        }

        private void MoveToCell(IntVec3 nextCell)
        {
            Map map = Map;
            if (map == null || !nextCell.InBounds(map) || nextCell == Position)
            {
                return;
            }

            map.thingGrid.Deregister(this);
            Position = nextCell;
            map.thingGrid.Register(this);
            exactPosition = nextCell.ToVector3Shifted();
        }

        private bool TryEnsurePathToTarget(bool showFailureMessage)
        {
            if (targetThing.DestroyedOrNull() || targetThing.Map != Map)
            {
                return false;
            }
            if (nextPathCell.IsValid && nextPathCell != Position)
            {
                return true;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (currentPath != null &&
                currentPath.Found &&
                !currentPath.Finished &&
                (pathTargetCell == targetThing.Position || ticksGame < nextRepathTick))
            {
                return true;
            }

            ReleasePath();
            TraverseParms traverseParms = DroneTraverseParms();
            LocalTargetInfo target = new LocalTargetInfo(targetThing);
            if (!Map.reachability.CanReach(Position, target, PathEndMode.Touch, traverseParms))
            {
                if (showFailureMessage)
                {
                    Messages.Message("Drone cannot reach that target.", MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            PawnPath path = Map.pathFinder.FindPathNow(Position, target, traverseParms, peMode: PathEndMode.Touch);
            if (path == null || !path.Found)
            {
                path?.ReleaseToPool();
                if (showFailureMessage)
                {
                    Messages.Message("Drone cannot find a path to that target.", MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            currentPath = path;
            pathTargetCell = targetThing.Position;
            nextPathCell = IntVec3.Invalid;
            nextRepathTick = ticksGame + RepathIntervalTicks;
            return true;
        }

        private bool TryConsumeNextPathCell()
        {
            while (currentPath != null && currentPath.Found && !currentPath.Finished && currentPath.NodesLeftCount > 0)
            {
                IntVec3 cell = currentPath.ConsumeNextNode();
                if (cell == Position)
                {
                    continue;
                }
                if (!CanMoveThroughPathCell(cell))
                {
                    ReleasePath();
                    return false;
                }

                nextPathCell = cell;
                return true;
            }

            return false;
        }

        private bool CanMoveThroughPathCell(IntVec3 cell)
        {
            if (!cell.InBounds(Map) || cell.Fogged(Map))
            {
                return false;
            }

            Building edifice = cell.GetEdifice(Map);
            return edifice == null || edifice is Building_Door;
        }

        private bool ReachedTarget()
        {
            if (targetThing.DestroyedOrNull() || targetThing.Map != Map)
            {
                return false;
            }

            Vector3 delta = targetThing.DrawPos - DrawPos;
            delta.y = 0f;
            if (delta.magnitude <= (DroneProps?.impactRadius ?? 0.45f))
            {
                return true;
            }

            CellRect rect = targetThing.OccupiedRect();
            return Position.x >= rect.minX - 1 &&
                Position.x <= rect.maxX + 1 &&
                Position.z >= rect.minZ - 1 &&
                Position.z <= rect.maxZ + 1;
        }

        private bool CanDetonateFromCurrentPosition()
        {
            if (targetThing.DestroyedOrNull() || targetThing.Map != Map || Map == null)
            {
                return false;
            }

            float triggerRadius = DetonationFallbackRadius();
            if (triggerRadius <= 0f || DistanceToTargetRect() > triggerRadius)
            {
                return false;
            }

            return Position == targetThing.Position ||
                GenSight.LineOfSight(Position, targetThing.Position, Map, skipFirstCell: true);
        }

        private float DetonationFallbackRadius()
        {
            CompProperties_KamikazeDrone props = DroneProps;
            float impactRadius = props?.impactRadius ?? 0.45f;
            float explosionRadius = props?.explosionRadius ?? 2.2f;
            return Mathf.Max(impactRadius, Mathf.Min(explosionRadius, 3f));
        }

        private float DistanceToTargetRect()
        {
            CellRect rect = targetThing.OccupiedRect();
            float minX = rect.minX;
            float maxX = rect.maxX + 1f;
            float minZ = rect.minZ;
            float maxZ = rect.maxZ + 1f;
            Vector3 pos = DrawPos;
            float closestX = Mathf.Clamp(pos.x, minX, maxX);
            float closestZ = Mathf.Clamp(pos.z, minZ, maxZ);
            float dx = pos.x - closestX;
            float dz = pos.z - closestZ;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private TraverseParms DroneTraverseParms()
        {
            if (launcher != null && !launcher.Destroyed)
            {
                return TraverseParms.For(launcher, Danger.Deadly, TraverseMode.ByPawn);
            }
            return TraverseParms.For(TraverseMode.PassDoors, Danger.Deadly);
        }

        private void ReleasePath()
        {
            if (currentPath != null)
            {
                currentPath.ReleaseToPool();
                currentPath = null;
            }
            nextPathCell = IntVec3.Invalid;
            pathTargetCell = IntVec3.Invalid;
        }

        private void ApplyVanillaShrapnel(IntVec3 origin, Map map, Thing instigator, float blastRadius)
        {
            CompProperties_KamikazeDrone props = DroneProps;
            int shrapnelCount = Mathf.Max(0, props?.shrapnelCount ?? 0);
            if (shrapnelCount <= 0 || map == null)
            {
                return;
            }

            float shrapnelRadius = Mathf.Max(blastRadius, props?.shrapnelRadius ?? blastRadius);
            if (shrapnelRadius <= 0f)
            {
                return;
            }

            List<Pawn> candidates = new List<Pawn>();
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(origin, map, shrapnelRadius, useCenter: true))
            {
                Pawn pawn = thing as Pawn;
                if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.Map != map)
                {
                    continue;
                }
                if (pawn.Position != origin && !GenSight.LineOfSight(origin, pawn.Position, map, skipFirstCell: true))
                {
                    continue;
                }
                candidates.Add(pawn);
            }
            if (candidates.Count == 0)
            {
                return;
            }

            float baseDamage = Mathf.Max(1f, props?.shrapnelDamage ?? 9f);
            float armorPenetration = Mathf.Max(0f, props?.shrapnelArmorPenetration ?? 0.35f);
            int fragmentsLeft = shrapnelCount;
            Vector3 originVector = origin.ToVector3Shifted();
            for (int i = 0; i < candidates.Count && fragmentsLeft > 0; i++)
            {
                Pawn pawn = candidates[i];
                if (pawn.Dead || pawn.Destroyed)
                {
                    continue;
                }

                float distance = pawn.Position.DistanceTo(origin);
                float distanceFactor = Mathf.Clamp01(1f - distance / shrapnelRadius);
                int hitCount = Mathf.Min(fragmentsLeft, Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1f, 4f, distanceFactor))));
                for (int j = 0; j < hitCount && !pawn.Dead && !pawn.Destroyed; j++)
                {
                    float damage = baseDamage * Rand.Range(0.75f, 1.25f) * Mathf.Lerp(0.45f, 1f, distanceFactor);
                    Vector3 impactVector = pawn.DrawPos - originVector;
                    impactVector.y = 0f;
                    float angle = impactVector.sqrMagnitude > 0.001f ? impactVector.AngleFlat() : -1f;
                    pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut, damage, armorPenetration, angle, instigator));
                }
                fragmentsLeft -= hitCount;
            }
        }

        private float? DirectionForExplosion()
        {
            if (lastHeading >= 0f)
            {
                return lastHeading;
            }
            if (!targetThing.DestroyedOrNull())
            {
                Vector3 delta = targetThing.DrawPos - DrawPos;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.001f)
                {
                    return delta.AngleFlat();
                }
            }
            return null;
        }

        private CompDroneRucksack GetSourceComp()
        {
            return sourceRucksack?.TryGetComp<CompDroneRucksack>();
        }
    }
}
