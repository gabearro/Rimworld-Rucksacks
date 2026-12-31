using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }
}

namespace RimWorld
{
    public class Building_Door : Building { public bool Open; }
}

namespace Verse
{
    public struct Rot4
    {
        public int Value;
        public bool IsValid => Value >= 0 && Value < 4;
        public Rot4(int value) { Value = value; }
        public Rot4 Opposite => new((Value + 2) % 4);
        public Vector2 AsVector2 => Value switch
        { 0 => new(0, 1), 1 => new(1, 0), 2 => new(0, -1), _ => new(-1, 0) };
        public static bool operator ==(Rot4 a, Rot4 b) => a.Value == b.Value;
        public static bool operator !=(Rot4 a, Rot4 b) => !(a == b);
        public override bool Equals(object other) => other is Rot4 value && this == value;
        public override int GetHashCode() => Value;
    }
    public static class Vector3Utility
    {
        public static Vector3 FromAngleFlat(float angle) => new(MathF.Sin(angle * Mathf.Deg2Rad), 0, MathF.Cos(angle * Mathf.Deg2Rad));
        public static Vector3 Yto0(this Vector3 vector) => new(vector.x, 0, vector.z);
        public static float AngleFlat(this Vector3 vector) => (MathF.Atan2(vector.x, vector.z) / Mathf.Deg2Rad + 360f) % 360f;
    }
    public enum TraverseMode { PassDoors, NoPassClosedDoors }
    public enum Danger { Deadly }
    public struct TraverseParms
    {
        public TraverseMode mode;
        public static TraverseParms For(TraverseMode mode, Danger danger) => new() { mode = mode };
    }
}

namespace Verse.AI
{
    public enum PathEndMode { Touch, OnCell }
    public class PawnPath
    {
        public bool Found = true;
        public readonly Queue<IntVec3> Nodes = new();
        public bool Finished => Nodes.Count == 0;
        public int NodesLeftCount => Nodes.Count;
        public int Releases;
        public IntVec3 ConsumeNextNode()
        {
            // Like PawnPath.Peek(1), advance from the current cell to the next.
            if (Nodes.Count < 2) throw new ArgumentOutOfRangeException(nameof(Nodes));
            Nodes.Dequeue();
            return Nodes.Peek();
        }
        public void ReleaseToPool() { Releases++; }
    }
    public class Reachability
    {
        public bool Allowed = true;
        public TraverseMode LastMode;
        public bool CanReach(IntVec3 from, LocalTargetInfo target, PathEndMode end, TraverseParms parms)
        { LastMode = parms.mode; return Allowed; }
    }
    public class PathFinder
    {
        public int Finds;
        public PawnPath Next = new();
        public PawnPath FindPathNow(IntVec3 from, LocalTargetInfo target, TraverseParms parms, PathEndMode peMode)
        { Finds++; return Next; }
    }
}

namespace Rucksacks
{
    public class MedicalCarryProperties
    {
        public float passengerInterceptRearArc = 130f, passengerInterceptDamageFactor = 0.8f, passengerInterceptCarrierDamageFactor = 0.2f;
    }
    public class CompPortableShieldRucksack : ThingComp
    {
        public class Properties
        {
            public float backShotDamageFactor = 0.45f, backShotMitigationRearArc = 130f;
            public ThingDef deployedThingDef;
            public int deployTicks = 180;
        }
        public Properties Props = new();
        public int Deployments;
    }
    public class CompTriageRucksack : ThingComp
    {
        public class Properties
        {
            public int maxCharges = 6, chargesPerMedicine = 2, scanIntervalTicks = 60;
            public float scanRadius = 10f;
            public HediffDef stabilizedHediffDef = new();
        }
        public Properties Props = new();
        public int Charges = 6;
        public ThingFilter ReloadFilter = new();
        public static Thing FindMedicineInInventory(Pawn pawn) => pawn.inventory.innerContainer.FirstOrDefault(thing => thing.def?.IsMedicine == true);
        public bool CanReload => Charges < Props.maxCharges;
        public bool NeedsAutoReload => CanReload && Props.maxCharges - Charges >= Math.Max(1, Props.chargesPerMedicine);
        public bool ReloadFromMedicine(Thing medicine)
        {
            if (!CanReload || medicine.Destroyed || medicine.stackCount <= 0) return false;
            medicine.SplitOff(1).Destroy();
            Charges = Math.Min(Props.maxCharges, Charges + Math.Max(1, Props.chargesPerMedicine));
            return true;
        }
    }
    public static partial class RucksackUtility
    {
        public static CompPortableShieldRucksack ShieldComp;
        public static CompTriageRucksack TriageComp;
        public static Thing TriageMedicine;
        public static Func<CompTriageRucksack, Thing, bool, int> MedicineCount;
        public static CompPortableShieldRucksack GetPortableShieldComp(Pawn pawn) => ShieldComp;
        public static CompTriageRucksack GetTriageRucksackComp(Pawn pawn) => TriageComp;
        public static bool TryFindTriageReloadMedicine(Pawn pawn, CompTriageRucksack comp, out Thing medicine, out string reason, bool forced = false)
        { medicine = TriageMedicine; reason = null; return comp?.CanReload == true && medicine != null; }
        public static bool CanReloadTriageRucksackFrom(Pawn pawn, Thing medicine, out string reason, bool forced = false)
        { reason = null; return ReloadSupplyAllowed && TriageComp?.CanReload == true && medicine != null && !medicine.Destroyed; }
        public static Job MakeReloadTriageRucksackJob(Pawn pawn, CompTriageRucksack comp, Thing medicine, bool forced = false) =>
            new() { targetA = medicine, targetB = comp.parent, ignoreForbidden = forced, count = MedicineCount(comp, medicine, !forced) };
        public static bool TryMakeReloadTriageRucksackJob(Pawn pawn, Thing medicine, out Job job, out string reason, bool forced = false)
        { job = MakeReloadTriageRucksackJob(pawn, TriageComp, medicine, forced); reason = null; return CanReloadTriageRucksackFrom(pawn, medicine, out reason, forced); }
        public static int TriageMedicineCountNeeded(CompTriageRucksack comp, Thing medicine, bool automatic = false) => MedicineCount(comp, medicine, automatic);
    }
}
