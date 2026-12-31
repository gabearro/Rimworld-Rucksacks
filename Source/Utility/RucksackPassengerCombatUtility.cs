using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public static class RucksackPassengerCombatUtility
    {
        public static void TryAutoAttack(Pawn passenger, Pawn carrier)
        {
            if (passenger == null || !passenger.Spawned || passenger.Destroyed || passenger.Dead || passenger.Downed ||
                passenger.InMentalState || !passenger.Drafted || passenger.drafter?.FireAtWill != true ||
                passenger.IsPrisonerOfColony || passenger.stances?.FullBodyBusy == true ||
                !RucksackUtility.IsPassengerCarriedJobForCarrier(passenger, carrier))
            {
                return;
            }

            CompMedicalCarryRucksack comp = RucksackUtility.GetCarrierCompForPassenger(passenger);
            if (comp == null || comp.Wearer != carrier || comp.PassengerStored || carrier == null ||
                !carrier.Spawned || carrier.Destroyed || carrier.Dead || carrier.Downed || carrier.InMentalState || carrier.Map != passenger.Map)
            {
                return;
            }

            Verb verb = passenger.CurrentEffectiveVerb;
            if (verb?.verbProps == null || verb.verbProps.IsMeleeAttack || verb.verbProps.onlyManualCast ||
                verb.Bursting || !verb.Available())
            {
                return;
            }

            TargetScanFlags flags = TargetScanFlags.NeedLOSToAll | TargetScanFlags.NeedThreat | TargetScanFlags.NeedAutoTargetable;
            if (verb.IsIncendiary_Ranged())
            {
                flags |= TargetScanFlags.NeedNonBurning;
            }
            IAttackTarget target = AttackTargetFinder.BestShootTargetFromCurrentPosition(passenger, flags,
                thing => !thing.Destroyed && thing.Spawned && thing.Map == passenger.Map && thing.HostileTo(passenger) &&
                    (!(thing is Pawn pawn) || (!pawn.Dead && !pawn.Downed)));
            if (target != null)
            {
                passenger.TryStartAttack(target.Thing);
            }
        }
    }
}
