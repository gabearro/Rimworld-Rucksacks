using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_BreachingCharge : CompProperties
    {
        public int armTicks = 60;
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

        public bool CanArm(Pawn pawn, out string reason)
        {
            reason = null;
            if (parent.DestroyedOrNull() || !parent.Spawned)
            {
                reason = "Invalid breaching charge.";
                return false;
            }
            if (IsArmed)
            {
                reason = "Breaching charge is already armed.";
                return false;
            }
            if (parent.GetComp<CompExplosive>() == null && !RucksackUtility.HasCombatExtendedExplosive(parent))
            {
                reason = "Breaching charge is missing an explosive component.";
                return false;
            }
            if (pawn != null && !pawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                reason = "No path to breaching charge.";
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
                Messages.Message("Breaching charge armed. Detonation in 5 seconds.", parent, MessageTypeDefOf.ThreatBig);
                return true;
            }

            CompExplosive explosive = parent.GetComp<CompExplosive>();
            if (!RucksackUtility.TryStartExplosiveWick(explosive, pawn, Props.countdownTicks))
            {
                Messages.Message("Could not arm breaching charge.", parent, MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            nextEvacuationTick = Find.TickManager.TicksGame;
            RucksackUtility.EvacuateColonistsFromBlastRadius(parent, Props.evacuationRadius, pawn);
            Messages.Message("Breaching charge armed. Detonation in 5 seconds.", parent, MessageTypeDefOf.ThreatBig);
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
                text += "Armed: " + (combatExtendedWickTicksLeft / 60f).ToString("0.0") + " seconds to detonation.";
            }
            else if (explosive?.wickStarted == true)
            {
                if (!text.NullOrEmpty())
                {
                    text += "\n";
                }
                text += "Armed: " + (explosive.wickTicksLeft / 60f).ToString("0.0") + " seconds to detonation.";
            }
            else if (targetStructure != null && !targetStructure.Destroyed)
            {
                if (!text.NullOrEmpty())
                {
                    text += "\n";
                }
                text += "Attached to " + targetStructure.LabelShort + ".";
            }
            return text;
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
