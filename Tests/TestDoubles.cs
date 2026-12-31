namespace HarmonyLib
{
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type type, string method) { }
    }
}

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new();
        public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized => magnitude > 0 ? new(x / magnitude, y / magnitude, z / magnitude) : zero;
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public static Vector3 operator /(Vector3 a, float b) => new(a.x / b, a.y / b, a.z / b);
        public static bool operator ==(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object value) => value is Vector3 other && this == other;
        public override int GetHashCode() => HashCode.Combine(x, y, z);
    }

    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int CeilToInt(float value) => (int)Math.Ceiling(value);
        public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
        public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);
        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Min(params int[] values) => values.Min();
        public static float Sqrt(float value) => MathF.Sqrt(value);
        public const float Deg2Rad = MathF.PI / 180f;
        public static float Cos(float value) => MathF.Cos(value);
        public static float Lerp(float a, float b, float value) => a + (b - a) * Clamp01(value);
        public static int RoundToInt(float value) => (int)Math.Round(value);
    }
}

namespace RimWorld
{
    public enum QualityCategory { Normal, Excellent, Legendary }
    public enum ArtGenerationContext { Colony }
    public class Apparel : Verse.ThingWithComps
    {
        public Pawn_ApparelTracker Tracker;
        public Verse.Pawn Wearer => Tracker?.pawn;
        public bool WornByCorpse;
        public string Dye, Style;
    }
    public class Pawn_ApparelTracker : TestHolder
    {
        public Verse.Pawn pawn;
        public bool RejectWear;
        public Func<Verse.ThingDef, bool> WearCompatible = _ => true;
        public int CompatibilityChecks;
        public Pawn_ApparelTracker(Verse.Pawn pawn) { this.pawn = pawn; }
        public List<Apparel> WornApparel => contents.OfType<Apparel>().ToList();
        public bool CanWearWithoutDroppingAnything(Verse.ThingDef def) { CompatibilityChecks++; return WearCompatible(def); }
        public void Wear(Apparel apparel)
        {
            if (RejectWear) return;
            if (contents.TryAddOrTransfer(apparel, false)) apparel.Tracker = this;
        }
        public void Remove(Apparel apparel) { contents.Remove(apparel); apparel.Tracker = null; }
    }
    public static class ApparelUtility
    {
        public static bool HasPartsToWear(Verse.Pawn pawn, Verse.ThingDef def) => pawn.HasApparelParts;
    }
    public class CompQuality : Verse.ThingComp
    {
        public QualityCategory Quality;
        public void SetQuality(QualityCategory value, ArtGenerationContext context) { Quality = value; }
    }
    public class Faction
    {
        public static Faction OfPlayer = new Faction();
        public readonly HashSet<Faction> Enemies = new();
        public bool HostileTo(Faction other) => Enemies.Contains(other);
    }

    public class StatDef
    {
        public string defName;
    }

    public static class StatDefOf
    {
        public static StatDef MarketValue = new StatDef { defName = "MarketValue" };
        public static StatDef Mass = new StatDef { defName = "Mass" };
    }

    public static class ThingDefOf
    {
        public static Verse.ThingDef Steel = new Verse.ThingDef { defName = "Steel", Value = 2f };
        public static Verse.ThingDef Cloth = new Verse.ThingDef { defName = "Cloth", Value = 1.5f };
        public static Verse.ThingDef MedicineIndustrial = new Verse.ThingDef { IsMedicine = true, Value = 18f };
    }
}

namespace Verse
{
    public interface IExposable { void ExposeData(); }

    public static class Scribe_Values
    {
        public static readonly Dictionary<string, int> Data = new();
        public static bool Loading;
        public static void Look(ref int value, string name, int defaultValue = 0)
        {
            if (Loading) value = Data.TryGetValue(name, out int saved) ? saved : defaultValue;
            else Data[name] = value;
        }
        public static void Look(ref bool value, string name, bool defaultValue = false)
        {
            int raw = value ? 1 : 0;
            Look(ref raw, name, defaultValue ? 1 : 0);
            value = raw != 0;
        }
        public static void Look<T>(ref T value, string name, T defaultValue = default) where T : struct, Enum
        {
            int raw = Convert.ToInt32(value);
            Look(ref raw, name, Convert.ToInt32(defaultValue));
            value = (T)Enum.ToObject(typeof(T), raw);
        }
    }

    public static class DefDatabase<T> where T : class
    {
        public static List<T> AllDefsListForReading = new();
        public static T GetNamedSilentFail(string name) => AllDefsListForReading.FirstOrDefault(
            def => (string)def.GetType().GetField("defName").GetValue(def) == name);
    }

    public struct IntVec3
    {
        public static IntVec3 Invalid => new(-1);
        public int x;
        public int y, z;
        public IntVec3(int x) : this(x, 0, 0) { }
        public IntVec3(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
        public bool IsValid => x >= 0;
        public bool InBounds(Map map) => map != null && x >= 0 && x < 100 && z >= 0 && z < 100;
        public bool Fogged(Map map) => map.Fog.Contains(this);
        public Building GetEdifice(Map map) => map.Edifices.GetValueOrDefault(this);
        public bool WalkableByNormal(Map map) => !map.Unwalkable.Contains(this) &&
            (GetEdifice(map) is RimWorld.Building_Door || GetEdifice(map)?.def?.passability != Traversability.Impassable);
        public bool Walkable(Map map) => WalkableByNormal(map) && !map.FenceBlocked.Contains(this);
        public bool Standable(Map map) => InBounds(map) && WalkableByNormal(map);
        public float DistanceToSquared(IntVec3 other) => (x - other.x) * (x - other.x) + (z - other.z) * (z - other.z);
        public float DistanceTo(IntVec3 other) => MathF.Sqrt(DistanceToSquared(other));
        public UnityEngine.Vector3 ToVector3Shifted() => new(x + 0.5f, 0f, z + 0.5f);
        public static bool operator ==(IntVec3 a, IntVec3 b) => a.x == b.x && a.z == b.z;
        public static bool operator !=(IntVec3 a, IntVec3 b) => !(a == b);
        public override bool Equals(object obj) => obj is IntVec3 other && this == other;
        public override int GetHashCode() => x;
    }

    public class ThingGrid
    {
        private readonly Dictionary<int, List<Thing>> cells = new();
        public int Count(IntVec3 cell) => cells.TryGetValue(cell.x, out var things) ? things.Count : 0;
        public void Register(Thing thing)
        {
            if (!cells.ContainsKey(thing.Position.x)) cells[thing.Position.x] = new();
            cells[thing.Position.x].Add(thing);
        }
        public void Deregister(Thing thing)
        {
            if (cells.TryGetValue(thing.Position.x, out var things)) things.Remove(thing);
        }
    }

    public class ListerThings
    {
        public readonly List<Thing> All = new();
        public List<Thing> AllThings => All;
        public List<Thing> ThingsOfDef(ThingDef def) => All.Where(thing => thing.def == def).ToList();
    }

    public class Map
    {
        private readonly Dictionary<Type, MapComponent> components = new();
        public IntVec3 Center => new IntVec3(50);
        public T GetComponent<T>() where T : MapComponent
        {
            if (!components.ContainsKey(typeof(T))) components[typeof(T)] = (T)Activator.CreateInstance(typeof(T), this);
            return (T)components[typeof(T)];
        }
        public readonly ThingGrid thingGrid = new();
        public readonly ListerThings listerThings = new();
        public readonly MapPawns mapPawns = new();
        public bool ClearSight = true;
        public readonly HashSet<IntVec3> Fog = new();
        public readonly HashSet<IntVec3> Unwalkable = new();
        public readonly HashSet<IntVec3> FenceBlocked = new();
        public readonly Dictionary<IntVec3, Building> Edifices = new();
        public readonly Verse.AI.Reachability reachability = new();
        public readonly Verse.AI.ReservationManager reservationManager = new();
        public readonly Verse.AI.PathFinder pathFinder = new();
    }

    public class Thing
    {
        public virtual void Tick() { }
        public virtual void TickInterval(int delta) { }
        public virtual void TickRare() { }
        public virtual void TickLong() { }
        public void DoTick()
        {
            if (Destroyed) return;
            switch (def.tickerType)
            {
                case TickerType.Normal: Tick(); if (!Destroyed) TickInterval(1); break;
                case TickerType.Rare: TickRare(); break;
                case TickerType.Long: TickLong(); break;
            }
        }
        public virtual void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (Spawned) Map?.thingGrid.Deregister(this);
            Spawned = false;
            Map = null;
        }
        public virtual IEnumerable<Gizmo> GetGizmos() => Array.Empty<Gizmo>();
        public bool Destroyed;
        public bool Spawned = true;
        public bool IsHostile;
        public bool InInventory;
        public bool Forbidden;
        public bool IsForbidden(Pawn pawn) => Forbidden;
        public bool Dormant;
        public IThingHolder ParentHolder => holdingOwner?.Owner;
        public Map MapHeld => Spawned ? Map : (this as RimWorld.Apparel)?.Wearer?.Map;
        public IntVec3 PositionHeld => Spawned ? Position : (this as RimWorld.Apparel)?.Wearer?.Position ?? Position;
        public int thingIDNumber;
        public Map Map = new();
        public RimWorld.Faction Faction;
        public string LabelCap = "thing";
        public string LabelShortCap => LabelCap;
        public UnityEngine.Vector3? DrawPosition;
        public virtual UnityEngine.Vector3 DrawPos => DrawPosition ?? Position.ToVector3Shifted();
        public int Width = 1, Depth = 1;
        public CellRect OccupiedRect() => new(Position.x, Position.z, Position.x + Width - 1, Position.z + Depth - 1);
        public float MarketValue;
        public ThingDef def;
        public ThingOwner holdingOwner;
        public int HitPoints = 100, MaxHitPoints = 100;
        public Rot4 Rotation;
        public int stackCount = 1;
        public Thing SplitOff(int count)
        {
            if (count >= stackCount) return this;
            stackCount -= count;
            return new Thing { def = def, stackCount = count };
        }
        public readonly Dictionary<Type, object> Components = new();
        public T TryGetComp<T>() where T : class => Components.TryGetValue(typeof(T), out object comp) ? comp as T : null;
        public T GetComp<T>() where T : class => TryGetComp<T>();
        public void SetFaction(RimWorld.Faction faction) => Faction = faction;
        public void Destroy(DestroyMode mode = DestroyMode.Vanish) { Destroyed = true; Spawned = false; }
        public string ThingID => thingIDNumber.ToString();
        private IntVec3 position;
        public IntVec3 Position
        {
            get => position;
            set
            {
                if (value == position) return;
                if (Spawned) Map.thingGrid.Deregister(this);
                position = value;
                if (Spawned) Map.thingGrid.Register(this);
            }
        }
        public bool HostileTo(Pawn other) => IsHostile;
        public bool HostileTo(Thing other) => IsHostile;
        public bool HostileTo(RimWorld.Faction faction) => IsHostile;
        public readonly Dictionary<string, float> Stats = new();
        public float GetStatValue(RimWorld.StatDef stat) => Stats.TryGetValue(stat.defName, out float value) ? value : 1f;
    }

    public static class Extensions
    {
        public static bool DestroyedOrNull(this Thing thing) => thing == null || thing.Destroyed;
        public static string Translate(this string key, params object[] args) => key;
        public static bool IsHashIntervalTick(this Thing thing, int interval) =>
            (Find.TickManager.TicksGame + thing.thingIDNumber) % interval == 0;
    }

    public enum TickerType { Never, Normal, Rare, Long }
    public static class GenTicks
    {
        public const int TickRareInterval = 250, TickLongInterval = 2000;
    }
    public enum Traversability { Standable, PassThroughOnly, Impassable }
    public class ThingDef
    {
        public TickerType tickerType;
        public Traversability passability;
        public string LabelCap => defName;
        public UnityEngine.Texture2D uiIcon;
        public string defName;
        public bool IsMedicine;
        public bool IsRangedWeapon;
        public bool destroyOnDrop;
        public ThingCategory category = ThingCategory.Item;
        public List<VerbProperties> Verbs = new() { new VerbProperties() };
        public float Value;
        public bool CanHaveFaction = true;
        public Func<Thing> Factory;
        public ApparelProperties apparel;
        public float GetStatValueAbstract(RimWorld.StatDef stat) => Value;
    }
    public class ApparelProperties { }

    public class ThingFilter
    {
        private readonly HashSet<ThingDef> allowed = new();
        public void SetDisallowAll() => allowed.Clear();
        public void SetAllow(ThingDef def, bool value) { if (value) allowed.Add(def); else allowed.Remove(def); }
        public bool Allows(ThingDef def) => allowed.Contains(def);
        public bool Allows(Thing thing) => Allows(thing.def);
    }

    public class ThingWithComps : Thing
    {
        public CompEquippable Equippable = new();
        public new T TryGetComp<T>() where T : class => base.TryGetComp<T>() ?? Equippable as T;
        public override void Tick()
        {
            Equippable?.CompTick();
            foreach (ThingComp comp in Components.Values.OfType<ThingComp>()) comp.CompTick();
        }
        public override void TickInterval(int delta)
        { foreach (ThingComp comp in Components.Values.OfType<ThingComp>()) comp.CompTickInterval(delta); }
        public override void TickRare()
        { foreach (ThingComp comp in Components.Values.OfType<ThingComp>()) comp.CompTickRare(); }
        public override void TickLong()
        { foreach (ThingComp comp in Components.Values.OfType<ThingComp>()) comp.CompTickLong(); }
    }

    public class ThingComp
    {
        public object props;
        public ThingWithComps parent;
        public IThingHolder ParentHolder => parent?.holdingOwner?.Owner;
        public virtual void PostExposeData() { }
        public virtual void PostDestroy(DestroyMode mode, Map previousMap) { }
        public virtual void CompTick() { }
        public virtual void CompTickInterval(int delta) { }
        public virtual void CompTickRare() { }
        public virtual void CompTickLong() { }
        public virtual float GetStatOffset(RimWorld.StatDef stat) => 0f;
    }
    public class CompEquippable
    {
        public virtual void CompTick() => VerbTracker.VerbsTick();
        public Verb PrimaryVerb = new();
        public List<Verb> ExtraVerbs = new();
        public List<Verb> AllVerbs => new[] { PrimaryVerb }.Concat(ExtraVerbs).ToList();
        public VerbTracker VerbTracker => new(this);
    }
    public class Verb
    {
        public VerbProperties verbProps = new();
        public Thing caster;
        public bool Bursting;
        public LocalTargetInfo CurrentTarget;
        public int ResetCount, EquipmentLostCount, Shots;
        public Action OnEquipmentLost;
        public Action OnTick;
        public int Casts;
        public int BurstSize = 1;
        public int BurstRemaining;
        public bool IsAvailable = true;
        public bool Available() => IsAvailable;
        public bool Incendiary;
        public bool IsIncendiary_Ranged() => Incendiary;
        public bool TryStartCastOn(LocalTargetInfo target, LocalTargetInfo destination, bool surpriseAttack,
            bool canHitNonTargetPawns, bool preventFriendlyFire, bool nonInterruptingSelfCast)
        {
            Casts++;
            CurrentTarget = target;
            Shots++;
            BurstRemaining = BurstSize - 1;
            Bursting = BurstRemaining > 0;
            return true;
        }
        public void Reset() { Bursting = false; CurrentTarget = LocalTargetInfo.Invalid; ResetCount++; }
        public void Notify_EquipmentLost() { EquipmentLostCount++; OnEquipmentLost?.Invoke(); }
        public void VerbTick()
        {
            if (!Bursting) return;
            if (caster == null) throw new NullReferenceException("Active burst has no caster.");
            Shots++;
            if (BurstRemaining > 0 && --BurstRemaining == 0) Bursting = false;
            OnTick?.Invoke();
        }
    }
    public class VerbTracker
    {
        private readonly CompEquippable comp;
        public VerbTracker(CompEquippable comp) { this.comp = comp; }
        public void VerbsTick() { foreach (Verb verb in comp.AllVerbs) verb?.VerbTick(); }
    }
    public class VerbProperties
    {
        public bool IsMeleeAttack, onlyManualCast;
        public float range = 30f;
        public float minRange;
        public int Cooldown = 60;
        public int AdjustedCooldownTicks(Verb verb, Pawn pawn) => Cooldown;
    }
    public class RaceProperties { public bool Humanlike = true; }
    public class Pawn : Thing, Verse.AI.IAttackTargetSearcher
    {
        Thing Verse.AI.IAttackTargetSearcher.Thing => this;
        public Verb CurrentEffectiveVerb { get; set; } = new();
        public LocalTargetInfo LastAttackedTarget { get; set; }
        public int LastAttackTargetTick { get; set; }
        public bool Drafted;
        public RimWorld.Pawn_DraftController drafter = new();
        public Pawn_StanceTracker stances = new();
        public Pawn_RotationTracker rotationTracker = new();
        public int AttackStarts;
        public bool TryStartAttack(LocalTargetInfo target)
        { LastAttackedTarget = target; AttackStarts++; return true; }
        public bool Dead;
        public bool Downed;
        public bool InMentalState;
        public bool WorldPawn;
        public bool IsPrisonerOfColony, IsSlaveOfColony;
        public bool Reachable = true, Touching = true, HasApparelParts = true;
        public bool CanReach(Pawn target, Verse.AI.PathEndMode mode, Danger danger) => Reachable;
        public bool CanReach(Thing target, Verse.AI.PathEndMode mode, Danger danger) => Reachable;
        public readonly HashSet<IntVec3> UnreachableCells = new();
        public bool CanReach(IntVec3 target, Verse.AI.PathEndMode mode, Danger danger) => Reachable && !UnreachableCells.Contains(target);
        public bool Reservable = true;
        public bool CanReserve(Thing target, int maxPawns = 1, int stackCount = -1, object layer = null, bool forced = false) => Reservable;
        public bool CanReachImmediate(Thing target, Verse.AI.PathEndMode mode) => Touching;
        public bool Reserve(LocalTargetInfo target, Verse.AI.Job job, int maxPawns = 1, int stackCount = -1,
            object layer = null, bool errorOnFailed = false)
        {
            Map.reservationManager.Reservations.Add((target.Thing, this, job));
            return true;
        }
        public readonly List<ThingComp> AllComps = new();
        public RimWorld.Planet.Caravan Caravan;
        public RimWorld.Pawn_ApparelTracker apparel;
        public Pawn_EquipmentTracker equipment = new();
        public RimWorld.Pawn_OutfitTracker outfits = new();
        public Pawn_InventoryTracker inventory = new();
        public Pawn_CarryTracker carryTracker = new();
        public Pawn() { apparel = new(this); inventory.pawn = this; carryTracker.pawn = this; }
        public Pawn CarriedBy => (holdingOwner?.Owner as Pawn_CarryTracker)?.pawn;
        public int Teleports;
        public void Notify_Teleported(bool endCurrentJob, bool resetTweenedPos) { Teleports++; }
        public Verse.AI.Pawn_JobTracker jobs = new();
        public Verse.AI.Job CurJob => jobs?.curJob;
        public JobDef CurJobDef => CurJob?.def;
        public Verse.AI.Pawn_MindState mindState = new();
        public PawnPathFollower pather = new();
        public RaceProperties RaceProps = new();
        public Pawn_HealthTracker health = new();
        public RimWorld.Pawn_NeedsTracker needs = new();
        public readonly List<DamageInfo> DamageEvents = new();
        public Action<DamageInfo> OnDamage;
        public void TakeDamage(DamageInfo damage) { DamageEvents.Add(damage); OnDamage?.Invoke(damage); }
    }

    public class HediffDef { public string defName; }
    public class Hediff
    {
        public HediffDef def;
        public Pawn pawn;
        public float Severity;
        public float BleedRate;
        public bool Bleeding => BleedRate > 0f;
        public bool ShouldRemove;
        public int TickCount, IntervalCount, PostTickCount, PostIntervalCount;
        public Action OnPostTick;
        public void Tick() => TickCount++;
        public void PostTick() { PostTickCount++; OnPostTick?.Invoke(); }
        public void TickInterval(int delta) => IntervalCount += delta;
        public void PostTickInterval(int delta) => PostIntervalCount += delta;
    }
    public class HediffSet
    {
        public List<Hediff> hediffs = new();
        public float BleedRateTotal;
        public List<BodyPartRecord> Parts = new();
        public readonly HashSet<BodyPartRecord> Missing = new();
        public IEnumerable<BodyPartRecord> GetNotMissingParts() => Parts.Where(part => !Missing.Contains(part));
        public bool PartIsMissing(BodyPartRecord part) => Missing.Contains(part);
        public Hediff GetFirstHediffOfDef(HediffDef def) => hediffs.FirstOrDefault(h => h.def == def);
        public bool HasHediff(HediffDef def) => GetFirstHediffOfDef(def) != null;
    }
    public class Pawn_HealthTracker
    {
        public HediffSet hediffSet = new();
        public int RemovalCount;
        public void AddHediff(Hediff hediff) { hediffSet.hediffs.Add(hediff); }
        public Hediff AddHediff(HediffDef def)
        { Hediff hediff = new() { def = def }; AddHediff(hediff); return hediff; }
        public void RemoveHediff(Hediff hediff) { hediffSet.hediffs.Remove(hediff); RemovalCount++; }
        public void HealthTick() { }
        public void HealthTickInterval(int delta) { }
    }
    public class TickManager { public int TicksGame; }
    public static class Find
    {
        public static TickManager TickManager = new();
        public static RimWorld.Planet.WorldPawns WorldPawns = new();
        public static Map CurrentMap;
        public static Selector Selector;
        public static WindowStack WindowStack = new();
        public static Targeter Targeter = new();
    }
}

namespace Verse.AI
{
    public interface IAttackTarget
    {
        Verse.Thing Thing { get; }
        bool ThreatDisabled(IAttackTargetSearcher disabledFor) => false;
    }
    public static partial class AttackTargetFinder { public static bool IsAutoTargetable(IAttackTarget target) => !target.Thing.Dormant; }
}

namespace Rucksacks
{
    public static class RucksackDefOf
    {
        public static Verse.HediffDef Rucksack_CryoStasis = new();
        public static Verse.JobDef Rucksack_CryoFreezeTarget = new();
        public static Verse.HediffDef Rucksack_CarryingPassenger = new();
        public static Verse.ThingDef Rucksack_DeployedDecoy = new();
        public static Verse.JobDef Rucksack_ArmBreachingCharge = new();
        public static Verse.JobDef Rucksack_DeployBreachingCharge = new();
        public static Verse.JobDef Rucksack_DeployDecoy = new();
        public static Verse.JobDef Rucksack_DeployDrone = new();
        public static Verse.JobDef Rucksack_PackKamikazeDrone = new();
        public static Verse.JobDef Rucksack_PackPortableShield = new();
        public static Verse.JobDef Rucksack_DeployShield = new();
        public static Verse.JobDef Rucksack_ReloadTriageRucksack = new();
        public static Verse.JobDef Rucksack_ReloadMendingRucksack = new();
        public static Verse.JobDef Rucksack_ReloadDroneRucksack = new();
        public static Verse.JobDef Rucksack_StrapPawn = new();
        public static Verse.JobDef Rucksack_PassengerCarried = new();
    }
    public class Thing_AutoTurretRucksackMount : Verse.Thing { public object OwnerComp; }
    public class CompProperties_AutoTurretRucksack
    { public int lockOnTicks = 60; public int ammoReloadIntervalTicks = 60; public int targetScanIntervalTicks = 30; }
    public enum MendingResourceKind { None, Steel, Fabric }
    public class CompMendingRucksack : Verse.ThingComp
    {
        public class Properties { public int reloadTicks = 120; }
        public Properties Props = new();
        public int Charges;
        public Verse.ThingFilter ReloadFilter = new();
        public bool CanReloadFrom(Verse.Thing resource, out string reason, bool automatic = false)
        { reason = null; return resource != null && !resource.Destroyed && resource.stackCount > 0 && ReloadFilter.Allows(resource); }
        public static Verse.Thing FindResourceInInventory(Verse.Pawn pawn, MendingResourceKind kind, CompMendingRucksack comp, bool automatic) =>
            pawn.inventory.innerContainer.FirstOrDefault(thing => ResourceKindFor(thing.def) == kind && comp.ReloadFilter.Allows(thing));
        public bool CanReload => Charges < 10;
        public int ResourceCountNeeded(Verse.Thing resource) => Math.Max(1, Math.Min(10 - Charges, resource.stackCount));
        public int ReloadFromResource(Verse.Thing resource, int count)
        {
            int consumed = Math.Min(count, Math.Min(resource.stackCount, 10 - Charges));
            if (consumed <= 0) return 0;
            resource.SplitOff(consumed).Destroy();
            Charges += consumed;
            return consumed;
        }
        public static MendingResourceKind ResourceKindFor(Verse.ThingDef def) => def.defName == "Steel"
            ? MendingResourceKind.Steel : def.defName == "Cloth" ? MendingResourceKind.Fabric : MendingResourceKind.None;
    }
    public static partial class RucksackUtility
    {
        public static bool IsInPawnInventory(Verse.Pawn pawn, Verse.Thing thing) => thing?.holdingOwner != null
            ? pawn?.inventory?.innerContainer?.Contains(thing) == true : thing?.InInventory == true;
    }
    public static class RucksackDebug
    {
        public static void Trace(string message) { }
        public static string PawnSummary(Verse.Pawn pawn) => "pawn";
        public static string JobSummary(Verse.AI.Job job) => "job";
        public static string TargetSummary(Verse.LocalTargetInfo target) => "target";
        public static void TraceThrottled(string key, string message, int ticks = 0) { }
    }
    public class FakeAmmoComp : Verse.ThingComp
    {
        public bool CanBeFiredNow { get; set; }
        public bool HasAmmo { get; set; } = true;
        public bool UseAmmo { get; set; } = true;
        public float ReloadTime { get; set; } = 5f;
        public int Loads;
        public void LoadAmmo(Verse.Thing ammo, bool fromGround) { Loads++; CanBeFiredNow = true; }
    }
    public class FakeCeVerbProperties : Verse.VerbProperties { public bool useEquipmentStatValues = true; }
}
