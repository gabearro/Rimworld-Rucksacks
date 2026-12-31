using RimWorld;
using Verse;

public class TestHolder : IThingHolder
{
    public ThingOwner contents;
    public TestHolder() { contents = new ThingOwner<Thing>(this); }
    public IThingHolder ParentHolder => null;
    public ThingOwner GetDirectlyHeldThings() => contents;
    public void GetChildHolders(List<IThingHolder> children) { }
}

namespace Verse
{
    public enum DestroyMode { Vanish, KillFinalize }
    public enum ThingPlaceMode { Near }
    public enum WipeMode { Vanish }
    public enum LoadSaveMode { Inactive, PostLoadInit }
    public static class Scribe { public static LoadSaveMode mode; }
    public static class Scribe_Deep
    {
        public static void Look<T>(ref T value, string name, params object[] args) { }
    }
    public interface IThingHolder
    {
        IThingHolder ParentHolder { get; }
        ThingOwner GetDirectlyHeldThings();
        void GetChildHolders(List<IThingHolder> children);
    }
    public class ThingOwner : List<Thing>
    {
        public IThingHolder Owner;
        public bool RejectAdds, RejectDrops;
        public int RejectedTransferAttempts;
        public ThingOwner(IThingHolder owner) { Owner = owner; }
        public bool CanAcceptAnyOf(Thing thing, bool canMergeWithExistingStacks) => !RejectAdds;
        public bool TryAddOrTransfer(Thing thing, bool canMergeWithExistingStacks)
        {
            if (RejectAdds) return false;
            if (RejectedTransferAttempts > 0) { RejectedTransferAttempts--; return false; }
            thing.holdingOwner?.Remove(thing);
            Add(thing);
            thing.holdingOwner = this;
            return true;
        }
        public new bool Remove(Thing thing)
        {
            if (!base.Remove(thing)) return false;
            thing.holdingOwner = null;
            if (thing is Apparel apparel && apparel.Tracker == Owner)
            {
                apparel.Tracker.pawn.outfits?.forcedHandler?.SetForced(apparel, false);
                apparel.Tracker = null;
            }
            return true;
        }
        public bool TryDrop(Thing thing, IntVec3 cell, Map map, ThingPlaceMode mode, out Thing dropped)
        {
            dropped = null;
            if (RejectDrops || !Contains(thing)) return false;
            Remove(thing);
            if (!GenPlace.TryPlaceThing(thing, cell, map, mode))
            {
                TryAddOrTransfer(thing, false);
                return false;
            }
            dropped = thing;
            return true;
        }
        public void ClearAndDestroyContents()
        {
            foreach (Thing thing in this.ToArray()) { Remove(thing); thing.Destroy(); }
        }
        public bool TryAdd(Thing thing) => TryAddOrTransfer(thing, false);
    }
    public class ThingOwner<T> : ThingOwner where T : Thing
    {
        public ThingOwner(IThingHolder owner) : base(owner) { }
        public new T this[int index] => (T)base[index];
    }
    public static class ThingOwnerUtility
    {
        public static void AppendThingHoldersFromThings(List<IThingHolder> children, ThingOwner owner) { }
    }
    public class Pawn_CarryTracker : TestHolder
    {
        public Pawn pawn;
        public ThingOwner innerContainer => contents;
        public Thing CarriedThing => contents.FirstOrDefault();
        public bool TryDropCarriedThing(IntVec3 cell, ThingPlaceMode mode, out Thing thing)
        { thing = CarriedThing; return thing != null && innerContainer.TryDrop(thing, cell, pawn.Map, mode, out thing); }
    }
    public class Pawn_InventoryTracker : TestHolder { public Pawn pawn; public ThingOwner innerContainer => contents; }
    public static class ThingMaker
    {
        public static Thing MakeThing(ThingDef def)
        {
            Thing thing = def.Factory?.Invoke() ?? new Apparel();
            thing.def = def;
            thing.Spawned = false;
            thing.Map = null;
            return thing;
        }
    }
    public static class GenSpawn
    {
        public static readonly List<Thing> SpawnedThings = new();
        public static Thing Spawn(Thing thing, IntVec3 cell, Map map, WipeMode mode = WipeMode.Vanish)
        {
            thing.Map = map;
            thing.Position = cell;
            thing.Spawned = true;
            SpawnedThings.Add(thing);
            return thing;
        }
        public static Thing Spawn(Thing thing, IntVec3 cell, Map map, Rot4 rotation, WipeMode mode)
        { thing.Rotation = rotation; return Spawn(thing, cell, map, mode); }
    }
    public static class GenRadial
    {
        public static Func<IntVec3, float, bool, IEnumerable<IntVec3>> Cells = (center, radius, useCenter) => new[] { center };
        public static IEnumerable<IntVec3> RadialCellsAround(IntVec3 center, float radius, bool useCenter) => Cells(center, radius, useCenter);
        public static IEnumerable<Thing> RadialDistinctThingsAround(IntVec3 center, Map map, float radius, bool useCenter) =>
            map.mapPawns.AllPawnsSpawned.Where(pawn => pawn.Position.DistanceTo(center) <= radius);
    }
    public static class FleckMaker
    {
        public static void ThrowDustPuff(UnityEngine.Vector3 position, Map map, float size) { }
    }
    public static class Messages
    {
        public static int PositiveMessages;
        public static void Message(string text, object type, bool historical) { }
        public static void Message(string text, Thing target, object type, bool historical) { }
        public static void Message(string text, Thing target, object type)
        { if (type == MessageTypeDefOf.PositiveEvent) PositiveMessages++; }
        public static void Message(string text, LookTargets targets, object type) { }
    }
}

namespace RimWorld
{
    public static class MessageTypeDefOf { public static object RejectInput = new(), NeutralEvent = new(), PositiveEvent = new(); }
}

namespace RimWorld.Planet
{
    public partial class Caravan : TestHolder { }
    public enum PawnDiscardDecideMode { KeepForever }
    public class WorldPawns
    {
        public void PassToWorld(Pawn pawn, PawnDiscardDecideMode mode) { pawn.WorldPawn = true; }
    }
    public static class CaravanUtility
    {
        public static Caravan GetCaravan(this Pawn pawn) => pawn.Caravan;
        public static bool IsWorldPawn(this Pawn pawn) => pawn.WorldPawn;
    }
}

namespace Verse.AI
{
    public class Job
    {
        public bool canUseRangedWeapon;
        public Verse.JobDef def;
        public Verse.LocalTargetInfo targetA, targetB, targetC;
        public Rot4 overrideFacing;
        public int expiryInterval;
        public int count;
        public bool exitMapOnArrival, checkOverrideOnExpire, playerForced, ignoreForbidden;
        public LocomotionUrgency locomotionUrgency;
    }
}

namespace Rucksacks
{
    public class PackedRucksackFixture : CompPackedRucksack { }
    public class CompMedicalCarryRucksack
    {
        public Pawn Wearer, CarriedPawn;
        public bool HasPassenger => CarriedPawn != null;
        public MedicalCarryProperties Props = new();
        public bool PassengerStored;
        public int CaravanJoins;
        public Func<bool> PrepareStorage;
        public Func<string, bool> StashPassenger;
        public int Releases, Unstashes;
        public bool TryPreparePassengerStorage() => PrepareStorage?.Invoke() ?? true;
        public bool TryStashPassengerForCarrierContainer(string reason) => StashPassenger?.Invoke(reason) ?? false;
        public bool TryStashPassengerForCarrierDespawn(DestroyMode mode) => mode == DestroyMode.Vanish && TryStashPassengerForCarrierContainer("despawn");
        public void ReleasePassenger(Pawn carrier, bool forced = false) { Releases++; CarriedPawn = null; }
        public void UnstashPassengerAtCarrier() { Unstashes++; }
        public void Notify_PassengerJoinedCaravan()
        {
            CaravanJoins++;
            PassengerStored = false;
            CarriedPawn = null;
            RemoveCarrierHediff(Wearer);
        }
        public static void RemoveCarrierHediff(Pawn pawn)
        {
            var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(RucksackDefOf.Rucksack_CarryingPassenger);
            if (hediff != null) pawn.health.RemoveHediff(hediff);
        }
    }
    public class CompDecoyRucksack : ThingComp
    {
        public class Properties { public ThingDef decoyThingDef; public int lifetimeTicks = 1800, deployTicks = 120; }
        public Properties Props = new();
        public Thing Active;
        public int Launches;
        public bool CanDeploy(out string reason) { reason = null; return true; }
        public void NotifyDecoyGone(Thing thing) { if (Active == thing) Active = null; }
        public void NotifyDecoyDeployed(Thing thing) { Active = thing; }
    }
    public class Thing_RucksackDecoy : Thing
    {
        public int Lifetime;
        public void InitializeDeployed(Pawn launcher, CompDecoyRucksack comp, int? lifetimeTicks = null)
        {
            Lifetime = lifetimeTicks ?? 1800;
            comp?.NotifyDecoyDeployed(this);
        }
    }
    public class CompDroneRucksack : ThingComp
    {
        public class Properties { public ThingDef reloadThingDef = new(), droneThingDef = new(); public int reloadTicks = 180, deployTicks = 180; }
        public Properties Props = new();
        public int DronesRemaining;
        public int Deployments;
        public Thing ActiveDrone;
        public bool HasActiveDrone => !ActiveDrone.DestroyedOrNull();
        public bool CanAcceptPackedDrone => DronesRemaining < 3;
        public bool CanReload => DronesRemaining < 3 && ActiveDrone.DestroyedOrNull();
        public bool CanDeploy(out string reason) { reason = null; return DronesRemaining > 0 && ActiveDrone.DestroyedOrNull(); }
        public bool TryAddDrone()
        {
            if (DronesRemaining >= 3) return false;
            DronesRemaining++;
            return true;
        }
        public void NotifyDroneGone(Thing drone) { if (ActiveDrone == drone) ActiveDrone = null; }
        public void ReloadToFull() { DronesRemaining = 3; }
    }
    public static partial class RucksackUtility
    {
        public static CompMedicalCarryRucksack MedicalComp;
        public static readonly Dictionary<Pawn, CompMedicalCarryRucksack> MedicalComps = new();
        public static CompDroneRucksack DroneComp;
        public static Thing InventoryPod;
        public static bool CanReload = true, CanLand = true;
        public static int WakeCount;
        public static CompMedicalCarryRucksack GetMedicalCarryComp(Pawn pawn) => pawn != null && MedicalComps.TryGetValue(pawn, out var comp)
            ? comp : MedicalComp?.Wearer == pawn ? MedicalComp : null;
        public static IntVec3 FindReleaseCell(Pawn pawn) => pawn.Position;
        public static void ReleasePassengerCarriedJob(Pawn pawn) { }
        public static void WakeReleasedPassenger(Pawn pawn) { WakeCount++; }
        public static bool CanDeployDecoyAt(IntVec3 cell, Map map, ThingDef def, out string reason)
        { reason = null; return CanLand; }
        public static CompDroneRucksack GetDroneRucksackComp(Pawn pawn) => DroneComp;
        public static Thing FindInventoryDroneReloadPod(Pawn pawn, ThingDef def) => InventoryPod;
        public static bool TryMakeReloadDroneRucksackJob(Pawn pawn, Thing pod, out Verse.AI.Job job, out string reason)
        { job = CanReload ? new Verse.AI.Job { targetA = pod } : null; reason = null; return CanReload; }
    }
}
