using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public static class RucksackDamageUtility
    {
        private static bool redirectingDamage;

        public static bool TryRedirectDamageToPassenger(Pawn carrier, ref DamageInfo dinfo, out bool absorbedCarrierDamage)
        {
            absorbedCarrierDamage = false;
            if (redirectingDamage || !IsRangedIncomingDamage(dinfo))
            {
                return false;
            }

            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(carrier);
            if (comp?.HasPassenger != true || comp.CarriedPawn == null || !comp.CarriedPawn.Spawned || comp.CarriedPawn.Map != carrier.Map)
            {
                return false;
            }

            if (!IsIncomingFromRear(carrier, dinfo, comp.Props.passengerInterceptRearArc))
            {
                return false;
            }

            float originalAmount = dinfo.Amount;
            float passengerDamageFactor = Mathf.Clamp01(comp.Props.passengerInterceptDamageFactor);
            float carrierDamageFactor = Mathf.Clamp01(comp.Props.passengerInterceptCarrierDamageFactor);
            float passengerAmount = Mathf.Max(0f, originalAmount * passengerDamageFactor);
            float carrierAmount = Mathf.Max(0f, originalAmount * carrierDamageFactor);

            if (passengerAmount > 0f)
            {
                DamageInfo passengerDamage = new DamageInfo(dinfo);
                passengerDamage.intendedTargetInt = comp.CarriedPawn;
                passengerDamage.SetHitPart(null);
                passengerDamage.SetAmount(passengerAmount);

                redirectingDamage = true;
                try
                {
                    comp.CarriedPawn.TakeDamage(passengerDamage);
                }
                finally
                {
                    redirectingDamage = false;
                }
            }

            RucksackDebug.TraceThrottled("damage.passenger-intercept." + (carrier?.ThingID ?? "null"),
                "Rear ranged damage intercepted by strapped passenger carrier=" + RucksackDebug.PawnSummary(carrier) +
                " passenger=" + RucksackDebug.PawnSummary(comp.CarriedPawn) +
                " original=" + originalAmount.ToString("0.##") +
                " passenger=" + passengerAmount.ToString("0.##") +
                " carrier=" + carrierAmount.ToString("0.##"));

            if (carrierAmount <= 0f)
            {
                absorbedCarrierDamage = true;
                return true;
            }

            dinfo.SetAmount(carrierAmount);
            return true;
        }

        public static void TryMitigateBackShield(Pawn pawn, ref DamageInfo dinfo)
        {
            if (!IsRangedIncomingDamage(dinfo))
            {
                return;
            }

            CompPortableShieldRucksack comp = RucksackUtility.GetPortableShieldComp(pawn);
            if (comp == null || !IsIncomingFromRear(pawn, dinfo, comp.Props.backShotMitigationRearArc))
            {
                return;
            }

            float damageFactor = Mathf.Clamp01(comp.Props.backShotDamageFactor);
            float originalAmount = dinfo.Amount;
            float mitigatedAmount = Mathf.Max(0f, originalAmount * damageFactor);
            dinfo.SetAmount(mitigatedAmount);

            RucksackDebug.TraceThrottled("damage.backshield." + (pawn?.ThingID ?? "null"),
                "Rear ranged damage mitigated by shield rucksack pawn=" + RucksackDebug.PawnSummary(pawn) +
                " original=" + originalAmount.ToString("0.##") +
                " mitigated=" + mitigatedAmount.ToString("0.##") +
                " factor=" + damageFactor.ToString("0.##"));
        }

        private static bool IsRangedIncomingDamage(DamageInfo dinfo)
        {
            return dinfo.Def?.isRanged == true || dinfo.Weapon?.IsRangedWeapon == true;
        }

        private static bool IsIncomingFromRear(Pawn pawn, DamageInfo dinfo, float rearArcDegrees)
        {
            if (pawn == null || !pawn.Spawned || !TryGetDirectionFromPawnToDamageOrigin(pawn, dinfo, out Vector3 sourceDirection))
            {
                return false;
            }

            Vector2 back2D = pawn.Rotation.Opposite.AsVector2;
            Vector3 backDirection = new Vector3(back2D.x, 0f, back2D.y).normalized;
            float minimumDot = Mathf.Cos(Mathf.Clamp(rearArcDegrees, 1f, 360f) * 0.5f * Mathf.Deg2Rad);
            return Vector3.Dot(sourceDirection.normalized, backDirection) >= minimumDot;
        }

        private static bool TryGetDirectionFromPawnToDamageOrigin(Pawn pawn, DamageInfo dinfo, out Vector3 sourceDirection)
        {
            sourceDirection = Vector3.zero;

            if (dinfo.Angle >= 0f)
            {
                sourceDirection = -Vector3Utility.FromAngleFlat(dinfo.Angle).Yto0();
                return sourceDirection.sqrMagnitude > 0.001f;
            }

            Thing instigator = dinfo.Instigator;
            if (instigator != null && instigator.Spawned && instigator.Map == pawn.Map && instigator != pawn)
            {
                sourceDirection = (instigator.DrawPos - pawn.DrawPos).Yto0();
                if (sourceDirection.sqrMagnitude > 0.001f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
