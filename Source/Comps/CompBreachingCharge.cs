using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_BreachingCharge : CompProperties
    {
        public ThingDef packedThingDef;
        public int armTicks = 60;
        public int packTicks = 180;
        public int countdownTicks = 300;
        public float evacuationRadius = 5f;

        public CompProperties_BreachingCharge()
        {
            compClass = typeof(CompBreachingCharge);
        }
    }

    public class CompBreachingCharge : ThingComp
    {
        private Thing targetStructure;
        private Thing combatExtendedInstigator;
        private IntVec3 blastDirectionFromCell = IntVec3.Invalid;
        private bool storedQualityValid;
        private QualityCategory storedQuality = QualityCategory.Normal;
        private bool combatExtendedWickStarted;
        private int combatExtendedWickTicksLeft;
        private int nextEvacuationTick;

        public CompProperties_BreachingCharge Props => (CompProperties_BreachingCharge)props;

        public bool IsArmed => combatExtendedWickStarted || parent.GetComp<CompExplosive>()?.wickStarted == true;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref targetStructure, "targetStructure");
            Scribe_References.Look(ref combatExtendedInstigator, "combatExtendedInstigator");
            Scribe_Values.Look(ref blastDirectionFromCell, "blastDirectionFromCell", IntVec3.Invalid);
            Scribe_Values.Look(ref storedQualityValid, "storedQualityValid");
            Scribe_Values.Look(ref storedQuality, "storedQuality", QualityCategory.Normal);
            Scribe_Values.Look(ref combatExtendedWickStarted, "combatExtendedWickStarted");
            Scribe_Values.Look(ref combatExtendedWickTicksLeft, "combatExtendedWickTicksLeft");
            Scribe_Values.Look(ref nextEvacuationTick, "nextEvacuationTick");
        }

        public override void CompTick()
        {
            base.CompTick();

            if (!IsArmed || !parent.Spawned)
            {
                return;
            }

            if (Find.TickManager.TicksGame >= nextEvacuationTick)
            {
                nextEvacuationTick = Find.TickManager.TicksGame + 15;
                RucksackUtility.EvacuateColonistsFromBlastRadius(parent, Props.evacuationRadius, null);
            }

            if (combatExtendedWickStarted)
            {
                combatExtendedWickTicksLeft--;
                if (combatExtendedWickTicksLeft <= 0)
                {
                    DetonateCombatExtendedCharge();
                }
            }
        }

        public void StoreTargetStructure(Thing target)
        {
            targetStructure = target;
        }

        public void StoreTargetStructure(Thing target, IntVec3 directionFromCell)
        {
            targetStructure = target;
            blastDirectionFromCell = directionFromCell;
        }

        public void StorePackedApparelState(Apparel apparel, Thing charge)
        {
            TransferHitPoints(apparel, charge);

            CompQuality quality = apparel?.TryGetComp<CompQuality>();
            storedQualityValid = quality != null;
            if (storedQualityValid)
            {
                storedQuality = quality.Quality;
            }
        }

        public void ApplyPackedApparelState(Apparel apparel, Thing charge)
        {
            TransferHitPoints(charge, apparel);

            CompQuality quality = apparel?.TryGetComp<CompQuality>();
            if (storedQualityValid && quality != null)
            {
                quality.SetQuality(storedQuality, ArtGenerationContext.Colony);
            }
        }

        public bool CanArm(Pawn pawn, out string reason)
        {
            reason = null;
            if (parent.DestroyedOrNull() || !parent.Spawned)
            {
                reason = "Rucksacks_BreachingChargeInvalid".Translate();
                return false;
            }
            if (IsArmed)
            {
                reason = "Rucksacks_BreachingChargeAlreadyArmed".Translate();
                return false;
            }
            if (parent.GetComp<CompExplosive>() == null && !RucksackUtility.HasCombatExtendedExplosive(parent))
            {
                reason = "Rucksacks_BreachingChargeMissingExplosive".Translate();
                return false;
            }
            if (pawn != null && !pawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_BreachingChargeNoPath".Translate();
                return false;
            }
            return true;
        }

        public bool CanPack(Pawn pawn, out string reason)
        {
            reason = null;
            if (parent.DestroyedOrNull() || !parent.Spawned)
            {
                reason = "Rucksacks_BreachingChargeInvalid".Translate();
                return false;
            }
            if (IsArmed)
            {
                reason = "Rucksacks_BreachingChargeArmed".Translate();
                return false;
            }
            if (Props.packedThingDef == null)
            {
                reason = "Rucksacks_BreachingChargeMissingPackedDef".Translate();
                return false;
            }
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.InMentalState)
            {
                reason = "Rucksacks_BreachingChargeCannotPackPawn".Translate();
                return false;
            }
            if (!pawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "Rucksacks_BreachingChargeNoPath".Translate();
                return false;
            }
            return true;
        }

        public bool Arm(Pawn pawn)
        {
            if (!CanArm(pawn, out string reason))
            {
                if (!reason.NullOrEmpty())
                {
                    Messages.Message(reason, parent, MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            if (RucksackUtility.HasCombatExtendedExplosive(parent))
            {
                combatExtendedWickStarted = true;
                combatExtendedWickTicksLeft = Mathf.Max(1, Props.countdownTicks);
                combatExtendedInstigator = pawn;
                nextEvacuationTick = Find.TickManager.TicksGame;
                RucksackUtility.EvacuateColonistsFromBlastRadius(parent, Props.evacuationRadius, pawn);
                Messages.Message("Rucksacks_BreachingChargeArmedMessage".Translate(), parent, MessageTypeDefOf.ThreatBig);
                return true;
            }

            CompExplosive explosive = parent.GetComp<CompExplosive>();
            if (!RucksackUtility.TryStartExplosiveWick(explosive, pawn, Props.countdownTicks))
            {
                Messages.Message("Rucksacks_BreachingChargeCouldNotArm".Translate(), parent, MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            nextEvacuationTick = Find.TickManager.TicksGame;
            RucksackUtility.EvacuateColonistsFromBlastRadius(parent, Props.evacuationRadius, pawn);
            Messages.Message("Rucksacks_BreachingChargeArmedMessage".Translate(), parent, MessageTypeDefOf.ThreatBig);
            return true;
        }

        public override string CompInspectStringExtra()
        {
            string text = base.CompInspectStringExtra();
            CompExplosive explosive = parent.GetComp<CompExplosive>();
            if (combatExtendedWickStarted)
            {
                if (!text.NullOrEmpty())
                {
                    text += "\n";
                }
                text += "Rucksacks_BreachingChargeCountdownInspect".Translate((combatExtendedWickTicksLeft / 60f).ToString("0.0"));
            }
            else if (explosive?.wickStarted == true)
            {
                if (!text.NullOrEmpty())
                {
                    text += "\n";
                }
                text += "Rucksacks_BreachingChargeCountdownInspect".Translate((explosive.wickTicksLeft / 60f).ToString("0.0"));
            }
            else if (targetStructure != null && !targetStructure.Destroyed)
            {
                if (!text.NullOrEmpty())
                {
                    text += "\n";
                }
                text += "Rucksacks_BreachingChargeAttachedInspect".Translate(targetStructure.LabelShort);
            }
            return text;
        }

        private static void TransferHitPoints(Thing source, Thing target)
        {
            if (source == null || target == null || source.MaxHitPoints <= 0 || target.MaxHitPoints <= 0)
            {
                return;
            }

            float hitPointPercent = Mathf.Clamp01((float)source.HitPoints / source.MaxHitPoints);
            target.HitPoints = Mathf.Clamp(Mathf.RoundToInt(target.MaxHitPoints * hitPointPercent), 1, target.MaxHitPoints);
        }

        private void DetonateCombatExtendedCharge()
        {
            combatExtendedWickStarted = false;
            combatExtendedWickTicksLeft = 0;

            if (parent.DestroyedOrNull() || !parent.Spawned)
            {
                return;
            }

            Thing instigator = combatExtendedInstigator ?? parent;
            float? direction = GetBlastDirection();
            if (!RucksackUtility.TryDetonateCombatExtendedExplosive(parent, instigator, direction))
            {
                Log.Warning("[Rucksacks] Combat Extended breaching charge detonation failed for " + parent.LabelCap + ".");
                return;
            }

            if (!parent.Destroyed)
            {
                parent.Destroy(DestroyMode.Vanish);
            }
        }

        private float? GetBlastDirection()
        {
            if (!blastDirectionFromCell.IsValid || !parent.Position.IsValid || blastDirectionFromCell == parent.Position)
            {
                return null;
            }

            Vector2 origin = new Vector2(blastDirectionFromCell.x + 0.5f, blastDirectionFromCell.z + 0.5f);
            Vector2 target = new Vector2(parent.Position.x + 0.5f, parent.Position.z + 0.5f);
            return origin.AngleTo(target);
        }
    }
}
