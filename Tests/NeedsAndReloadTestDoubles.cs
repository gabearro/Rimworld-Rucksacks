using Verse;
using Verse.AI;

namespace RimWorld
{
    public class Need_Rest
    {
        public float CurLevelPercentage = 1f;
    }

    public class Pawn_NeedsTracker
    {
        public Need_Rest rest = new();
        public int Intervals;
        public Action OnInterval;
        public void NeedsTrackerTickInterval(int delta) { Intervals++; OnInterval?.Invoke(); }
    }
}

namespace Verse.AI
{
    public class ReservationManager
    {
        public readonly List<(Thing Supply, Pawn Pawn, Job Job)> Reservations = new();
        public bool ReservedBy(LocalTargetInfo target, Pawn pawn, Job job = null) => Reservations.Any(
            reservation => reservation.Supply == target.Thing && reservation.Pawn == pawn &&
                (job == null || reservation.Job == job));
    }

    public enum TargetIndex { None, A, B, C }

    public abstract class JobDriver
    {
        public Pawn pawn;
        public Job job = new();
        public Thing TargetThingA => job.targetA.Thing;
        public Thing TargetThingB => job.targetB.Thing;
        public Pawn TargetPawnA => job.targetA.Pawn;
        public IntVec3 TargetLocA => job.targetA.Cell;
        public Map Map => pawn.Map;
        public LocalTargetInfo TargetA => job.targetA;
        public readonly List<Func<bool>> FailConditions = new();
        public int Failures;
        public abstract bool TryMakePreToilReservations(bool errorOnFailed);
        protected abstract IEnumerable<Toil> MakeNewToils();
        public List<Toil> BuildToils() => MakeNewToils().ToList();
        protected void EndJobWith(JobCondition condition) { Failures++; }
    }

    public class Toil
    {
        public string Kind;
        public int WaitTicks;
        public Action initAction, tickAction;
        public ToilCompleteMode defaultCompleteMode;
        public readonly List<Func<bool>> FailConditions = new();
    }

    public static class ToilExtensions
    {
        public static void FailOn(this JobDriver driver, Func<bool> condition) => driver.FailConditions.Add(condition);
        public static void FailOnDespawnedOrNull(this JobDriver driver, TargetIndex index) =>
            driver.FailOn(() => driver.TargetThingA == null || !driver.TargetThingA.Spawned);
        public static Toil FailOn(this Toil toil, Func<bool> condition) { toil.FailConditions.Add(condition); return toil; }
        public static Toil FailOnCannotTouch(this Toil toil, TargetIndex index, PathEndMode mode) => toil;
        public static Toil WithProgressBarToilDelay(this Toil toil, TargetIndex index) => toil;
    }

    public static class Toils_Goto
    {
        public static Toil GotoThing(TargetIndex index, PathEndMode mode) => new() { Kind = "goto" };
        public static Toil GotoCell(TargetIndex index, PathEndMode mode) => new() { Kind = "goto" };
    }

    public enum ToilCompleteMode { Never }
    public static class ToilMaker { public static Toil MakeToil(string name) => new() { Kind = name }; }

    public static class Toils_General
    {
        public static Toil Wait(int ticks, TargetIndex index = TargetIndex.None) => new() { Kind = "wait", WaitTicks = ticks };
        public static Toil Do(Action action) => new() { Kind = "do", initAction = action };
    }
}

namespace Rucksacks
{
    public static partial class RucksackUtility
    {
        public static bool ReloadSupplyAllowed = true;
        public static CompMendingRucksack MendingComp;
        public static CompMendingRucksack GetMendingRucksackComp(Pawn pawn) => MendingComp;
        public static int MendingResourceCountNeeded(CompMendingRucksack comp, Thing resource) => Math.Min(10 - comp.Charges, resource.stackCount);
        public static bool CanReloadMendingRucksackFrom(Pawn pawn, Thing resource, out string reason, bool forced = false)
        { reason = null; return ReloadSupplyAllowed && MendingComp?.CanReload == true && !resource.DestroyedOrNull(); }
        public static bool CanReloadDroneRucksackFrom(Pawn pawn, Thing pod, out string reason, bool forced = false)
        { reason = null; return ReloadSupplyAllowed && DroneComp?.CanReload == true && !pod.DestroyedOrNull(); }
        public static int DroneReloadPodMaxReservations(Thing pod) => Math.Max(1, pod?.stackCount ?? 0);
        public static void ConsumeDroneReloadPod(Thing pod) { pod.SplitOff(1).Destroy(); }
    }
}
