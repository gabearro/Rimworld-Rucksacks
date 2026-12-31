using RimWorld;
using Verse;
using Verse.AI;

namespace RimWorld
{
    public class Pawn_DraftController { public bool FireAtWill = true; }
}

namespace RimWorld.Planet
{
    public class Caravan_NeedsTracker
    {
        public int FoodConsumed, DrugsConsumed, HemogenConsumed, NeedsUpdates;
        public void TrySatisfyPawnNeeds(Pawn pawn, int delta)
        {
            if (!Rucksacks.Caravan_NeedsTracker_TrySatisfyPawnNeeds_CryoPatch.Prefix(pawn)) return;
            NeedsUpdates++;
            FoodConsumed++;
            DrugsConsumed++;
            HemogenConsumed++;
        }
    }
}

namespace Verse
{
    public class Pawn_StanceTracker { public bool FullBodyBusy; }
    public class Pawn_RotationTracker { public void FaceCell(IntVec3 cell) { } }
}

namespace Verse.AI
{
    [Flags]
    public enum TargetScanFlags
    {
        NeedLOSToAll = 3, NeedThreat = 32, NeedAutoTargetable = 256, NeedNonBurning = 16
    }

    public static partial class AttackTargetFinder
    {
        public static int Scans;
        public static TargetScanFlags LastFlags;
        public static readonly List<IAttackTarget> Candidates = new();
        public static IAttackTarget BestShootTargetFromCurrentPosition(IAttackTargetSearcher searcher,
            TargetScanFlags flags, Predicate<Thing> validator = null)
        {
            Scans++;
            LastFlags = flags;
            return Candidates.FirstOrDefault(target => validator?.Invoke(target.Thing) != false &&
                IsAutoTargetable(target) && searcher.Thing.Map.ClearSight &&
                target.Thing.Position.DistanceTo(searcher.Thing.Position) <= searcher.CurrentEffectiveVerb.verbProps.range);
        }
    }
}

namespace Rucksacks
{
    public static partial class RucksackUtility
    {
        public static bool DeploymentAllowed = true;
        public static bool IsPassengerCarriedJobForCarrier(Pawn passenger, Pawn carrier) =>
            passenger?.CurJobDef == RucksackDefOf.Rucksack_PassengerCarried && passenger.CurJob.targetA.Thing == carrier;
        public static CompMedicalCarryRucksack GetCarrierCompForPassenger(Pawn passenger) => MedicalComps.Values
            .Append(MedicalComp).FirstOrDefault(comp => comp?.CarriedPawn == passenger);
        public static bool IsPassengerLockedToCarrier(Pawn carrier, Pawn passenger) =>
            GetCarrierCompForPassenger(passenger)?.Wearer == carrier;
        public static bool CanDeployShieldAt(IntVec3 cell, Map map, ThingDef def, Rot4 rot, out string reason)
        { reason = null; return DeploymentAllowed; }
        public static bool CanDeployDroneAt(IntVec3 cell, Map map, ThingDef def, out string reason)
        { reason = null; return DeploymentAllowed; }
        public static bool CanDeployBreachingChargeAt(Thing structure, IntVec3 cell, Map map, ThingDef def, out string reason)
        { reason = null; return DeploymentAllowed; }
        public static bool CanLaunchDecoyTo(Pawn pawn, CompDecoyRucksack comp, IntVec3 cell, out string reason)
        { reason = null; return DeploymentAllowed; }
        public static void DeployShield(Pawn pawn, CompPortableShieldRucksack comp, IntVec3 cell, Rot4 rot)
        { if (CanUseWornRucksack(pawn, comp)) comp.Deployments++; }
        public static Thing DeployDrone(Pawn pawn, CompDroneRucksack comp, IntVec3 cell)
        {
            if (!CanUseWornRucksack(pawn, comp)) return null;
            comp.Deployments++;
            comp.DronesRemaining--;
            comp.ActiveDrone = new Thing_KamikazeDrone();
            return comp.ActiveDrone;
        }
        public static Thing DeployBreachingCharge(Pawn pawn, CompBreachingRucksack comp, Thing structure, IntVec3 cell)
        {
            if (!CanUseWornRucksack(pawn, comp)) return null;
            comp.Deployments++;
            ThingWithComps charge = new();
            charge.Components[typeof(CompBreachingCharge)] = new CompBreachingCharge { parent = charge };
            return charge;
        }
        public static void LaunchDecoy(Pawn pawn, CompDecoyRucksack comp, IntVec3 cell)
        { if (CanUseWornRucksack(pawn, comp)) comp.Launches++; }
    }
}
