using RimWorld;
using Verse;

namespace RimWorld
{
    public struct StatRequest { public Thing Thing; }
    public abstract class StatPart
    {
        public float priority;
        public abstract void TransformValue(StatRequest req, ref float val);
        public abstract string ExplanationPart(StatRequest req);
    }
    public class CompBiocodable : ThingComp
    {
        public Pawn CodedPawn;
        public static bool IsBiocoded(Thing thing) => thing.TryGetComp<CompBiocodable>()?.CodedPawn != null;
        public static bool IsBiocodedFor(Thing thing, Pawn pawn) => thing.TryGetComp<CompBiocodable>()?.CodedPawn == pawn;
    }
    public static class GenHostility
    {
        public static bool IsPotentialThreat(Verse.AI.IAttackTarget target) =>
            target.Thing is Verse.AI.IAttackTargetSearcher && !target.ThreatDisabled(null);
    }
}

namespace Verse
{
    public class Building : Thing
    {
        public Building() { def = new ThingDef { passability = Traversability.Impassable }; }
    }
    public struct LocalTargetInfo
    {
        public Pawn Pawn => Thing as Pawn;
        public Thing Thing;
        private IntVec3 cell;
        public IntVec3 Cell => Thing?.Position ?? cell;
        public bool IsValid => Thing != null || cell.IsValid;
        public static LocalTargetInfo Invalid => new();
        public LocalTargetInfo() { cell = IntVec3.Invalid; Thing = null; }
        public LocalTargetInfo(Thing thing) { cell = IntVec3.Invalid; Thing = thing; }
        public static implicit operator LocalTargetInfo(Thing thing) => new() { Thing = thing };
        public static implicit operator LocalTargetInfo(IntVec3 cell) => new() { cell = cell };
    }
    public struct CellRect
    {
        public int minX, minZ, maxX, maxZ;
        public CellRect(int minX, int minZ, int maxX, int maxZ)
        { this.minX = minX; this.minZ = minZ; this.maxX = maxX; this.maxZ = maxZ; }
    }
    public static class GenSight
    {
        public static bool LineOfSightToThing(IntVec3 start, Thing thing, Map map, bool skipFirstCell) => map.ClearSight;
        public static bool LineOfSight(IntVec3 start, IntVec3 end, Map map, bool skipFirstCell) => map.ClearSight;
    }
    public static class ToxicUtility
    {
        public static void DoPawnToxicDamage(Pawn pawn, float extraFactor = 1f) { }
    }
    public static class GasUtility
    {
        public static void PawnGasEffectsTickInterval(Pawn pawn, int delta) { }
    }
}

namespace Verse.AI
{
    public interface IAttackTargetSearcher
    {
        Thing Thing { get; }
        Verb CurrentEffectiveVerb { get; }
        LocalTargetInfo LastAttackedTarget { get; }
        int LastAttackTargetTick { get; }
    }
}

namespace CombatExtended
{
    public class CompInventory : ThingComp
    {
        public int Updates;
        public void UpdateInventory() { Updates++; }
    }
}

namespace Rucksacks
{
    public class CompAutoTurretRucksack : ThingComp
    {
        public ThingWithComps MountedGun;
        public Pawn Wearer;
        public int RecoveryCaptures;
        public void CaptureWeaponRecoveryContext() { RecoveryCaptures++; }
        public bool TryEnsureHostileGeneratedWeapon(Pawn pawn) => false;
    }
    public class CompProperties_KamikazeDrone
    {
        public float impactRadius = 0.45f, explosionRadius = 3.1f;
        public int explosionDamage = 150;
        public float armorPenetration = 0.65f;
        public float moveSpeedPerTick = 0.12f;
        public int shrapnelCount = 24;
        public float shrapnelRadius = 4.5f, shrapnelDamage = 9f, shrapnelArmorPenetration = 0.35f;
    }
}
