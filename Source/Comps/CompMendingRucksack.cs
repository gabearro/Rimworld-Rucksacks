using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public enum MendingResourceKind
    {
        None,
        Steel,
        Fabric
    }

    public class CompProperties_MendingRucksack : CompProperties
    {
        public int maxSteelCharges = 40;
        public int maxFabricCharges = 40;
        public int autoReloadThreshold = 8;
        public int repairIntervalTicks = 300;
        public int reloadTicks = 120;
        public int maxRepairPerCycle = 12;
        public int hitPointsPerSteel = 8;
        public int hitPointsPerFabric = 10;

        public CompProperties_MendingRucksack()
        {
            compClass = typeof(CompMendingRucksack);
        }
    }

    public class CompMendingRucksack : ThingComp
    {
        private int steelCharges = -1;
        private int fabricCharges = -1;
        private int nextRepairTick;
        private int nextRepairScanTick;
        private ThingFilter reloadFilter;

        public CompProperties_MendingRucksack Props => (CompProperties_MendingRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public ThingFilter ReloadFilter => reloadFilter ??
            (reloadFilter = RucksackReloadPolicyUtility.CreateFilter(RucksackReloadPolicyUtility.IsDefaultMendingSupply));

        public int SteelCharges
        {
            get
            {
                EnsureInitialized();
                return steelCharges;
            }
        }

        public int FabricCharges
        {
            get
            {
                EnsureInitialized();
                return fabricCharges;
            }
        }

        public bool CanReload => CanReloadKind(MendingResourceKind.Steel) || CanReloadKind(MendingResourceKind.Fabric);

        public bool NeedsAutoReload => ShouldAutoReloadKind(MendingResourceKind.Steel) || ShouldAutoReloadKind(MendingResourceKind.Fabric);

        public override string CompInspectStringExtra()
        {
            return "Rucksacks_MendingSuppliesInspect".Translate(SteelCharges, Props.maxSteelCharges, FabricCharges, Props.maxFabricCharges);
        }

        public override void PostPostMake()
        {
            base.PostPostMake();
            steelCharges = Mathf.Max(0, Props.maxSteelCharges);
            fabricCharges = Mathf.Max(0, Props.maxFabricCharges);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref steelCharges, "mendingSteelCharges", -1);
            Scribe_Values.Look(ref fabricCharges, "mendingFabricCharges", -1);
            Scribe_Values.Look(ref nextRepairTick, "nextMendingRepairTick");
            Scribe_Values.Look(ref nextRepairScanTick, "nextMendingScanTick");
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

            Command_Action mendCommand = new Command_Action
            {
                defaultLabel = "Rucksacks_MendWornApparelCount".Translate(SteelCharges, Props.maxSteelCharges, FabricCharges, Props.maxFabricCharges),
                defaultDesc = "Rucksacks_MendWornApparelDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/MendingRucksack", reportFailure: false) ?? TexCommand.Install,
                action = () => TryMendBestApparel(showMessages: true)
            };

            if (Find.TickManager.TicksGame < nextRepairTick)
            {
                mendCommand.Disable("Rucksacks_MendingRecharging".Translate());
            }
            else if (!HasDamagedApparel(wearer))
            {
                mendCommand.Disable("Rucksacks_NoDamagedWornApparel".Translate());
            }
            else if (!HasRepairableApparelWithSupplies(wearer))
            {
                mendCommand.Disable("Rucksacks_NoMendingSuppliesLoaded".Translate());
            }
            yield return mendCommand;

            Command_Action reloadCommand = new Command_Action
            {
                defaultLabel = "Rucksacks_ReloadMendingRucksack".Translate(),
                defaultDesc = "Rucksacks_ReloadMendingRucksackDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/Steel", reportFailure: false) ?? TexCommand.Install,
                action = () => RucksackUtility.TryStartReloadMendingRucksackJob(wearer, this, forced: true, showMessages: true)
            };

            if (!CanReload)
            {
                reloadCommand.Disable("Rucksacks_MendingRucksackFull".Translate());
            }
            else if (!RucksackUtility.TryFindMendingReloadResource(wearer, this, out _, out _, forced: true, automatic: false))
            {
                reloadCommand.Disable("Rucksacks_NoReachableMendingSupplies".Translate());
            }
            yield return reloadCommand;
            yield return RucksackReloadPolicyUtility.MakeCommand(parent, ReloadFilter, RucksackReloadPolicyUtility.IsMendingSupply);
        }

        public void NotifyWearerTick()
        {
            Pawn wearer = Wearer;
            if (!IsOperational(wearer))
            {
                return;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame < nextRepairTick || ticksGame < nextRepairScanTick)
            {
                return;
            }
            nextRepairScanTick = ticksGame + Mathf.Max(30, Props.repairIntervalTicks);
            TryMendBestApparel(showMessages: false);
        }

        public bool TryMendBestApparel(bool showMessages)
        {
            Pawn wearer = Wearer;
            if (!IsOperational(wearer))
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_WearerCannotMend".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            Apparel target = FindBestRepairTarget(wearer, requireAvailableSupply: true);
            if (target == null)
            {
                if (showMessages)
                {
                    Messages.Message(HasDamagedApparel(wearer)
                        ? "Rucksacks_NoMendingSuppliesLoaded".Translate()
                        : "Rucksacks_NoDamagedWornApparel".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            return TryMendApparel(target, showMessages);
        }

        public bool TryMendApparel(Apparel apparel, bool showMessages)
        {
            if (Find.TickManager.TicksGame < nextRepairTick)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_MendingRecharging".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            if (apparel == null || apparel.Destroyed || apparel.HitPoints >= apparel.MaxHitPoints)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_NoDamagedWornApparel".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            MendingResourceKind kind = RepairResourceKindFor(apparel);
            if (ChargesFor(kind) <= 0)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_NoMendingSuppliesLoaded".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            int hitPointsPerCharge = HitPointsPerCharge(kind);
            int missingHitPoints = apparel.MaxHitPoints - apparel.HitPoints;
            int repairAmount = Mathf.Min(Mathf.Max(1, Props.maxRepairPerCycle), missingHitPoints, ChargesFor(kind) * hitPointsPerCharge);
            if (repairAmount <= 0)
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_NoMendingSuppliesLoaded".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            int chargesSpent = Mathf.CeilToInt((float)repairAmount / hitPointsPerCharge);
            SpendCharges(kind, chargesSpent);
            apparel.HitPoints = Mathf.Min(apparel.MaxHitPoints, apparel.HitPoints + repairAmount);
            nextRepairTick = Find.TickManager.TicksGame + Mathf.Max(30, Props.repairIntervalTicks);

            if (showMessages)
            {
                Messages.Message("Rucksacks_MendedWornApparel".Translate(Wearer.LabelShortCap, apparel.LabelCap, repairAmount), apparel, MessageTypeDefOf.PositiveEvent, historical: false);
            }
            return true;
        }

        public bool CanReloadFrom(Thing resource, out string reason, bool automatic = false)
        {
            if (resource == null || resource.Destroyed || resource.stackCount <= 0)
            {
                reason = "Rucksacks_NoMendingSupplySelected".Translate();
                return false;
            }

            MendingResourceKind kind = ResourceKindFor(resource.def);
            if (kind == MendingResourceKind.None)
            {
                reason = "Rucksacks_NotMendingSupply".Translate();
                return false;
            }
            if (!ReloadFilter.Allows(resource))
            {
                reason = "Rucksacks_ReloadSupplyDisallowed".Translate();
                return false;
            }
            if (!CanReloadKind(kind))
            {
                reason = kind == MendingResourceKind.Steel
                    ? "Rucksacks_MendingSteelFull".Translate()
                    : "Rucksacks_MendingFabricFull".Translate();
                return false;
            }
            if (automatic && !ShouldAutoReloadKind(kind))
            {
                reason = "Rucksacks_MendingSupplyNotLow".Translate();
                return false;
            }

            reason = null;
            return true;
        }

        public int ReloadFromResource(Thing resource, int count)
        {
            EnsureInitialized();
            if (!CanReloadFrom(resource, out _, automatic: false))
            {
                return 0;
            }

            MendingResourceKind kind = ResourceKindFor(resource.def);
            int amount = Mathf.Clamp(count, 1, Mathf.Min(resource.stackCount, MaxChargesFor(kind) - ChargesFor(kind)));
            Thing consumed = resource.SplitOff(amount);
            if (consumed != null && !consumed.Destroyed)
            {
                consumed.Destroy(DestroyMode.Vanish);
            }

            AddCharges(kind, amount);
            return amount;
        }

        public int ResourceCountNeeded(Thing resource)
        {
            if (resource == null || resource.stackCount <= 0)
            {
                return 1;
            }

            MendingResourceKind kind = ResourceKindFor(resource.def);
            if (kind == MendingResourceKind.None)
            {
                return 1;
            }

            int missing = Mathf.Max(1, MaxChargesFor(kind) - ChargesFor(kind));
            return Mathf.Clamp(missing, 1, resource.stackCount);
        }

        public bool CanReloadKind(MendingResourceKind kind)
        {
            return kind != MendingResourceKind.None && ChargesFor(kind) < MaxChargesFor(kind);
        }

        public bool ShouldAutoReloadKind(MendingResourceKind kind)
        {
            return CanReloadKind(kind) && ChargesFor(kind) <= Mathf.Max(0, Props.autoReloadThreshold);
        }

        public int ChargesFor(MendingResourceKind kind)
        {
            EnsureInitialized();
            if (kind == MendingResourceKind.Steel)
            {
                return steelCharges;
            }
            if (kind == MendingResourceKind.Fabric)
            {
                return fabricCharges;
            }
            return 0;
        }

        public int MaxChargesFor(MendingResourceKind kind)
        {
            if (kind == MendingResourceKind.Steel)
            {
                return Mathf.Max(0, Props.maxSteelCharges);
            }
            if (kind == MendingResourceKind.Fabric)
            {
                return Mathf.Max(0, Props.maxFabricCharges);
            }
            return 0;
        }

        public static MendingResourceKind ResourceKindFor(ThingDef def)
        {
            if (def == null)
            {
                return MendingResourceKind.None;
            }
            if (def.defName == "Steel" || HasStuffCategory(def, "Metallic"))
            {
                return MendingResourceKind.Steel;
            }
            if (def.defName == "Cloth" || HasStuffCategory(def, "Fabric") || HasStuffCategory(def, "Leathery"))
            {
                return MendingResourceKind.Fabric;
            }
            return MendingResourceKind.None;
        }

        public static MendingResourceKind RepairResourceKindFor(Apparel apparel)
        {
            if (apparel?.Stuff != null)
            {
                return HasStuffCategory(apparel.Stuff, "Metallic") || apparel.Stuff.defName == "Steel"
                    ? MendingResourceKind.Steel
                    : MendingResourceKind.Fabric;
            }

            int steelCost = 0;
            int fabricCost = 0;
            List<ThingDefCountClass> costs = apparel?.def?.costList;
            if (costs != null)
            {
                for (int i = 0; i < costs.Count; i++)
                {
                    ThingDefCountClass cost = costs[i];
                    if (cost?.thingDef == null)
                    {
                        continue;
                    }

                    MendingResourceKind kind = ResourceKindFor(cost.thingDef);
                    if (kind == MendingResourceKind.Steel)
                    {
                        steelCost += cost.count;
                    }
                    else if (kind == MendingResourceKind.Fabric)
                    {
                        fabricCost += cost.count;
                    }
                }
            }

            return steelCost > fabricCost ? MendingResourceKind.Steel : MendingResourceKind.Fabric;
        }

        public static Thing FindResourceInInventory(Pawn pawn, MendingResourceKind kind, CompMendingRucksack comp = null, bool automatic = false)
        {
            if (pawn?.inventory?.innerContainer == null || kind == MendingResourceKind.None)
            {
                return null;
            }

            Thing best = null;
            comp = comp ?? RucksackUtility.GetMendingRucksackComp(pawn);
            foreach (Thing thing in pawn.inventory.innerContainer)
            {
                if (thing == null || thing.Destroyed || thing.stackCount <= 0 || ResourceKindFor(thing.def) != kind)
                {
                    continue;
                }
                if ((comp == null || comp.CanReloadFrom(thing, out _, automatic)) &&
                    RucksackReloadPolicyUtility.IsPreferred(thing, best, pawn))
                {
                    best = thing;
                }
            }
            return best;
        }

        private Apparel FindBestRepairTarget(Pawn wearer, bool requireAvailableSupply)
        {
            Apparel best = null;
            int bestMissingHitPoints = 0;
            List<Apparel> wornApparel = wearer?.apparel?.WornApparel;
            if (wornApparel == null)
            {
                return null;
            }

            for (int i = 0; i < wornApparel.Count; i++)
            {
                Apparel apparel = wornApparel[i];
                if (!CanRepair(apparel))
                {
                    continue;
                }

                MendingResourceKind kind = RepairResourceKindFor(apparel);
                if (requireAvailableSupply && ChargesFor(kind) <= 0)
                {
                    continue;
                }

                int missingHitPoints = apparel.MaxHitPoints - apparel.HitPoints;
                if (missingHitPoints > bestMissingHitPoints)
                {
                    best = apparel;
                    bestMissingHitPoints = missingHitPoints;
                }
            }
            return best;
        }

        private bool HasDamagedApparel(Pawn wearer)
        {
            return FindBestRepairTarget(wearer, requireAvailableSupply: false) != null;
        }

        private bool HasRepairableApparelWithSupplies(Pawn wearer)
        {
            return FindBestRepairTarget(wearer, requireAvailableSupply: true) != null;
        }

        private static bool CanRepair(Apparel apparel)
        {
            return apparel != null &&
                !apparel.Destroyed &&
                apparel.def?.useHitPoints == true &&
                apparel.MaxHitPoints > 0 &&
                apparel.HitPoints > 0 &&
                apparel.HitPoints < apparel.MaxHitPoints;
        }

        private static bool IsOperational(Pawn pawn)
        {
            return pawn != null && pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.InMentalState && pawn.Map != null;
        }

        private static bool HasStuffCategory(ThingDef def, string categoryDefName)
        {
            List<StuffCategoryDef> categories = def?.stuffProps?.categories;
            if (categories == null)
            {
                return false;
            }

            for (int i = 0; i < categories.Count; i++)
            {
                if (categories[i]?.defName == categoryDefName)
                {
                    return true;
                }
            }
            return false;
        }

        private int HitPointsPerCharge(MendingResourceKind kind)
        {
            return Mathf.Max(1, kind == MendingResourceKind.Steel ? Props.hitPointsPerSteel : Props.hitPointsPerFabric);
        }

        private void AddCharges(MendingResourceKind kind, int amount)
        {
            if (kind == MendingResourceKind.Steel)
            {
                steelCharges = Mathf.Min(MaxChargesFor(kind), steelCharges + Mathf.Max(0, amount));
            }
            else if (kind == MendingResourceKind.Fabric)
            {
                fabricCharges = Mathf.Min(MaxChargesFor(kind), fabricCharges + Mathf.Max(0, amount));
            }
        }

        private void SpendCharges(MendingResourceKind kind, int amount)
        {
            if (kind == MendingResourceKind.Steel)
            {
                steelCharges = Mathf.Max(0, steelCharges - Mathf.Max(0, amount));
            }
            else if (kind == MendingResourceKind.Fabric)
            {
                fabricCharges = Mathf.Max(0, fabricCharges - Mathf.Max(0, amount));
            }
        }

        private void EnsureInitialized()
        {
            if (steelCharges < 0)
            {
                steelCharges = Mathf.Max(0, Props.maxSteelCharges);
            }
            if (fabricCharges < 0)
            {
                fabricCharges = Mathf.Max(0, Props.maxFabricCharges);
            }
        }
    }
}
