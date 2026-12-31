using RimWorld;
using Verse;

namespace RimWorld
{
    public class PawnFlyer : Thing { }
}

namespace Rucksacks
{
    public class Thing_KamikazeDrone : ThingWithComps
    {
        public bool IsLaunched, CanAttack = true, CanPack = true;
        public int AttackOrders;
        public Thing AttackTarget;
        public bool TryOrderAttackTarget(Thing target, bool showMessages)
        {
            AttackOrders++;
            if (!CanAttack) return false;
            AttackTarget = target;
            IsLaunched = true;
            return true;
        }
        public bool CanPackInto(Pawn pawn, out string reason) { reason = null; return CanPack && pawn.Reachable; }
    }

    public class CompProperties_BreachingCharge
    {
        public ThingDef packedThingDef;
        public int armTicks, packTicks, countdownTicks;
        public float evacuationRadius;
    }

    public static partial class RucksackUtility
    {
        public static bool TryGetActiveCarrierFlyer(Pawn pawn, out PawnFlyer flyer) { flyer = null; return false; }
        public static void MaintainCarrierFlyer(PawnFlyer flyer) { }
        public static void RegisterMountedPassenger(CompMedicalCarryRucksack comp, Pawn pawn) { }
        public static void UnregisterMountedPassenger(CompMedicalCarryRucksack comp, Pawn pawn) { }
    }
}
