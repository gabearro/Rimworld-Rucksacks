using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using RimWorld.Planet;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestDeploymentPassengerAndCaravanFixes()
    {
        TestDeploymentSourceIdentity();
        TestDeploymentFactories();
        TestPassengerAutomaticFire();
        TestPassengerWaitAutomaticFire();
        TestFrozenCaravanConsumption();
    }

    private static (JobDriver Driver, ThingComp Comp, Job Job) DeploymentCase(string kind, Pawn wearer)
    {
        JobDriver driver;
        ThingComp comp;
        JobDef def;
        LocalTargetInfo target = new IntVec3(8), other = LocalTargetInfo.Invalid;
        switch (kind)
        {
            case "shield":
                comp = EquipTestRucksack(wearer, new CompPortableShieldRucksack());
                driver = new JobDriver_DeployShieldRucksack();
                def = RucksackDefOf.Rucksack_DeployShield;
                break;
            case "drone":
                comp = EquipTestRucksack(wearer, new CompDroneRucksack { DronesRemaining = 3 });
                driver = new JobDriver_DeployDroneRucksack();
                def = RucksackDefOf.Rucksack_DeployDrone;
                other = new Pawn { Map = wearer.Map, IsHostile = true };
                break;
            case "decoy":
                comp = EquipTestRucksack(wearer, new CompDecoyRucksack());
                driver = new JobDriver_DeployDecoyRucksack();
                def = RucksackDefOf.Rucksack_DeployDecoy;
                break;
            default:
                comp = EquipTestRucksack(wearer, new CompBreachingRucksack());
                driver = new JobDriver_DeployBreachingRucksack();
                def = RucksackDefOf.Rucksack_DeployBreachingCharge;
                target = new Building { Map = wearer.Map, Position = new IntVec3(8) };
                other = new IntVec3(8);
                break;
        }
        Job job = RucksackDeploymentUtility.MakeJob(def, comp, target, other);
        job.overrideFacing = new Rot4(2);
        driver.pawn = wearer;
        driver.job = job;
        return (driver, comp, job);
    }

    private static int Deployments(ThingComp comp) => comp switch
    {
        CompPortableShieldRucksack shield => shield.Deployments,
        CompDroneRucksack drone => drone.Deployments,
        CompDecoyRucksack decoy => decoy.Launches,
        CompBreachingRucksack charge => charge.Deployments,
        _ => -1
    };

    private static void TestDeploymentSourceIdentity()
    {
        foreach (string kind in new[] { "shield", "drone", "decoy", "breaching" })
        foreach (string phase in new[] { "beforeStart", "afterLoad", "duringWait" })
        foreach (string change in new[] { "unchanged", "removed", "destroyed", "transferred", "replacement", "legacy", "wrongType" })
        {
            Pawn wearer = new();
            var (driver, comp, job) = DeploymentCase(kind, wearer);
            Check(job.targetC.Thing == comp.parent, kind + ": the order must retain its issuing apparel.");
            LocalTargetInfo targetA = job.targetA, targetB = job.targetB;
            List<Toil> toils = phase == "duringWait" ? driver.BuildToils() : null;
            ThingComp replacement = null;
            switch (change)
            {
                case "removed": wearer.apparel.contents.Remove(comp.parent); break;
                case "destroyed": comp.parent.Destroy(); break;
                case "transferred": new Pawn().apparel.Wear((Apparel)comp.parent); break;
                case "replacement":
                    wearer.apparel.contents.Remove(comp.parent);
                    replacement = DeploymentCase(kind, wearer).Comp;
                    break;
                case "legacy": job.targetC = LocalTargetInfo.Invalid; break;
                case "wrongType":
                    CompTriageRucksack unrelated = EquipTestRucksack(wearer, new CompTriageRucksack());
                    job.targetC = unrelated.parent;
                    break;
            }
            if (phase == "afterLoad")
            {
                // Native jobs save targets; reconstructed drivers must not substitute worn apparel.
                Job restored = new() { def = job.def, targetA = job.targetA, targetB = job.targetB,
                    targetC = job.targetC, overrideFacing = job.overrideFacing };
                driver = (JobDriver)Activator.CreateInstance(driver.GetType());
                driver.pawn = wearer;
                driver.job = restored;
            }
            int failuresBeforeSetup = driver.Failures;
            bool valid = change == "unchanged";
            Check(driver.TryMakePreToilReservations(false) == valid,
                $"{kind}/{phase}/{change}: reservation must reject an invalid or missing source.");
            toils ??= driver.BuildToils();
            Check(driver.Failures == failuresBeforeSetup, "Rebuilding toils must not end jobs during save-data reconstruction.");
            if (valid)
            {
                Check(toils.Count > 0 && !driver.FailConditions.Any(condition => condition()),
                    $"{kind}/{phase}: unchanged source must remain usable.");
                toils.Last().initAction();
                Check(Deployments(comp) == 1 && driver.Failures == 0,
                    $"{kind}/{phase}: only the issuing backpack should deploy.");
                if (kind == "drone")
                    Check(((CompDroneRucksack)comp).DronesRemaining == 2, "Drone deployment must spend exactly one charge.");
            }
            else
            {
                if (toils.Count > 0)
                {
                    Check(driver.FailConditions.Any(condition => condition()),
                        $"{kind}/{phase}/{change}: running jobs must invalidate the saved source.");
                    toils.Last().initAction();
                }
                Check(driver.Failures > 0 && Deployments(comp) == 0 && (replacement == null || Deployments(replacement) == 0),
                    $"{kind}/{phase}/{change}: even a late final callback must leave both backpacks untouched.");
            }
            Check(driver.job.targetA.Thing == targetA.Thing && driver.job.targetA.Cell == targetA.Cell &&
                driver.job.targetB.Thing == targetB.Thing && driver.job.targetB.Cell == targetB.Cell,
                kind + ": source tracking must preserve placement and enemy targets.");
        }

        Pawn raider = new() { Faction = new Faction() };
        var droneCase = DeploymentCase("drone", raider);
        droneCase.Driver.BuildToils().Last().initAction();
        Thing_KamikazeDrone drone = (Thing_KamikazeDrone)((CompDroneRucksack)droneCase.Comp).ActiveDrone;
        Check(drone.AttackOrders == 1 && drone.AttackTarget == droneCase.Job.targetB.Thing,
            "Source tracking must preserve the hostile drone's initial attack order.");
    }

    private static void TestDeploymentFactories()
    {
        var factoryCalls = Directory.EnumerateFiles(Path.Combine(Root, "Source"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(path => Parse(Path.GetRelativePath(Root, path)).DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Where(call => call.Expression.ToString().EndsWith(".MakeJob") && call.ArgumentList.Arguments.Count > 0 &&
                new[] { "RucksackDefOf.Rucksack_DeployShield", "RucksackDefOf.Rucksack_DeployDrone",
                    "RucksackDefOf.Rucksack_DeployDecoy", "RucksackDefOf.Rucksack_DeployBreachingCharge" }
                .Contains(call.ArgumentList.Arguments[0].Expression.ToString())).ToArray();
        Check(factoryCalls.Length == 9 && factoryCalls.All(call =>
                call.Expression.ToString() == "RucksackDeploymentUtility.MakeJob" &&
                call.ArgumentList.Arguments[1].Expression.ToString() == "comp"),
            "Every player targeter, quick launch, and AI deployment must retain the issuing comp.");
    }

    private static (Pawn Passenger, Pawn Carrier, CompMedicalCarryRucksack Comp) PassengerCombatCase()
    {
        RucksackUtility.MedicalComps.Clear();
        RucksackUtility.MedicalComp = null;
        AttackTargetFinder.Candidates.Clear();
        AttackTargetFinder.Scans = 0;
        Pawn carrier = new();
        Pawn passenger = new() { Map = carrier.Map, Drafted = true };
        passenger.jobs.curJob = new Job { def = RucksackDefOf.Rucksack_PassengerCarried, targetA = carrier };
        CompMedicalCarryRucksack comp = new() { Wearer = carrier, CarriedPawn = passenger };
        RucksackUtility.MedicalComps[carrier] = comp;
        AttackTargetFinder.Candidates.Add(new TargetablePawn { Map = passenger.Map, IsHostile = true, Position = new IntVec3(4) });
        return (passenger, carrier, comp);
    }

    private static void TestPassengerAutomaticFire()
    {
        foreach (string blocked in new[] { "none", "undrafted", "holdFire", "prisoner", "downed", "dead", "destroyed",
            "unspawned", "mental", "busy", "burst", "manualOnly", "melee", "noVerb", "unavailable", "attackOrder",
            "reloadOrder", "missingComp", "differentCarrier", "stored", "carrierDead", "carrierDestroyed",
            "carrierDowned", "carrierMental", "carrierUnspawned", "otherMap" })
        {
            var (passenger, carrier, comp) = PassengerCombatCase();
            switch (blocked)
            {
                case "undrafted": passenger.Drafted = false; break;
                case "holdFire": passenger.drafter.FireAtWill = false; break;
                case "prisoner": passenger.IsPrisonerOfColony = true; break;
                case "downed": passenger.Downed = true; break;
                case "dead": passenger.Dead = true; break;
                case "destroyed": passenger.Destroyed = true; break;
                case "unspawned": passenger.Spawned = false; break;
                case "mental": passenger.InMentalState = true; break;
                case "busy": passenger.stances.FullBodyBusy = true; break;
                case "burst": passenger.CurrentEffectiveVerb.Bursting = true; break;
                case "manualOnly": passenger.CurrentEffectiveVerb.verbProps.onlyManualCast = true; break;
                case "melee": passenger.CurrentEffectiveVerb.verbProps.IsMeleeAttack = true; break;
                case "noVerb": passenger.CurrentEffectiveVerb = null; break;
                case "unavailable": passenger.CurrentEffectiveVerb.IsAvailable = false; break;
                case "attackOrder": passenger.jobs.curJob.def = JobDefOf.AttackStatic; break;
                case "reloadOrder": passenger.jobs.curJob.def = RucksackDefOf.Rucksack_ReloadDroneRucksack; break;
                case "missingComp": RucksackUtility.MedicalComps.Clear(); break;
                case "differentCarrier": comp.Wearer = new Pawn(); break;
                case "stored": comp.PassengerStored = true; break;
                case "carrierDead": carrier.Dead = true; break;
                case "carrierDestroyed": carrier.Destroyed = true; break;
                case "carrierDowned": carrier.Downed = true; break;
                case "carrierMental": carrier.InMentalState = true; break;
                case "carrierUnspawned": carrier.Spawned = false; break;
                case "otherMap": carrier.Map = new Map(); break;
            }
            Job originalJob = passenger.CurJob;
            RucksackPassengerCombatUtility.TryAutoAttack(passenger, carrier);
            Check(passenger.AttackStarts == (blocked == "none" ? 1 : 0),
                blocked + ": passenger auto-fire must respect the current combat and carry state.");
            Check(passenger.CurJob == originalJob && passenger.pather.Stops == 0,
                "Auto-fire must not replace explicit orders or issue movement.");
        }

        foreach (string targetState in new[] { "hostile", "neutral", "downed", "dead", "unspawned", "destroyed", "otherMap", "dormant", "outOfRange", "blockedSight" })
        {
            var (passenger, carrier, _) = PassengerCombatCase();
            TargetablePawn target = (TargetablePawn)AttackTargetFinder.Candidates[0];
            switch (targetState)
            {
                case "neutral": target.IsHostile = false; break;
                case "downed": target.Downed = true; break;
                case "dead": target.Dead = true; break;
                case "unspawned": target.Spawned = false; break;
                case "destroyed": target.Destroyed = true; break;
                case "otherMap": target.Map = new Map(); break;
                case "dormant": target.Dormant = true; break;
                case "outOfRange": target.Position = new IntVec3(80); break;
                case "blockedSight": passenger.Map.ClearSight = false; break;
            }
            passenger.CurrentEffectiveVerb.Incendiary = true;
            RucksackPassengerCombatUtility.TryAutoAttack(passenger, carrier);
            Check(passenger.AttackStarts == (targetState == "hostile" ? 1 : 0),
                targetState + ": automatic shots require a valid visible hostile in range.");
            TargetScanFlags expected = TargetScanFlags.NeedLOSToAll | TargetScanFlags.NeedThreat |
                TargetScanFlags.NeedAutoTargetable | TargetScanFlags.NeedNonBurning;
            Check(AttackTargetFinder.LastFlags == expected, "Use native automatic target eligibility, including incendiary avoidance.");
        }
        RucksackUtility.MedicalComps.Clear();
        AttackTargetFinder.Candidates.Clear();
    }

    private static void TestPassengerWaitAutomaticFire()
    {
        var (passenger, carrier, _) = PassengerCombatCase();
        JobDriver_RucksackPassengerCarried driver = new() { pawn = passenger, job = passenger.CurJob };
        Check(driver.TryMakePreToilReservations(false), "Passenger wait should require no external reservation.");
        Toil wait = driver.BuildToils().Single();
        wait.initAction();
        Check(passenger.AttackStarts == 1 && !driver.FailConditions.Any(condition => condition()),
            "A mounted drafted shooter must scan as soon as the carried waiting job starts.");
        passenger.drafter.FireAtWill = false;
        for (int tick = 1; tick <= 4; tick++) { Find.TickManager.TicksGame = tick; wait.tickAction(); }
        Check(passenger.AttackStarts == 1, "Disabling Fire At Will must stop further automatic attacks.");
        passenger.drafter.FireAtWill = true;
        for (int tick = 5; tick <= 8; tick++) { Find.TickManager.TicksGame = tick; wait.tickAction(); }
        Check(passenger.AttackStarts == 2, "The wait toil must continue scanning on its four-tick cadence.");
        passenger.jobs.curJob = new Job { def = JobDefOf.AttackStatic };
        Find.TickManager.TicksGame = 12;
        wait.tickAction();
        Check(passenger.AttackStarts == 2, "A stale carried-wait callback must not override a newer explicit attack.");
        RucksackUtility.MedicalComps.Clear();
        AttackTargetFinder.Candidates.Clear();
    }

    private static void TestFrozenCaravanConsumption()
    {
        foreach (float severity in new[] { 1f, 0.75f, 0.25f, 0.01f })
        {
            Pawn pawn = new() { Spawned = false, Map = null, Caravan = new Caravan() };
            Hediff stasis = new() { def = RucksackDefOf.Rucksack_CryoStasis, Severity = severity };
            Hediff illness = new() { def = new HediffDef() };
            pawn.health.hediffSet.hediffs.AddRange(new[] { stasis, illness });
            Caravan_NeedsTracker tracker = new();
            for (int tick = 0; tick < 20; tick++)
            {
                tracker.TrySatisfyPawnNeeds(pawn, 150);
                Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 150);
            }
            Check(tracker.FoodConsumed == 0 && tracker.DrugsConsumed == 0 && tracker.HemogenConsumed == 0 && tracker.NeedsUpdates == 0,
                severity + ": neither frozen nor thawing caravan passengers may consume supplies or update needs.");
            Check(stasis.IntervalCount == 3000 && illness.IntervalCount == 0,
                "Caravan needs suppression must not halt thawing or unfreeze other health conditions.");
            stasis.ShouldRemove = true;
            Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 150);
            tracker.TrySatisfyPawnNeeds(pawn, 150);
            Check(tracker.NeedsUpdates == 1 && tracker.FoodConsumed == 1 && tracker.DrugsConsumed == 1 && tracker.HemogenConsumed == 1,
                "Normal caravan consumption must resume immediately after stasis ends.");
        }
        Check(Caravan_NeedsTracker_TrySatisfyPawnNeeds_CryoPatch.Prefix(null) &&
            Caravan_NeedsTracker_TrySatisfyPawnNeeds_CryoPatch.Prefix(new Pawn { health = null }),
            "The caravan guard must leave null and non-stasis states to the game's normal handling.");
    }
}
