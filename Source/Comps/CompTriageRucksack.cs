using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class CompProperties_TriageRucksack : CompProperties
    {
        public HediffDef stabilizedHediffDef;
        public int maxCharges = 6;
        public int chargesPerMedicine = 2;
        public int scanIntervalTicks = 180;
        public int stabilizeTicks = 2500;
        public int maxTendedHediffsPerCharge = 4;
        public float scanRadius = 7f;
        public float tendQuality = 0.45f;

        public CompProperties_TriageRucksack()
        {
            compClass = typeof(CompTriageRucksack);
        }
    }

    public class CompTriageRucksack : ThingComp
    {
        private int charges = -1;
        private int nextScanTick;

        public CompProperties_TriageRucksack Props => (CompProperties_TriageRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public int Charges
        {
            get
            {
                EnsureInitialized();
                return charges;
            }
        }

        public override void PostPostMake()
        {
            base.PostPostMake();
            charges = Mathf.Max(0, Props.maxCharges);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref charges, "triageCharges", -1);
            Scribe_Values.Look(ref nextScanTick, "nextTriageScanTick");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                EnsureInitialized();
            }
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Faction != Faction.OfPlayer || wearer.Dead || wearer.Downed || wearer.InMentalState)
            {
                yield break;
            }

            Command_Action triageCommand = new Command_Action
            {
                defaultLabel = "Triage target (" + Charges + "/" + Props.maxCharges + ")",
                defaultDesc = "Stabilize bleeding on a nearby non-hostile pawn.",
                icon = TexCommand.ForbidOff,
                action = BeginTargetingTriage
            };

            if (Charges <= 0)
            {
                triageCommand.Disable("No triage charges loaded.");
            }
            else if (Props.stabilizedHediffDef == null)
            {
                triageCommand.Disable("Missing triage hediff.");
            }
            yield return triageCommand;

            Command_Action reloadCommand = new Command_Action
            {
                defaultLabel = "Reload triage kit",
                defaultDesc = "Consume carried medicine to refill triage charges.",
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/Medicine/MedicineIndustrial", reportFailure: false) ?? TexCommand.Install,
                action = () => TryReloadFromInventory(showMessages: true)
            };

            if (Charges >= Props.maxCharges)
            {
                reloadCommand.Disable("Triage kit is full.");
            }
            else if (!HasMedicineInInventory(wearer))
            {
                reloadCommand.Disable("No carried medicine.");
            }
            yield return reloadCommand;
        }

        public void MaintainTriage()
        {
            Pawn wearer = Wearer;
            if (!IsOperational(wearer))
            {
                return;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame < nextScanTick)
            {
                return;
            }
            nextScanTick = ticksGame + Mathf.Max(30, Props.scanIntervalTicks);

            if (Charges <= 0)
            {
                TryReloadFromInventory(showMessages: false);
                if (Charges <= 0)
                {
                    return;
                }
            }

            Pawn target = FindBestTriageTarget(wearer);
            if (target != null)
            {
                TryTriagePawn(target, showMessages: false);
            }
        }

        public bool TryTriagePawn(Pawn target, bool showMessages)
        {
            Pawn wearer = Wearer;
            if (!CanTriageTarget(wearer, target, out string reason, automatic: false))
            {
                if (showMessages)
                {
                    Messages.Message(reason ?? "Cannot triage target.", MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            if (Charges <= 0)
            {
                if (showMessages)
                {
                    Messages.Message("No triage charges loaded.", MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            charges--;
            int tendedCount = TendBleedingHediffs(target);
            ApplyOrRefreshStabilizedHediff(target);

            if (showMessages || target.Downed)
            {
                Messages.Message(wearer.LabelShortCap + " stabilized " + target.LabelShortCap + ".", target, MessageTypeDefOf.PositiveEvent, historical: false);
            }
            return tendedCount > 0 || target.health?.hediffSet != null;
        }

        public bool TryReloadFromInventory(bool showMessages)
        {
            EnsureInitialized();
            Pawn wearer = Wearer;
            if (wearer == null || charges >= Props.maxCharges)
            {
                return false;
            }

            Thing medicine = FindMedicineInInventory(wearer);
            if (medicine == null)
            {
                if (showMessages)
                {
                    Messages.Message("No carried medicine.", MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            Thing consumed = medicine.SplitOff(1);
            if (consumed != null && !consumed.Destroyed)
            {
                consumed.Destroy(DestroyMode.Vanish);
            }
            charges = Mathf.Min(Props.maxCharges, charges + Mathf.Max(1, Props.chargesPerMedicine));
            if (showMessages)
            {
                Messages.Message("Reloaded triage kit from carried medicine.", wearer, MessageTypeDefOf.PositiveEvent, historical: false);
            }
            return true;
        }

        public override string CompInspectStringExtra()
        {
            return "Triage charges: " + Charges + "/" + Props.maxCharges;
        }

        private void BeginTargetingTriage()
        {
            TargetingParameters parameters = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetBuildings = false,
                canTargetItems = false,
                canTargetFires = false,
                canTargetLocations = false,
                validator = target => target.Thing is Pawn pawn && CanTriageTarget(Wearer, pawn, out _, automatic: false)
            };

            Find.Targeter.BeginTargeting(parameters, target => TryTriagePawn(target.Thing as Pawn, showMessages: true));
        }

        private Pawn FindBestTriageTarget(Pawn wearer)
        {
            Pawn best = null;
            float bestBleed = 0f;
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(wearer.Position, wearer.Map, Props.scanRadius, useCenter: true))
            {
                Pawn pawn = thing as Pawn;
                if (!CanTriageTarget(wearer, pawn, out _, automatic: true))
                {
                    continue;
                }

                float bleed = BleedRate(pawn);
                if (bleed > bestBleed)
                {
                    best = pawn;
                    bestBleed = bleed;
                }
            }
            return best;
        }

        private bool CanTriageTarget(Pawn wearer, Pawn target, out string reason, bool automatic)
        {
            reason = null;
            if (!IsOperational(wearer))
            {
                reason = "Wearer cannot triage right now.";
                return false;
            }
            if (target == null || target.Destroyed || target.Dead || target.Map != wearer.Map)
            {
                reason = "Target is not available.";
                return false;
            }
            if (target.HostileTo(wearer))
            {
                reason = "Cannot triage hostile pawns.";
                return false;
            }
            if (automatic && !CanAutoTriageTarget(wearer, target))
            {
                reason = "Automatic triage only treats colony pawns, slaves, and prisoners.";
                return false;
            }
            if (target.Position.DistanceTo(wearer.Position) > Props.scanRadius)
            {
                reason = "Target is outside triage range.";
                return false;
            }
            if (target.Position != wearer.Position &&
                !GenSight.LineOfSight(wearer.Position, target.Position, wearer.Map, skipFirstCell: true))
            {
                reason = "No clear line of sight to target.";
                return false;
            }
            if (!HasBleedingHediff(target))
            {
                reason = "Target is not bleeding.";
                return false;
            }
            if (Props.stabilizedHediffDef == null)
            {
                reason = "Missing triage hediff.";
                return false;
            }
            return true;
        }

        private static bool CanAutoTriageTarget(Pawn wearer, Pawn target)
        {
            return target != null &&
                (target.Faction == wearer.Faction ||
                 target.IsPrisonerOfColony ||
                 target.IsSlaveOfColony);
        }

        private int TendBleedingHediffs(Pawn target)
        {
            if (target?.health?.hediffSet?.hediffs == null)
            {
                return 0;
            }

            List<Hediff> bleeding = new List<Hediff>();
            List<Hediff> hediffs = target.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff != null && hediff.Bleeding && hediff.TendableNow(ignoreTimer: true))
                {
                    bleeding.Add(hediff);
                }
            }
            bleeding.SortByDescending(hediff => hediff.BleedRate);

            int maxTended = Mathf.Max(1, Props.maxTendedHediffsPerCharge);
            int tendedCount = 0;
            for (int i = 0; i < bleeding.Count && tendedCount < maxTended; i++)
            {
                bleeding[i].Tended(Props.tendQuality, Props.tendQuality, tendedCount);
                tendedCount++;
            }
            return tendedCount;
        }

        private void ApplyOrRefreshStabilizedHediff(Pawn target)
        {
            Hediff hediff = target.health.hediffSet.GetFirstHediffOfDef(Props.stabilizedHediffDef);
            if (hediff == null)
            {
                hediff = target.health.AddHediff(Props.stabilizedHediffDef);
            }
            hediff.Severity = Mathf.Max(hediff.Severity, 1f);

            HediffComp_Disappears disappears = HediffUtility.TryGetComp<HediffComp_Disappears>(hediff);
            if (disappears != null)
            {
                disappears.SetDuration(Mathf.Max(60, Props.stabilizeTicks));
                disappears.ResetElapsedTicks();
            }
        }

        private static bool IsOperational(Pawn pawn)
        {
            return pawn != null && pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.InMentalState && pawn.Map != null;
        }

        private static bool HasBleedingHediff(Pawn pawn)
        {
            return BleedRate(pawn) > 0f;
        }

        private static float BleedRate(Pawn pawn)
        {
            if (pawn?.health?.hediffSet?.hediffs == null)
            {
                return 0f;
            }

            float bleed = 0f;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff != null && hediff.Bleeding)
                {
                    bleed += hediff.BleedRate;
                }
            }
            return bleed;
        }

        private static bool HasMedicineInInventory(Pawn pawn)
        {
            return FindMedicineInInventory(pawn) != null;
        }

        private static Thing FindMedicineInInventory(Pawn pawn)
        {
            if (pawn?.inventory?.innerContainer == null)
            {
                return null;
            }

            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing != null && !thing.Destroyed && thing.stackCount > 0 && thing.def != null && thing.def.IsMedicine)
                {
                    return thing;
                }
            }
            return null;
        }

        private void EnsureInitialized()
        {
            if (charges < 0)
            {
                charges = Mathf.Max(0, Props.maxCharges);
            }
        }
    }
}
