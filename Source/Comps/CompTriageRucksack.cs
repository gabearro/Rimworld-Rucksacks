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
        private ThingFilter reloadFilter;

        public CompProperties_TriageRucksack Props => (CompProperties_TriageRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public ThingFilter ReloadFilter => reloadFilter ??
            (reloadFilter = RucksackReloadPolicyUtility.CreateFilter(RucksackReloadPolicyUtility.IsDefaultMedicine));

        public int Charges
        {
            get
            {
                EnsureInitialized();
                return charges;
            }
        }

        public bool CanReload => Charges < Props.maxCharges;

        public bool NeedsAutoReload => CanReload &&
            Props.maxCharges - Charges >= Mathf.Max(1, Props.chargesPerMedicine);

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
            Scribe_Deep.Look(ref reloadFilter, "reloadFilter");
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
                defaultLabel = "Rucksacks_TriageTargetCount".Translate(Charges, Props.maxCharges),
                defaultDesc = "Rucksacks_TriageTargetDesc".Translate(),
                icon = TexCommand.ForbidOff,
                action = BeginTargetingTriage
            };

            if (Charges <= 0)
            {
                triageCommand.Disable("Rucksacks_NoTriageChargesLoaded".Translate());
            }
            else if (Props.stabilizedHediffDef == null)
            {
                triageCommand.Disable("Rucksacks_MissingTriageHediff".Translate());
            }
            yield return triageCommand;

            Command_Action reloadCommand = new Command_Action
            {
                defaultLabel = "Rucksacks_ReloadTriageKit".Translate(),
                defaultDesc = "Rucksacks_ReloadTriageKitDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/Medicine/MedicineIndustrial", reportFailure: false) ?? TexCommand.Install,
                action = () => RucksackUtility.TryStartReloadTriageRucksackJob(wearer, this, forced: true, showMessages: true)
            };

            if (!CanReload)
            {
                reloadCommand.Disable("Rucksacks_TriageKitFull".Translate());
            }
            else if (!RucksackUtility.TryFindTriageReloadMedicine(wearer, this, out _, out _, forced: true))
            {
                reloadCommand.Disable("Rucksacks_NoReachableMedicine".Translate());
            }
            yield return reloadCommand;
            yield return RucksackReloadPolicyUtility.MakeCommand(parent, ReloadFilter, def => def.IsMedicine);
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
                return;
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
                    Messages.Message(reason ?? "Rucksacks_CannotTriageTarget".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            if (Charges <= 0)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_NoTriageChargesLoaded".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            charges--;
            int tendedCount = TendBleedingHediffs(target);
            ApplyOrRefreshStabilizedHediff(target);

            if (showMessages || target.Downed)
            {
                Messages.Message("Rucksacks_StabilizedTarget".Translate(wearer.LabelShortCap, target.LabelShortCap), target, MessageTypeDefOf.PositiveEvent, historical: false);
            }
            return tendedCount > 0 || target.health?.hediffSet != null;
        }

        public bool TryReloadFromInventory(bool showMessages)
        {
            EnsureInitialized();
            Pawn wearer = Wearer;
            if (!RucksackUtility.CanUseWornRucksack(wearer, this) || !CanReload ||
                (!showMessages && !NeedsAutoReload) ||
                wearer.CurJobDef == RucksackDefOf.Rucksack_ReloadTriageRucksack)
            {
                return false;
            }

            Thing medicine = FindMedicineInInventory(wearer);
            if (medicine == null)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_NoCarriedMedicine".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            return RucksackUtility.TryStartReloadTriageRucksackJob(wearer, medicine,
                forced: showMessages, showMessages: showMessages);
        }

        public bool ReloadFromMedicine(Thing medicine)
        {
            EnsureInitialized();
            if (medicine == null || medicine.Destroyed || medicine.stackCount <= 0 || medicine.def == null ||
                !medicine.def.IsMedicine || !ReloadFilter.Allows(medicine) || !CanReload)
            {
                return false;
            }

            Thing consumed = medicine.SplitOff(1);
            if (consumed != null && !consumed.Destroyed)
            {
                consumed.Destroy(DestroyMode.Vanish);
            }

            AddChargesFromMedicine();
            return true;
        }

        public override string CompInspectStringExtra()
        {
            return "Rucksacks_TriageChargesInspect".Translate(Charges, Props.maxCharges);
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
                reason = "Rucksacks_WearerCannotTriage".Translate();
                return false;
            }
            if (target == null || target.Destroyed || target.Dead || target.Map != wearer.Map)
            {
                reason = "Rucksacks_TriageTargetNotAvailable".Translate();
                return false;
            }
            if (target.HostileTo(wearer))
            {
                reason = "Rucksacks_CannotTriageHostilePawns".Translate();
                return false;
            }
            if (automatic && !CanAutoTriageTarget(wearer, target))
            {
                reason = "Rucksacks_AutoTriageAlliedOnly".Translate();
                return false;
            }
            if (target.Position.DistanceTo(wearer.Position) > Props.scanRadius)
            {
                reason = "Rucksacks_TriageTargetOutsideRange".Translate();
                return false;
            }
            if (target.Position != wearer.Position &&
                !GenSight.LineOfSight(wearer.Position, target.Position, wearer.Map, skipFirstCell: true))
            {
                reason = "Rucksacks_NoLineOfSightToTarget".Translate();
                return false;
            }
            if (!HasBleedingHediff(target))
            {
                reason = "Rucksacks_TriageTargetNotBleeding".Translate();
                return false;
            }
            if (Props.stabilizedHediffDef == null)
            {
                reason = "Rucksacks_MissingTriageHediff".Translate();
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
            return pawn?.health?.hediffSet?.BleedRateTotal ?? 0f;
        }

        public static Thing FindMedicineInInventory(Pawn pawn)
        {
            if (pawn?.inventory?.innerContainer == null)
            {
                return null;
            }

            CompTriageRucksack comp = RucksackUtility.GetTriageRucksackComp(pawn);
            Thing best = null;
            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing != null && !thing.Destroyed && thing.stackCount > 0 && thing.def != null && thing.def.IsMedicine &&
                    (comp == null || comp.ReloadFilter.Allows(thing)) &&
                    RucksackReloadPolicyUtility.IsPreferred(thing, best, pawn))
                {
                    best = thing;
                }
            }
            return best;
        }

        private void EnsureInitialized()
        {
            if (charges < 0)
            {
                charges = Mathf.Max(0, Props.maxCharges);
            }
        }

        private void AddChargesFromMedicine()
        {
            charges = Mathf.Min(Props.maxCharges, charges + Mathf.Max(1, Props.chargesPerMedicine));
        }
    }
}
