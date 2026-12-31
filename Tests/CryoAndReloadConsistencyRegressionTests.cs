using CombatExtended;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestCryoAndReloadConsistency()
    {
        TestCryoSourceIdentity();
        TestDownedCeReadiness();
        TestReloadQuantityLimits();
        TestTimedPassiveRefills();
    }

    private static void TestCryoSourceIdentity()
    {
        Type compType = ((object)Fixture("CryoMutationFixture",
            Methods("Source/Comps/CompCryoRucksack.cs", "TryFreezePawn")
                .Replace("public bool TryFreezePawn", "public override bool TryFreezePawn"),
            " : CompCryoRucksack")).GetType();
        foreach (string scenario in new[] { "valid", "swappedBeforeTarget", "swappedDuringWait", "destroyed",
            "downed", "mental", "remote", "outOfTouch", "frozen", "deadTarget", "animal", "legacy" })
        {
            Pawn wearer = new();
            Pawn target = new() { Map = wearer.Map };
            Apparel pack = new();
            wearer.apparel.Wear(pack);
            CompCryoRucksack comp = (CompCryoRucksack)Activator.CreateInstance(compType);
            comp.parent = pack;
            comp.Props.freezeTicks = 317;
            pack.Components[typeof(CompCryoRucksack)] = comp;
            new Designator_CryoFreezeTarget(wearer, comp).BeginTargeting();
            Check(Find.Targeter.Parameters.validator(target), scenario + ": valid cryo target must initially be accepted.");
            Apparel replacement = new();
            CompCryoRucksack other = new() { parent = replacement };
            replacement.Components[typeof(CompCryoRucksack)] = other;
            void SwapPack()
            {
                wearer.apparel.Remove(pack);
                wearer.apparel.Wear(replacement);
            }
            if (scenario == "swappedBeforeTarget")
            {
                SwapPack();
                Check(!Find.Targeter.Parameters.validator(target), "An open cryo targeter must reject a replaced pack.");
                Find.Targeter.Action(target);
                Check(wearer.CurJob == null && !comp.TryFreezePawn(target, FreezeReason.ManualTarget) && other.Freezes == 0,
                    "A stale targeter must neither order a job nor consume the replacement pack.");
                continue;
            }
            Find.Targeter.Action(target);
            Job job = wearer.CurJob;
            Check(job?.targetB.Thing == pack && job.targetA.Thing == target && job.playerForced,
                "Cryo jobs must save the exact source apparel in a job target.");
            if (scenario == "legacy") job.targetB = default;
            JobDriver_CryoFreezeTarget driver = new() { pawn = wearer, job = job };
            bool reserved = driver.TryMakePreToilReservations(false);
            List<Toil> toils = driver.BuildToils();
            if (scenario == "legacy")
            {
                Check(!reserved && toils.Count == 0 && !pack.Destroyed,
                    "Legacy jobs without source identity must abort without consuming any pack.");
                continue;
            }
            Check(reserved && toils.Count == 3 && toils[1].WaitTicks == 317,
                "Cryo must reserve its target and wait for the original pack's configured duration.");
            switch (scenario)
            {
                case "swappedDuringWait": SwapPack(); break;
                case "destroyed": pack.Destroyed = true; break;
                case "downed": wearer.Downed = true; break;
                case "mental": wearer.InMentalState = true; break;
                case "remote": target.Map = new(); break;
                case "outOfTouch": wearer.Touching = false; break;
                case "frozen": target.health.AddHediff(RucksackDefOf.Rucksack_CryoStasis); break;
                case "deadTarget": target.Dead = true; break;
                case "animal": target.RaceProps.Humanlike = false; break;
            }
            if (scenario != "valid" && scenario != "outOfTouch")
                Check(driver.FailConditions.Any(condition => condition()), scenario + ": invalid cryo context must interrupt the job.");
            toils.Last().initAction();
            bool frozen = target.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CryoStasis);
            Check(scenario == "valid" ? driver.Failures == 0 && frozen && pack.Destroyed :
                    driver.Failures == 1 && (scenario == "frozen" || !frozen) && other.Freezes == 0 && !replacement.Destroyed,
                scenario + ": cryo completion must only mutate a valid target and its original worn pack.");
        }

        Pawn downed = new() { Downed = true };
        Apparel selfPack = new();
        downed.apparel.Wear(selfPack);
        CompCryoRucksack selfComp = (CompCryoRucksack)Activator.CreateInstance(compType);
        selfComp.parent = selfPack;
        selfPack.Components[typeof(CompCryoRucksack)] = selfComp;
        Check(!selfComp.TryFreezePawn(downed, FreezeReason.ManualSelf) && !selfPack.Destroyed,
            "Downed wearers cannot manually activate cryo.");
        Check(selfComp.TryFreezePawn(downed, FreezeReason.AutoSelf) && selfPack.Destroyed,
            "Source validation must preserve automatic emergency self-freeze for downed wearers.");
    }

    private static void TestDownedCeReadiness()
    {
        dynamic fixture = MountedCeControlFixture();
        Pawn wearer = fixture.Wearer;
        ThingWithComps gun = fixture.mountedGun;
        Thing_AutoTurretRucksackMount mount = fixture.turretMount;
        CompAmmoUser ammo = new() { parent = gun, CurMagCount = 4 };
        gun.Components[typeof(CompAmmoUser)] = ammo;
        foreach (bool manual in new[] { false, true })
        {
            fixture.manualCeReload = manual;
            fixture.ceReloadTimer.TryFinish(0, 120);
            wearer.Downed = true;
            Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount) &&
                !fixture.ceReloadTimer.Active && !fixture.manualCeReload && ammo.Loads == 0 && ammo.CurMagCount == 4,
                "Downed wearers must retain loaded CE firepower while pending reloads are cancelled.");
            Check(gun.Equippable.PrimaryVerb.caster == mount, "Downed readiness must restore the hidden ballistic caster.");
        }
        ammo.CurMagCount = 0;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount) && ammo.Loads == 0,
            "A downed wearer must not refill an empty magazine.");
        ammo.UseAmmo = false;
        wearer.Downed = false;
        Find.TickManager.TicksGame = 1000;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount) && fixture.ceReloadTimer.Active,
            "A capable wearer must start a normal timed reload.");
        wearer.Downed = true;
        Find.TickManager.TicksGame = 1120;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount) && !fixture.ceReloadTimer.Active && ammo.Loads == 0,
            "Becoming downed at the deadline must cancel rather than complete a reload.");
        wearer.Downed = false;
        Find.TickManager.TicksGame = 2000;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount), "Recovery must start a fresh full reload.");
        Find.TickManager.TicksGame = 2120;
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount) && ammo.Loads == 1,
            "A recovered wearer must complete the fresh reload at its deadline.");
        wearer.Downed = true;
        ammo.MagSize = 0;
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount),
            "Ammo-disabled magazine-less CE weapons must also remain usable while downed.");
        ammo.UseAmmo = true;
        ThingDef ammoDef = new();
        ammo.SelectedAmmo = ammoDef;
        wearer.inventory.innerContainer.TryAdd(new Thing { def = ammoDef, stackCount = 2, Spawned = false });
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gun.Equippable, mount) && ammo.Loads == 1,
            "Inventory-fed CE weapons with available ammunition must not need a reload to fire while downed.");
        Find.TickManager.TicksGame = 0;
    }

    private static void TestReloadQuantityLimits()
    {
        RucksackUtility.ReloadSupplyAllowed = true;
        RucksackUtility.MedicineCount = (comp, medicine, automatic) => Math.Min(medicine.stackCount,
            automatic ? (comp.Props.maxCharges - comp.Charges) / comp.Props.chargesPerMedicine :
                (int)Math.Ceiling((double)(comp.Props.maxCharges - comp.Charges) / comp.Props.chargesPerMedicine));
        foreach (bool triage in new[] { false, true })
        foreach (bool inventory in new[] { false, true })
        foreach (bool forced in new[] { false, true })
        foreach (string scenario in new[] { "growingDeficit", "shrinkingDeficit", "zero", "negative" })
        {
            Pawn pawn = new();
            Thing supply = new() { stackCount = 50, Map = pawn.Map };
            if (inventory) { supply.Spawned = false; pawn.inventory.innerContainer.TryAdd(supply); }
            int initial = scenario == "shrinkingDeficit" ? 0 : triage ? 4 : 9;
            RucksackUtility.TriageComp = EquipTestRucksack(pawn, new CompTriageRucksack { Charges = initial });
            RucksackUtility.MendingComp = EquipTestRucksack(pawn, new CompMendingRucksack { Charges = initial });
            Job job = new() { targetA = supply, targetB = triage ? RucksackUtility.TriageComp.parent : RucksackUtility.MendingComp.parent, ignoreForbidden = forced,
                count = scenario == "zero" ? 0 : scenario == "negative" ? -1 : scenario == "shrinkingDeficit" ? 3 : 1 };
            JobDriver driver = triage ? new JobDriver_ReloadTriageRucksack() : new JobDriver_ReloadMendingRucksack();
            driver.pawn = pawn;
            driver.job = job;
            Check(driver.TryMakePreToilReservations(false), "Reload test must establish inventory ownership or a map reservation.");
            List<Toil> toils = driver.BuildToils();
            int before = scenario == "shrinkingDeficit" ? triage ? 4 : 9 : 0;
            RucksackUtility.TriageComp.Charges = RucksackUtility.MendingComp.Charges = before;
            int factor = triage ? 2 : 1;
            Check(toils.Single(toil => toil.Kind == "wait").WaitTicks == 120 && supply.stackCount == 50,
                "No supplies may be consumed before the timed reload completes.");
            toils.Last().initAction();
            int actual = triage ? RucksackUtility.TriageComp.Charges : RucksackUtility.MendingComp.Charges;
            bool invalid = job.count <= 0;
            Check(supply.stackCount == (invalid ? 50 : 49) && actual == before + (invalid ? 0 : factor) &&
                driver.Failures == (invalid ? 1 : 0),
                $"{triage}/{inventory}/{forced}/{scenario}: consumption must respect both saved job count and current capacity.");
        }
        RucksackUtility.TriageComp = null;
        RucksackUtility.MendingComp = null;
    }

    private static void TestTimedPassiveRefills()
    {
        dynamic triage = Fixture("TimedTriageFixture", """
            public Pawn Wearer => (parent as Apparel)?.Wearer;
            public int nextScanTick, Treatments, InstantReloads;
            private void EnsureInitialized() { }
            private bool IsOperational(Pawn pawn) => pawn != null && !pawn.Dead && !pawn.Downed;
            private Pawn FindBestTriageTarget(Pawn wearer) => wearer;
            private bool TryTriagePawn(Pawn target, bool showMessages) { Treatments++; Charges--; return true; }
            """ + Methods("Source/Comps/CompTriageRucksack.cs", "MaintainTriage", "TryReloadFromInventory"),
            " : CompTriageRucksack");
        CompTriageRucksack comp = (CompTriageRucksack)triage;
        Pawn wearer = new();
        Apparel pack = new();
        wearer.apparel.Wear(pack);
        comp.parent = pack;
        pack.Components[typeof(CompTriageRucksack)] = comp;
        comp.Charges = 0;
        RucksackUtility.TriageComp = comp;
        Thing medicine = new() { def = new() { IsMedicine = true }, stackCount = 5, Spawned = false };
        wearer.inventory.innerContainer.TryAdd(medicine);
        Job original = new();
        wearer.jobs.curJob = original;
        Find.TickManager.TicksGame = 0;
        triage.MaintainTriage();
        Check(comp.Charges == 0 && medicine.stackCount == 5 && wearer.CurJob == original && triage.Treatments == 0,
            "Passive triage must not instantly refill or interrupt the wearer's current job.");
        Check(triage.TryReloadFromInventory(false) && comp.Charges == 0 && medicine.stackCount == 5,
            "The inventory refill API must queue a timed job instead of granting charges.");
        Job reload = wearer.CurJob;
        Check(reload.def == RucksackDefOf.Rucksack_ReloadTriageRucksack && reload.count == 3 && !reload.ignoreForbidden,
            "Automatic inventory refills must use whole-medicine job quantities.");
        Check(!triage.TryReloadFromInventory(true) && wearer.CurJob == reload && wearer.jobs.Orders == 1,
            "Repeated refill requests must not replace an already active reload job.");
        Find.TickManager.TicksGame = 60;
        triage.MaintainTriage();
        Check(wearer.CurJob == reload && comp.Charges == 0 && medicine.stackCount == 5,
            "Passive scans must leave an in-progress reload and its supply untouched.");
        JobDriver_ReloadTriageRucksack driver = new() { pawn = wearer, job = reload };
        Check(driver.TryMakePreToilReservations(false), "Queued inventory refill must be executable.");
        List<Toil> toils = driver.BuildToils();
        Check(toils[0].WaitTicks == 120 && comp.Charges == 0, "Refill must retain the configured wait.");
        toils.Last().initAction();
        Check(comp.Charges == 6 && medicine.stackCount == 2 && driver.Failures == 0,
            "Only successful timed completion may consume the requested medicine and grant charges.");
        Find.TickManager.TicksGame = 120;
        triage.MaintainTriage();
        Check(triage.Treatments == 1 && comp.Charges == 5 && medicine.stackCount == 2,
            "Passive treatment must resume using loaded charges without consuming more medicine.");
        wearer.jobs.curJob = original;
        Check(!triage.TryReloadFromInventory(false) && wearer.CurJob == original,
            "Automatic refill must avoid wasting medicine on a single empty charge slot.");
        Check(triage.TryReloadFromInventory(true) && wearer.CurJob.count == 1 && wearer.CurJob.ignoreForbidden,
            "An explicit manual refill must still allow the final partial top-off.");

        dynamic mending = Fixture("LoadedMendingTargetFixture", """
            public int Charges;
            private bool CanRepair(Apparel apparel) => apparel.HitPoints < apparel.MaxHitPoints;
            private MendingResourceKind RepairResourceKindFor(Apparel apparel) => MendingResourceKind.Steel;
            private int ChargesFor(MendingResourceKind kind) => Charges;
            """ + Methods("Source/Comps/CompMendingRucksack.cs", "FindBestRepairTarget"));
        pack.HitPoints = 1;
        pack.MaxHitPoints = 100;
        Check(mending.FindBestRepairTarget(wearer, true) == null && mending.FindBestRepairTarget(wearer, false) == pack,
            "Mending must not select unloaded repairs even when carried reload supplies exist.");
        mending.Charges = 1;
        Check(mending.FindBestRepairTarget(wearer, true) == pack, "Loaded mending charges must restore repair eligibility.");
        RucksackUtility.TriageComp = null;
        Find.TickManager.TicksGame = 0;
    }
}
