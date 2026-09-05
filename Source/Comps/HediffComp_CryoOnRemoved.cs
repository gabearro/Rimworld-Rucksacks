using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class HediffCompProperties_CryoOnRemoved : HediffCompProperties
    {
        public float wakeHypothermiaSeverity = 0.4f;
        public float wakeSleepDeprivationSeverity = 0.5f;
        public int wakeFrostbiteCountMin = 3;
        public int wakeFrostbiteCountMax = 5;
        public int wakeFrostbiteDamageMin = 2;
        public int wakeFrostbiteDamageMax = 8;

        public HediffCompProperties_CryoOnRemoved()
        {
            compClass = typeof(HediffComp_CryoOnRemoved);
        }
    }

    public class HediffComp_CryoOnRemoved : HediffComp
    {
        private bool fired;

        public HediffCompProperties_CryoOnRemoved Props => (HediffCompProperties_CryoOnRemoved)props;

        public override string CompLabelInBracketsExtra => "Rucksacks_CryoThawRemainingBracket".Translate(ThawRemainingPercent());

        public override string CompTipStringExtra =>
            "Rucksacks_CryoThawRemainingTip".Translate(ThawRemainingPercent());

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (parent?.pawn != null && parent.Severity > 0f)
            {
                RucksackUtility.StabilizeCryoBloodLoss(parent.pawn);
            }
            if (fired)
            {
                return;
            }
            if (parent.Severity > 0f)
            {
                return;
            }

            TryApplyWakeEffects("tick");
            parent.pawn?.health?.RemoveHediff(parent);
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            TryApplyWakeEffects("removed");
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref fired, "fired", false);
        }

        private int ThawRemainingPercent()
        {
            if (parent == null)
            {
                return 0;
            }

            return Mathf.Clamp(Mathf.CeilToInt(parent.Severity * 100f), 0, 100);
        }

        private void TryApplyWakeEffects(string reason)
        {
            if (fired)
            {
                return;
            }

            fired = true;
            ApplyWakeDamage();
            RucksackDebug.Trace("CryoOnRemoved wake reason=" + reason +
                " pawn=" + RucksackDebug.PawnSummary(parent?.pawn));
        }

        private void ApplyWakeDamage()
        {
            Pawn pawn = parent.pawn;
            if (pawn == null || pawn.Dead || pawn.Destroyed || pawn.health == null)
            {
                return;
            }

            HediffDef hypothermia = HediffDefOf.Hypothermia;
            if (hypothermia != null)
            {
                Hediff h = HediffMaker.MakeHediff(hypothermia, pawn);
                h.Severity = Props.wakeHypothermiaSeverity;
                pawn.health.AddHediff(h);
            }

            HediffDef sleepDef = DefDatabase<HediffDef>.GetNamedSilentFail("SleepDeprivation");
            if (sleepDef != null)
            {
                Hediff sleep = HediffMaker.MakeHediff(sleepDef, pawn);
                sleep.Severity = Props.wakeSleepDeprivationSeverity;
                pawn.health.AddHediff(sleep);
            }

            DamageDef frostbiteDef = DefDatabase<DamageDef>.GetNamedSilentFail("Frostbite") ?? DamageDefOf.Frostbite;
            if (frostbiteDef == null)
            {
                return;
            }

            List<BodyPartRecord> extremities = GetExtremityParts(pawn);
            int count = Rand.RangeInclusive(Props.wakeFrostbiteCountMin, Props.wakeFrostbiteCountMax);
            count = Mathf.Min(count, extremities.Count);
            RucksackUtility.BeginCryoWakeDamage(pawn);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    BodyPartRecord part = extremities[Rand.Range(0, extremities.Count)];
                    int damage = Rand.RangeInclusive(Props.wakeFrostbiteDamageMin, Props.wakeFrostbiteDamageMax);
                    pawn.TakeDamage(new DamageInfo(frostbiteDef, damage, 0f, -1f, null, part));
                }
            }
            finally
            {
                RucksackUtility.EndCryoWakeDamage(pawn);
            }
        }

        private static List<BodyPartRecord> GetExtremityParts(Pawn pawn)
        {
            List<BodyPartRecord> result = new List<BodyPartRecord>();
            foreach (BodyPartRecord part in pawn.health.hediffSet.GetNotMissingParts())
            {
                if (part?.def?.defName == null)
                {
                    continue;
                }
                string name = part.def.defName.ToLowerInvariant();
                if (name.Contains("finger") || name.Contains("toe") || name.Contains("ear") || name.Contains("nose"))
                {
                    result.Add(part);
                }
            }
            return result;
        }
    }
}
