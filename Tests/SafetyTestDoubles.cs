using Verse;
using Verse.AI;

namespace RimWorld
{
    public static class JobDefOf
    {
        public static JobDef Goto = new(), Flee = new(), FleeAndCower = new(), FleeAndCowerShort = new();
        public static JobDef AttackStatic = new(), Wait_Combat = new(), UseVerbOnThing = new(), UseVerbOnThingStatic = new(),
            UseVerbOnThingStaticReserve = new(), CastAbilityOnThing = new();
    }
    public static class DutyDefOf
    {
        public static DutyDef ExitMapRandom = new(), ExitMapBest = new(), ExitMapBestAndDefendSelf = new(),
            ExitMapNearDutyTarget = new(), TravelOrLeave = new(), PrisonerEscape = new(), PrisonerEscapeSapper = new(),
            AssaultColony = new();
    }
    public static class HediffDefOf { public static HediffDef Hypothermia = new(); }
    public static class DamageDefOf
    {
        public static DamageDef Frostbite = new(), Cut = new(), Bomb = new(), Bullet = new() { isRanged = true };
    }
}

namespace Verse
{
    public class JobDef { public string defName; public Type driverClass; }
    public class MapPawns { public List<Pawn> AllPawnsSpawned = new(); }
    public class PawnPathFollower { public int Stops; public void StopDead() { Stops++; } }
    public class BodyPartDef { public string defName; }
    public class BodyPartRecord { public BodyPartDef def; public BodyPartRecord parent; }
    public class DamageDef { public string defName; public bool isRanged; }
    public struct DamageInfo
    {
        public DamageDef Def;
        public float Amount;
        public BodyPartRecord HitPart;
        public float Angle;
        public float ArmorPenetration;
        public Thing Instigator, intendedTargetInt;
        public ThingDef Weapon;
        public DamageInfo(DamageDef def, float amount, float armorPenetration, float angle, Thing instigator, BodyPartRecord hitPart = null)
        { Def = def; Amount = amount; HitPart = hitPart; Angle = angle; Instigator = instigator; ArmorPenetration = armorPenetration; }
        public DamageInfo(DamageInfo other) { this = other; }
        public void SetAmount(float amount) { Amount = amount; }
        public void SetHitPart(BodyPartRecord part) { HitPart = part; }
    }
    public static class HediffMaker
    {
        public static Hediff MakeHediff(HediffDef def, Pawn pawn) => new() { def = def, pawn = pawn };
    }
    public static class Rand
    {
        public static int Range(int min, int max) => min;
        public static float Range(float min, float max) => (min + max) / 2f;
        public static int RangeInclusive(int min, int max) => max;
    }
    public static class GenPlace
    {
        public static int Attempts;
        public static bool Reject;
        public static bool TryPlaceThing(Thing thing, IntVec3 cell, Map map, ThingPlaceMode mode)
        {
            Attempts++;
            if (Reject) return false;
            GenSpawn.Spawn(thing, cell, map);
            return true;
        }
    }
}

namespace Verse.AI
{
    public class DutyDef { }
    public class PawnDuty { public DutyDef def; }
    public class Pawn_MindState { public PawnDuty duty; }
    public enum JobTag { Misc }
    public enum JobCondition { InterruptForced, Incompletable }
    public enum LocomotionUrgency { Sprint }
    public class Pawn_JobTracker
    {
        public Job curJob;
        public int Orders, Starts;
        public int Stops, Overrides;
        public void StopAll(bool ifLayingKeepLaying) { curJob = null; Stops++; }
        public void EndCurrentJob(JobCondition condition) { curJob = null; }
        public void CheckForJobOverride() { Overrides++; }
        public bool TryTakeOrderedJob(Job job, JobTag tag) { curJob = job; Orders++; return true; }
        public void StartJob(Job job, JobCondition condition, bool resumeCurJobAfterwards, JobTag tag)
        { curJob = job; Starts++; }
    }
    public static class JobMaker
    {
        public static Job MakeJob(JobDef def, LocalTargetInfo targetA, LocalTargetInfo targetB = default) =>
            new() { def = def, targetA = targetA, targetB = targetB };
    }
}

namespace Rucksacks
{
    public class CompBreachingCharge : CompPackedRucksack
    {
        public class Properties
        {
            public ThingDef packedThingDef = new();
            public float evacuationRadius = 5f;
            public int packTicks = 180, armTicks = 60;
        }
        public Properties Props = new();
        public Thing TargetStructure;
        public void StoreTargetStructure(Thing target, IntVec3 from) => TargetStructure = target;
        public bool IsArmed;
        public int Arms;
        public bool Arm(Pawn pawn)
        {
            if (!CanArm(pawn, out _)) return false;
            Arms++;
            IsArmed = true;
            return true;
        }
        public virtual bool CanArm(Pawn pawn, out string reason) { reason = null; return true; }
        public virtual bool CanPack(Pawn pawn, out string reason) { reason = null; return true; }
    }
    public class CompBreachingRucksack : ThingComp
    {
        public ThingDef DeployedThingDef = new();
        public class Properties { public int deployTicks = 180; }
        public Properties Props = new();
        public int Deployments;
    }
    public class CryoWakeProperties
    {
        public float wakeHypothermiaSeverity = 0.4f, wakeRestLevel = 0f;
        public int wakeFrostbiteCountMin = 3, wakeFrostbiteCountMax = 5, wakeFrostbiteDamageMin = 2, wakeFrostbiteDamageMax = 8;
    }
    public static partial class RucksackUtility
    {
        public static readonly HashSet<Pawn> WakeDamagePawns = new();
        public static void BeginCryoWakeDamage(Pawn pawn) { WakeDamagePawns.Add(pawn); }
        public static void EndCryoWakeDamage(Pawn pawn) { WakeDamagePawns.Remove(pawn); }
    }
}
