using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using UnityEngine;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestCombatBehaviorFixes()
    {
        TestBurstCancellationAndCooldown();
        TestDroneDoorTraversal();
        TestIncomingDamageDirection();
        TestWholeMedicineReloads();
    }

    private static dynamic TurretCycleFixture()
    {
        return Fixture("TurretCycleFixture", """
            public Pawn Wearer = new();
            public ThingWithComps mountedGun = new() { def = new ThingDef() };
            public ThingWithComps parent = new();
            public Thing_AutoTurretRucksackMount turretMount = new();
            public CompProperties_AutoTurretRucksack Props = new() { targetScanIntervalTicks = 5 };
            public RucksackReloadTimer ceReloadTimer = new();
            public bool holdFire, forceTargetingActive, manualCeReload, Authorized = true, RetainTarget = true;
            public int lastWearerTick = -1, nextTargetScanTick, nextAllowedFireTick, lastAttackTargetTick;
            public int TrackingClears;
            public static int InventoryRefreshes;
            public Thing Target = new(), lastAttackedTarget;
            private static bool IsTurretOperational(Pawn pawn) => pawn != null && pawn.Spawned;
            private CompEquippable MountedGunComp() => mountedGun.DestroyedOrNull() ? null : mountedGun.Equippable;
            private bool IsMountedGunAuthorized(Pawn pawn, ThingWithComps gun) => Authorized;
            private void ClearMountedGunTrackingState() { TrackingClears++; }
            private static void RefreshCombatExtendedInventory(Pawn pawn) { InventoryRefreshes++; }
            private Thing_AutoTurretRucksackMount EnsureTurretMount(Pawn pawn) => turretMount;
            private static void PrepareVerbs(CompEquippable comp, Thing caster)
            { foreach (Verb verb in comp.AllVerbs) if (verb != null) verb.caster = caster; }
            private void ApplyCombatExtendedTurretSettings() { }
            private float EffectiveAutoSearchRadius(Verb verb) => 45f;
            private void ClearInvalidTrackedTargets(Pawn pawn, Thing_AutoTurretRucksackMount caster, Verb verb, float radius) { }
            private bool CanRetainTrackedTarget(Pawn pawn, Thing_AutoTurretRucksackMount caster, Thing target, Verb verb, float radius) => RetainTarget;
            private bool TryEnsureCombatExtendedAmmoReady(Pawn pawn, CompEquippable comp, Thing_AutoTurretRucksackMount caster) => true;
            private Thing FindBestTarget(Pawn pawn, Thing_AutoTurretRucksackMount caster, Verb verb) => RetainTarget ? Target : null;
            private bool IsLockedOnTo(Thing target) => true;
            private static bool CanMountedTurretHitTarget(Pawn pawn, Thing_AutoTurretRucksackMount caster, Verb verb, Thing target, out string reason)
            { reason = null; return true; }
            private bool IsWarmupComplete(Thing target, Verb verb, Pawn pawn) => true;
            private void ResetWarmup() { }
            """ + Methods(TurretFile, "NotifyWearerTick", "TickMountedGun", "TryShootTarget", "CooldownTicksFor",
                "DestroyTurretMount", "ClearVerbCasters", "ResetVerb"));
    }

    private static void TestBurstCancellationAndCooldown()
    {
        void Tick(dynamic fixture, int tick)
        {
            Find.TickManager.TicksGame = tick;
            fixture.NotifyWearerTick();
        }
        foreach (string cancellation in new[] { "hold", "target", "authorization" })
        {
            dynamic fixture = TurretCycleFixture();
            ThingWithComps gun = fixture.mountedGun;
            Verb verb = gun.Equippable.PrimaryVerb;
            verb.BurstSize = 3;
            verb.OnEquipmentLost = () =>
            {
                Check(verb.Bursting && verb.ResetCount == 0, "Single-use cleanup must see the unreset partial burst.");
                if (verb.Shots > 0) gun.Destroy();
            };
            Tick(fixture, 100);
            Check(verb.Shots == 1 && verb.Bursting, "The cancellation setup must have fired only the first burst shot.");
            if (cancellation == "hold") fixture.holdFire = true;
            if (cancellation == "target") fixture.RetainTarget = false;
            if (cancellation == "authorization") fixture.Authorized = false;
            Tick(fixture, 101);
            Check(gun.Destroyed && fixture.mountedGun == null && verb.EquipmentLostCount == 1 && !verb.Bursting,
                $"{cancellation}: cancellation must consume a partially used disposable weapon and clear ownership.");
            Check(verb.Shots == 1 && fixture.TrackingClears >= 1,
                $"{cancellation}: cancellation must occur before the next shot and clear stale tracking.");
        }

        dynamic cycle = TurretCycleFixture();
        Verb burst = ((ThingWithComps)cycle.mountedGun).Equippable.PrimaryVerb;
        burst.BurstSize = 3;
        burst.verbProps.Cooldown = 60;
        Tick(cycle, 200);
        Check(cycle.nextAllowedFireTick == 0 && burst.Bursting, "Cooldown must not begin with the first burst shot.");
        Tick(cycle, 201);
        Check(cycle.nextAllowedFireTick == 0 && burst.Bursting, "An ongoing burst must not spend its recovery timer.");
        Tick(cycle, 202);
        Check(cycle.nextAllowedFireTick == 262 && !burst.Bursting && burst.Shots == 3,
            "The full cooldown must start when the last burst shot finishes.");
        Tick(cycle, 202);
        Check(cycle.nextAllowedFireTick == 262 && burst.Shots == 3, "Duplicate wearer callbacks must not advance or restart recovery.");
        Tick(cycle, 261);
        Check(burst.Casts == 1, "Another burst must not start before post-burst recovery completes.");
        cycle.nextTargetScanTick = 0;
        Tick(cycle, 262);
        Check(burst.Casts == 2, "Another burst must become available when recovery completes.");

        dynamic single = TurretCycleFixture();
        Tick(single, 300);
        Check(single.nextAllowedFireTick == 360, "Synchronous single-shot weapons must still receive a full cooldown.");
        dynamic cancelled = TurretCycleFixture();
        Verb reusable = ((ThingWithComps)cancelled.mountedGun).Equippable.PrimaryVerb;
        reusable.BurstSize = 3;
        Tick(cancelled, 400);
        cancelled.holdFire = true;
        Tick(cancelled, 401);
        Check(!reusable.Bursting && reusable.EquipmentLostCount == 1 && cancelled.nextAllowedFireTick == 461,
            "Cancelling a reusable burst must also start recovery without destroying the weapon.");

        dynamic restored = TurretCycleFixture();
        Verb loadedVerb = ((ThingWithComps)restored.mountedGun).Equippable.PrimaryVerb;
        loadedVerb.Bursting = true;
        loadedVerb.BurstRemaining = 1;
        restored.nextAllowedFireTick = 0;
        Tick(restored, 500);
        Check(restored.nextAllowedFireTick == 560 && loadedVerb.Shots == 1,
            "A loaded in-progress burst must start recovery on completion without relying on an unsaved callback.");
    }

    private static void TestDroneDoorTraversal()
    {
        dynamic fixture = Fixture("DoorTraversalFixture", """
            public Thing targetThing;
            public IntVec3 nextPathCell = IntVec3.Invalid, pathTargetCell = IntVec3.Invalid;
            public PawnPath currentPath;
            public int nextRepathTick;
            private const int RepathIntervalTicks = 90;
            """ + Methods(DroneFile, "CanMoveThroughPathCell", "CanMoveToPathCell", "DroneTraverseParms",
                "TryEnsurePathToTarget", "TryConsumeNextPathCell", "ReleasePath"), " : Thing");
        Thing drone = (Thing)fixture;
        drone.Position = new IntVec3(5, 0, 5);
        Map map = drone.Map;
        IntVec3 doorCell = new(6, 0, 5);
        Building_Door door = new();
        map.Edifices[doorCell] = door;
        Check(!fixture.CanMoveThroughPathCell(doorCell) && !fixture.CanMoveToPathCell(doorCell),
            "Closed doors must block both ordinary and fallback drone steps.");
        door.Open = true;
        Check(fixture.CanMoveToPathCell(doorCell), "Open doors must remain traversable.");
        TraverseParms parms = fixture.DroneTraverseParms();
        Check(parms.mode == TraverseMode.NoPassClosedDoors, "Reachability and pathfinding must not plan routes through closed doors.");
        map.Edifices[new IntVec3(5, 0, 6)] = new Building();
        Check(!fixture.CanMoveToPathCell(new IntVec3(6, 0, 6)), "A fallback diagonal must not cut through a wall corner beside a door.");
        map.Edifices.Remove(new IntVec3(5, 0, 6));
        Check(fixture.CanMoveToPathCell(new IntVec3(6, 0, 6)), "An unobstructed diagonal must remain usable.");
        door.Open = false;
        Check(!fixture.CanMoveToPathCell(new IntVec3(6, 0, 6)), "A fallback diagonal must not bypass a closed-door corner.");
        Check(!fixture.CanMoveThroughPathCell(new IntVec3(-1)), "Out-of-bounds movement must remain blocked.");

        PawnPath cached = new();
        cached.Nodes.Enqueue(drone.Position);
        cached.Nodes.Enqueue(doorCell);
        fixture.currentPath = cached;
        fixture.nextPathCell = doorCell;
        fixture.targetThing = new Thing { Map = map, Position = new IntVec3(10, 0, 5) };
        map.reachability.Allowed = false;
        Check(!fixture.TryEnsurePathToTarget(false) && cached.Releases == 1 && !((IntVec3)fixture.nextPathCell).IsValid,
            "A door closing after a step was cached must invalidate that step and release the old path.");
        Check(map.reachability.LastMode == TraverseMode.NoPassClosedDoors && map.pathFinder.Finds == 0,
            "A newly blocked route must fail without requesting an invalid replacement path.");
        PawnPath closedRoute = new();
        closedRoute.Nodes.Enqueue(drone.Position);
        closedRoute.Nodes.Enqueue(doorCell);
        fixture.currentPath = closedRoute;
        Check(!fixture.TryConsumeNextPathCell() && closedRoute.Releases == 1,
            "Closed doors must also invalidate previously calculated but unconsumed path nodes.");
        door.Open = true;
        PawnPath openRoute = new();
        openRoute.Nodes.Enqueue(drone.Position);
        openRoute.Nodes.Enqueue(doorCell);
        fixture.currentPath = openRoute;
        Check(fixture.TryConsumeNextPathCell() && (IntVec3)fixture.nextPathCell == doorCell,
            "The same route must be usable after its door opens.");
        Check(openRoute.NodesLeftCount == 1 && !openRoute.Finished && !fixture.TryConsumeNextPathCell(),
            "A drone at the final cell must not read beyond its route while approaching a building.");
        Check(!Read(DroneFile).Contains("TryStepAroundBlockedPath"), "Failed paths must not fall back to unbounded neighbor hopping.");
    }

    private static void TestIncomingDamageDirection()
    {
        Pawn wearer = new() { Position = new IntVec3(10, 0, 10) };
        Thing shooter = new() { Map = wearer.Map, Position = new IntVec3(10, 0, 15) };
        DamageDef ranged = new() { isRanged = true };
        RucksackUtility.ShieldComp = new();
        DamageInfo Hit(float angle, Thing attacker = null) => new(ranged, 100f, 0f, angle, attacker ?? shooter, null);
        DamageInfo rear = Hit(0);
        RucksackDamageUtility.TryMitigateBackShield(wearer, ref rear);
        Check(Math.Abs(rear.Amount - 45f) < 0.001f, "A rear-travelling projectile must hit the back shield even if its shooter is now in front.");
        shooter.Position = new IntVec3(10, 0, 5);
        DamageInfo front = Hit(180);
        RucksackDamageUtility.TryMitigateBackShield(wearer, ref front);
        Check(front.Amount == 100f, "A frontal projectile must not become a rear hit because its shooter moved behind the victim.");
        DamageInfo fallback = Hit(-1);
        RucksackDamageUtility.TryMitigateBackShield(wearer, ref fallback);
        Check(Math.Abs(fallback.Amount - 45f) < 0.001f, "Damage without an angle must retain the same-map instigator fallback.");
        shooter.Map = new Map();
        DamageInfo unknown = Hit(-1);
        RucksackDamageUtility.TryMitigateBackShield(wearer, ref unknown);
        Check(unknown.Amount == 100f, "Unknown-angle damage from another map must not fabricate a rear direction.");
        DamageInfo noShooter = new(ranged, 100f, 0f, 0f, null, null);
        RucksackDamageUtility.TryMitigateBackShield(wearer, ref noShooter);
        Check(Math.Abs(noShooter.Amount - 45f) < 0.001f, "A valid recorded angle must work even after the shooter disappears.");

        Pawn passenger = new() { Map = wearer.Map };
        RucksackUtility.MedicalComp = new() { Wearer = wearer, CarriedPawn = passenger };
        DamageInfo intercepted = Hit(0);
        Check(RucksackDamageUtility.TryRedirectDamageToPassenger(wearer, ref intercepted, out bool absorbed) &&
            !absorbed && intercepted.Amount == 20f && passenger.DamageEvents.Single().Amount == 80f,
            "Passenger interception must use the same recorded rear direction and retain the 80/20 split.");
        DamageInfo notIntercepted = Hit(180);
        Check(!RucksackDamageUtility.TryRedirectDamageToPassenger(wearer, ref notIntercepted, out _) &&
            passenger.DamageEvents.Count == 1 && notIntercepted.Amount == 100f,
            "Frontal hits must not be redirected to a passenger based on attacker position.");
        RucksackUtility.ShieldComp = null;
        RucksackUtility.MedicalComp = null;
    }

    private static void TestWholeMedicineReloads()
    {
        const string compFile = "Source/Comps/CompTriageRucksack.cs";
        string properties = string.Join("\n", Parse(compFile).DescendantNodes().OfType<PropertyDeclarationSyntax>()
            .Where(property => property.Identifier.Text is "CanReload" or "NeedsAutoReload"));
        dynamic policy = Fixture("TriageCapacityFixture", "public int Charges; public CompTriageRucksack.Properties Props = new(); " + properties);
        for (int charges = 0; charges <= 6; charges++)
        {
            policy.Charges = charges;
            Check((bool)policy.NeedsAutoReload == (charges <= 4), "Automatic reload eligibility must require space for an entire two-charge medicine.");
            Check((bool)policy.CanReload == (charges < 6), "Manual top-offs must remain available with one empty charge slot.");
        }
        policy.Charges = 5;
        policy.Props.chargesPerMedicine = 0;
        Check(policy.NeedsAutoReload, "Zero or negative refill settings must use the existing one-charge minimum.");

        dynamic counts = Fixture("TriageCountFixture", Methods(UtilityFile, "TriageMedicineCountNeeded", "MakeReloadTriageRucksackJob"));
        MethodInfo count = ((object)counts).GetType().GetMethod("TriageMedicineCountNeeded");
        RucksackUtility.MedicineCount = (comp, medicine, automatic) => (int)count.Invoke(null, new object[] { comp, medicine, automatic });
        Pawn pawn = new();
        CompTriageRucksack pack = EquipTestRucksack(pawn, new CompTriageRucksack { Charges = 3 });
        Thing medicine = new() { stackCount = 10 };
        Check(RucksackUtility.MedicineCount(pack, medicine, true) == 1 && RucksackUtility.MedicineCount(pack, medicine, false) == 2,
            "An odd three-charge deficit must reserve one medicine automatically, or two for a deliberate manual top-off.");
        MethodInfo makeJob = ((object)counts).GetType().GetMethod("MakeReloadTriageRucksackJob");
        Job autoJob = (Job)makeJob.Invoke(null, new object[] { pawn, pack, medicine, false });
        Job forcedJob = (Job)makeJob.Invoke(null, new object[] { pawn, pack, medicine, true });
        Check(autoJob.count == 1 && !autoJob.ignoreForbidden && forcedJob.count == 2 && forcedJob.ignoreForbidden,
            "Job creation must retain whether a reload was automatic or deliberately forced.");

        dynamic worker = Fixture("TriageWorkFixture", Methods("Source/Jobs/WorkGiver_ReloadTriageRucksack.cs",
            "ShouldSkip", "PotentialWorkThingsGlobal", "NonScanJob", "HasJobOnThing", "JobOnThing"));
        RucksackUtility.TriageComp = pack;
        RucksackUtility.TriageMedicine = medicine;
        pack.Charges = 5;
        Check(worker.ShouldSkip(pawn, false) && !worker.HasJobOnThing(pawn, medicine, false) &&
            worker.JobOnThing(pawn, medicine, false) == null && worker.NonScanJob(pawn) == null &&
            !((IEnumerable<Thing>)worker.PotentialWorkThingsGlobal(pawn)).Any(),
            "All automatic work entry points must refuse a one-slot top-off.");
        Check(!worker.ShouldSkip(pawn, true) && worker.HasJobOnThing(pawn, medicine, true) && worker.JobOnThing(pawn, medicine, true) != null,
            "Forced work must still allow a deliberate one-slot top-off.");
        pack.Charges = 4;
        Check(!worker.ShouldSkip(pawn, false) && worker.HasJobOnThing(pawn, medicine, false),
            "Automatic reload work must become available when a whole medicine fits.");
        medicine.InInventory = true;
        medicine.Spawned = false;
        Check(worker.NonScanJob(pawn) != null, "Carried medicine must retain automatic inventory reload support.");

        dynamic driver = Fixture("TriageReloadFixture", """
            public Pawn pawn = new();
            public Thing TargetThingA;
            public Job job = new() { count = 1 };
            public int Failures;
            private void EndJobWith(JobCondition condition) { Failures++; }
            """ + Methods("Source/Jobs/JobDriver_ReloadTriageRucksack.cs", "ReloadRucksack"));
        pack.Charges = 3;
        medicine.stackCount = 10;
        driver.pawn = pawn;
        ((Job)driver.job).targetB = pack.parent;
        driver.TargetThingA = medicine;
        driver.ReloadRucksack();
        Check(pack.Charges == 5 && medicine.stackCount == 9 && driver.Failures == 0,
            "Automatic completion must not consume a second medicine for the remaining odd charge slot.");
        driver.ReloadRucksack();
        Check(pack.Charges == 5 && medicine.stackCount == 9 && driver.Failures == 1,
            "Revalidation at completion must refuse automatic top-offs even if capacity changed while walking.");
        ((Job)driver.job).ignoreForbidden = true;
        driver.ReloadRucksack();
        Check(pack.Charges == 6 && medicine.stackCount == 8, "Manual completion must still support filling the final charge slot.");
        pack.Charges = 0;
        ((Job)driver.job).ignoreForbidden = false;
        ((Job)driver.job).count = 2;
        medicine.stackCount = 2;
        driver.ReloadRucksack();
        Check(pack.Charges == 4 && medicine.stackCount == 1 && medicine.Destroyed,
            "A short medicine stack must only add the charges it can actually supply.");
        RucksackUtility.TriageComp = null;
        RucksackUtility.TriageMedicine = null;
    }
}
