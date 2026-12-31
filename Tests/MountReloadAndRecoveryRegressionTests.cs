using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestMountReloadAndRecoveryBoundaries()
    {
        TestStaleTurretMountCallbacks();
        TestReloadSourceIdentity();
        TestDroneRecoveryHostility();
        TestForcedMendingReloadPolicy();
    }

    private static void TestStaleTurretMountCallbacks()
    {
        Type type = ((object)Fixture("MountMutationBoundaryFixture", """
            public ThingWithComps mountedGun;
            public int Mounts;
            private void SetMountedGun(Pawn wearer, ThingWithComps gun) { mountedGun = gun; Mounts++; }
            """ + Methods(TurretFile, "TryMountGun", "TryRemoveGunFromPawn", "IsOperational",
                "IsValidMountedGun", "IsMountedGunAuthorized"), " : CompAutoTurretRucksack")).GetType();
        foreach (bool equipped in new[] { false, true })
        foreach (string state in new[] { "valid", "removed", "destroyed", "transferred", "replaced", "downed", "mental", "missingParent" })
        {
            dynamic fixture = Activator.CreateInstance(type);
            Pawn wearer = new() { Faction = Faction.OfPlayer };
            Apparel pack = new();
            fixture.parent = pack;
            wearer.apparel.Wear(pack);
            ThingWithComps gun = new() { def = new ThingDef { IsRangedWeapon = true } };
            if (equipped) wearer.equipment.AllEquipmentListForReading.Add(gun);
            else wearer.inventory.innerContainer.TryAdd(gun);
            if (state == "removed") wearer.apparel.Remove(pack);
            if (state == "destroyed") pack.Destroy();
            if (state == "transferred") new Pawn().apparel.Wear(pack);
            if (state == "replaced") { wearer.apparel.Remove(pack); wearer.apparel.Wear(new Apparel()); }
            if (state == "downed") wearer.Downed = true;
            if (state == "mental") wearer.InMentalState = true;
            if (state == "missingParent") fixture.parent = null;
            fixture.TryMountGun(wearer, gun);
            bool retained = equipped ? wearer.equipment.AllEquipmentListForReading.Contains(gun) :
                wearer.inventory.innerContainer.Contains(gun);
            bool valid = state == "valid";
            Check(valid ? fixture.Mounts == 1 && fixture.mountedGun == gun && !retained :
                fixture.Mounts == 0 && fixture.mountedGun == null && retained,
                $"{state}/{equipped}: a stale mount callback must not remove the selected weapon from its owner.");
            Check(!gun.Destroyed, "Rejected mounting must never destroy a carried or equipped gun.");
        }
    }

    private static void TestReloadSourceIdentity()
    {
        dynamic factory = Fixture("ReloadSourceJobFactoryFixture", Methods(UtilityFile,
            "MakeReloadTriageRucksackJob", "MakeReloadMendingRucksackJob", "MakeReloadDroneRucksackJob",
            "TriageMedicineCountNeeded", "MendingResourceCountNeeded"));
        Type factoryType = ((object)factory).GetType();
        foreach (string kind in new[] { "triage", "mending", "drone" })
        foreach (bool inventory in new[] { false, true })
        foreach (string state in new[] { "valid", "replacedBeforeStart", "replacedDuringWait", "removed", "destroyed",
            "transferred", "savedJob", "legacyJob", "wrongComp", "downed" })
        {
            Pawn wearer = new();
            ThingComp source = EquipReloadPack(kind, wearer);
            SetCurrentReloadPack(kind, source);
            Thing supply = new() { stackCount = 50, Map = wearer.Map, Spawned = !inventory };
            if (inventory) wearer.inventory.innerContainer.TryAdd(supply);
            string method = kind == "triage" ? "MakeReloadTriageRucksackJob" :
                kind == "mending" ? "MakeReloadMendingRucksackJob" : "MakeReloadDroneRucksackJob";
            Job job = (Job)factoryType.GetMethod(method).Invoke(null, kind == "triage" ?
                new object[] { wearer, source, supply, false } : new object[] { source, supply, false });
            Check(job.targetB.Thing == source.parent && job.targetA.Thing == supply && job.count > 0 && !job.ignoreForbidden,
                kind + ": job factories must bind the source apparel without changing supply/count policy.");
            if (state == "savedJob")
                job = new Job { targetA = job.targetA, targetB = job.targetB, count = job.count, ignoreForbidden = job.ignoreForbidden };
            if (state == "legacyJob") job.targetB = default;
            if (state == "wrongComp") job.targetB = EquipTestRucksack(wearer, new CompCryoRucksack()).parent;
            ThingComp replacement = null;
            void Replace()
            {
                wearer.apparel.Remove((Apparel)source.parent);
                replacement = EquipReloadPack(kind, wearer);
                SetCurrentReloadPack(kind, replacement);
            }
            if (state == "replacedBeforeStart") Replace();
            JobDriver driver = ReloadDriver(kind, wearer, job);
            bool reserved = driver.TryMakePreToilReservations(false);
            bool invalidStart = state is "replacedBeforeStart" or "legacyJob" or "wrongComp";
            Check(reserved != invalidStart, kind + "/" + state + ": an absent or replaced source must not reserve supplies.");
            List<Toil> toils = driver.BuildToils();
            if (state == "replacedDuringWait") Replace();
            if (state == "removed") wearer.apparel.Remove((Apparel)source.parent);
            if (state == "destroyed") source.parent.Destroy();
            if (state == "transferred") new Pawn().apparel.Wear((Apparel)source.parent);
            if (state == "downed") wearer.Downed = true;
            bool valid = state is "valid" or "savedJob";
            Check(driver.FailConditions.Any(condition => condition()) != valid,
                kind + "/" + state + ": source invalidation must interrupt a running reload.");
            toils.Last().initAction();
            Check(valid ? ReloadCharges(source) > 0 && supply.stackCount < 50 && driver.Failures == 0 :
                ReloadCharges(source) == 0 && supply.stackCount == 50 && driver.Failures == 1,
                kind + "/" + state + ": only the original still-worn pack may receive charges.");
            Check(replacement == null || ReloadCharges(replacement) == 0,
                "A replacement backpack must never inherit another pack's pending refill.");
        }
        RucksackUtility.TriageComp = null;
        RucksackUtility.MendingComp = null;
        RucksackUtility.DroneComp = null;
    }

    private static ThingComp EquipReloadPack(string kind, Pawn pawn) => kind switch
    {
        "triage" => EquipTestRucksack(pawn, new CompTriageRucksack { Charges = 0 }),
        "mending" => EquipTestRucksack(pawn, new CompMendingRucksack()),
        _ => EquipTestRucksack(pawn, new CompDroneRucksack())
    };

    private static void SetCurrentReloadPack(string kind, ThingComp comp)
    {
        if (kind == "triage") RucksackUtility.TriageComp = (CompTriageRucksack)comp;
        else if (kind == "mending") RucksackUtility.MendingComp = (CompMendingRucksack)comp;
        else RucksackUtility.DroneComp = (CompDroneRucksack)comp;
    }

    private static int ReloadCharges(ThingComp comp) => comp switch
    {
        CompTriageRucksack triage => triage.Charges,
        CompMendingRucksack mending => mending.Charges,
        CompDroneRucksack drone => drone.DronesRemaining,
        _ => 0
    };

    private static JobDriver ReloadDriver(string kind, Pawn pawn, Job job)
    {
        JobDriver driver = kind switch
        {
            "triage" => new JobDriver_ReloadTriageRucksack(),
            "mending" => new JobDriver_ReloadMendingRucksack(),
            _ => new JobDriver_ReloadDroneRucksack()
        };
        driver.pawn = pawn;
        driver.job = job;
        return driver;
    }

    private static void TestDroneRecoveryHostility()
    {
        Type type = ((object)Fixture("DroneRecoveryPolicyFixture", """
            public bool IsLaunched, detonating, packingAway;
            private CompDroneRucksack GetSourceComp() => RucksackUtility.DroneComp;
            """ + Methods(DroneFile, "CanPackInto", "PackInto"), " : ThingWithComps")).GetType();
        foreach (bool raider in new[] { false, true })
        foreach (string state in new[] { "sameFaction", "neutralSalvage", "hostileDrone", "hostilePawn", "turnsHostile",
            "changesToNeutral", "mental", "active", "otherActiveDrone", "full", "unreachable" })
        {
            dynamic drone = Activator.CreateInstance(type);
            Thing thing = drone;
            Pawn pawn = new() { Map = thing.Map, Faction = raider ? new Faction() : Faction.OfPlayer };
            CompDroneRucksack pack = EquipTestRucksack(pawn, new CompDroneRucksack { DronesRemaining = 2 });
            RucksackUtility.DroneComp = pack;
            thing.Faction = state == "neutralSalvage" ? null : pawn.Faction;
            thing.IsHostile = state is "hostileDrone" or "changesToNeutral";
            pawn.IsHostile = state == "hostilePawn";
            if (state == "mental") pawn.InMentalState = true;
            if (state == "active") drone.IsLaunched = true;
            if (state == "otherActiveDrone") pack.ActiveDrone = new Thing();
            if (state == "full") pack.DronesRemaining = 3;
            if (state == "unreachable") pawn.Reachable = false;
            string reason;
            bool initiallyAllowed = drone.CanPackInto(pawn, out reason);
            if (state == "turnsHostile") thing.IsHostile = true;
            if (state == "changesToNeutral") thing.IsHostile = false;
            int before = pack.DronesRemaining;
            bool allowed = state is "sameFaction" or "neutralSalvage" or "changesToNeutral";
            Check((bool)drone.PackInto(pawn) == allowed,
                state + ": recovery must recheck hostility at completion for both colonists and raiders.");
            Check(allowed ? thing.Destroyed && pack.DronesRemaining == before + 1 :
                !thing.Destroyed && pack.DronesRemaining == before,
                "Refused drone recovery must not destroy the drone or grant a magazine charge.");
            if (state == "turnsHostile") Check(initiallyAllowed, "The hostility-change case must begin as a valid recovery.");
            if (state == "changesToNeutral") Check(!initiallyAllowed, "Ending hostility must restore salvage eligibility.");
        }
        RucksackUtility.DroneComp = null;
    }

    private static void TestForcedMendingReloadPolicy()
    {
        string properties = string.Join("\n", Parse("Source/Comps/CompMendingRucksack.cs").DescendantNodes()
            .OfType<PropertyDeclarationSyntax>().Where(property => property.Identifier.Text is "CanReload" or "NeedsAutoReload"));
        dynamic worker = Fixture("ForcedMendingPolicyFixture", """
            public class CompMendingRucksack {
                public int Steel = 20, Fabric = 20;
                public Settings Props = new();
                public class Settings { public int autoReloadThreshold = 8; }
                public int ChargesFor(MendingResourceKind kind) => kind == MendingResourceKind.Steel ? Steel : Fabric;
                public int MaxChargesFor(MendingResourceKind kind) => 40;
            """ + properties + Methods("Source/Comps/CompMendingRucksack.cs", "CanReloadKind", "ShouldAutoReloadKind") + """
            }
            public static class RucksackUtility {
                public static CompMendingRucksack Current = new();
                public static bool SupplyAllowed = true;
                public static CompMendingRucksack GetMendingRucksackComp(Pawn pawn) => Current;
                public static bool CanReloadMendingRucksackFrom(Pawn pawn, Thing thing, out string reason, bool forced = false, bool automatic = false) {
                    reason = null;
                    return SupplyAllowed && !thing.Destroyed && Current.CanReload &&
                        Current.CanReloadKind(MendingResourceKind.Steel) && (!automatic || Current.ShouldAutoReloadKind(MendingResourceKind.Steel));
                }
                public static bool TryFindMendingReloadResource(Pawn pawn, CompMendingRucksack pack, out Thing thing, out string reason, bool forced = false, bool automatic = false) {
                    thing = new(); return CanReloadMendingRucksackFrom(pawn, thing, out reason, forced, automatic);
                }
                public static bool TryMakeReloadMendingRucksackJob(Pawn pawn, Thing thing, out Job job, out string reason, bool forced = false, bool automatic = false) {
                    bool valid = CanReloadMendingRucksackFrom(pawn, thing, out reason, forced, automatic);
                    job = valid ? new Job { targetA = thing, ignoreForbidden = forced } : null; return valid;
                }
            }
            public CompMendingRucksack Current => RucksackUtility.Current;
            public bool SupplyAllowed { set => RucksackUtility.SupplyAllowed = value; }
            """ + Methods("Source/Jobs/WorkGiver_ReloadMendingRucksack.cs", "ShouldSkip", "HasJobOnThing", "JobOnThing"));
        Pawn pawn = new();
        Thing steel = new();
        foreach (int charges in new[] { 0, 8, 9, 20, 39, 40 })
        foreach (bool forced in new[] { false, true })
        {
            worker.Current.Steel = worker.Current.Fabric = charges;
            bool expected = charges < 40 && (forced || charges <= 8);
            Check((bool)worker.ShouldSkip(pawn, forced) != expected &&
                (bool)worker.HasJobOnThing(pawn, steel, forced) == expected,
                $"{charges}/{forced}: only explicit orders may bypass the automatic low-reserve threshold.");
            Job job = worker.JobOnThing(pawn, steel, forced);
            Check(expected ? job != null && job.ignoreForbidden == forced : job == null,
                "Forced mending job creation must match eligibility and preserve the manual-order flag.");
        }
        worker.Current.Steel = worker.Current.Fabric = 20;
        worker.SupplyAllowed = false;
        Check(worker.ShouldSkip(pawn, true) && !worker.HasJobOnThing(pawn, steel, true) && worker.JobOnThing(pawn, steel, true) == null,
            "Forced mending must continue to respect the allowed-supplies policy.");
    }
}
