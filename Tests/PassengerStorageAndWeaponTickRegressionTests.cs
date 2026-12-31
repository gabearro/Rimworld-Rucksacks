using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using Verse;

internal static partial class RegressionTests
{
    private static void TestPassengerStorageAndWeaponTicks()
    {
        TestTurretChangingThreatHistory();
        TestPassengerStorageWithCargo();
        TestPassengerBoardingGuards();
        TestMountedWeaponTickLifecycle();
    }

    private static void TestTurretChangingThreatHistory()
    {
        dynamic fixture = Fixture("ChangingTurretThreatFixture", """
            public Thing forcedTarget, lockOnTarget, warmupTarget, lastAttackedTarget;
            public bool forcedTargetWasHostile;
            public int lockOnStartTick, warmupStartTick, warmupCompleteTick, lastAttackTargetTick, nextTargetScanTick;
            private static bool CanMountedTurretHitTarget(Pawn p, Thing_AutoTurretRucksackMount c, Verb v, Thing t, out string reason)
            { reason = null; return true; }
            """ + Methods(TurretFile, "ClearInvalidTrackedTargets", "CanRetainTrackedTarget", "ForcedTargetRequiresThreat",
                "CanShootTarget", "IsThreatTarget", "IsInVerbRange", "ClearForcedTarget", "ResetWarmup"));
        Pawn wearer = new();
        foreach (bool building in new[] { false, true })
        {
            Thing target = building ? new Building() : new Thing();
            target.Map = wearer.Map;
            target.Position = new IntVec3(5);
            fixture.forcedTarget = target;
            fixture.forcedTargetWasHostile = false;
            fixture.lockOnTarget = fixture.warmupTarget = fixture.lastAttackedTarget = target;
            Find.TickManager.TicksGame = fixture.lastAttackTargetTick = 100;
            fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
            Check(fixture.forcedTarget == target && !fixture.forcedTargetWasHostile,
                "Forced neutral items and buildings must remain valid without acquiring hostility history.");
            target.IsHostile = true;
            fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
            Check(fixture.forcedTarget == target && fixture.forcedTargetWasHostile,
                "A forced neutral target that becomes hostile must acquire persistent threat history.");

            var saveStatement = Parse(TurretFile).DescendantNodes().OfType<ExpressionStatementSyntax>()
                .Single(statement => statement.Expression is InvocationExpressionSyntax call &&
                    call.Expression.ToString() == "Scribe_Values.Look" &&
                    call.ArgumentList.Arguments.Any(argument => argument.Expression.ToString() == "forcedTargetWasHostile"));
            dynamic saved = Fixture("SavedTurretThreatFixture", "public bool forcedTargetWasHostile; public void Save() { " + saveStatement + " }");
            Scribe_Values.Data.Clear();
            Scribe_Values.Loading = false;
            saved.forcedTargetWasHostile = fixture.forcedTargetWasHostile;
            saved.Save();
            saved.forcedTargetWasHostile = false;
            Scribe_Values.Loading = true;
            saved.Save();
            fixture.forcedTargetWasHostile = saved.forcedTargetWasHostile;
            Scribe_Values.Loading = false;
            Scribe_Values.Data.Clear();
            target.IsHostile = false;
            fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
            Check(fixture.forcedTarget == null && fixture.lockOnTarget == null && fixture.warmupTarget == null &&
                fixture.lastAttackedTarget == null && !fixture.forcedTargetWasHostile,
                "After save/load, loss of acquired hostility must clear every aiming state and reset history.");
        }
    }

    private static dynamic PassengerStorageFixture()
    {
        return Fixture("PassengerStorageFixture", """
            public Pawn carriedPawn;
            public bool passengerStored;
            public new bool HasPassenger => carriedPawn != null && !carriedPawn.Dead && !carriedPawn.Destroyed;
            private void KeepPassengerWithCarrier(Pawn pawn) { }
            public static class RucksackUtility {
                public static readonly HashSet<Pawn> Following = new();
                public static void EndPassengerVisualFollow(Pawn pawn) { Following.Remove(pawn); }
                public static void BeginPassengerVisualFollow(Pawn carrier, Pawn pawn) { Following.Add(pawn); }
                public static void RegisterMountedPassenger(object comp, Pawn pawn) { }
                public static void StartPassengerCarriedJob(Pawn carrier, Pawn pawn) { }
            }
            """ + Methods("Source/Comps/CompMedicalCarryRucksack.cs", "TryPreparePassengerStorage",
                "TryStashPassengerForCarrierContainer", "UnstashPassengerAt", "AddCarrierHediff", "RemoveCarrierHediff"),
            " : CompMedicalCarryRucksack");
    }

    private static void TestPassengerStorageWithCargo()
    {
        foreach (bool despawned in new[] { false, true })
        foreach (string cargoKind in new[] { "empty", "inventory", "ground", "pawn", "blocked", "missingInventory" })
        {
            dynamic fixture = PassengerStorageFixture();
            Pawn carrier = new();
            Map departureMap = carrier.Map;
            Pawn passenger = new() { Map = departureMap, Position = new IntVec3(8) };
            Thing cargo = cargoKind == "pawn" ? new Pawn() : new Thing();
            cargo.DeSpawn();
            if (cargoKind != "empty") carrier.carryTracker.innerContainer.TryAdd(cargo);
            if (cargoKind is "ground" or "blocked") carrier.inventory.innerContainer.RejectAdds = true;
            if (cargoKind == "missingInventory") carrier.inventory = null;
            GenPlace.Reject = cargoKind == "blocked";
            fixture.Wearer = carrier;
            fixture.carriedPawn = passenger;
            if (despawned) carrier.DeSpawn();
            bool stashed = fixture.TryStashPassengerForCarrierContainer("test boarding");
            if (cargoKind == "blocked")
            {
                Check(!stashed && !fixture.passengerStored && passenger.Spawned && passenger.Map == departureMap &&
                    carrier.carryTracker.CarriedThing == cargo && cargo.holdingOwner == carrier.carryTracker.innerContainer,
                    "Failed cargo relocation must leave both cargo and passenger intact, on and off map.");
                GenPlace.Reject = false;
                continue;
            }

            Check(stashed && fixture.passengerStored && !passenger.Spawned &&
                carrier.carryTracker.CarriedThing == passenger && passenger.holdingOwner == carrier.carryTracker.innerContainer,
                cargoKind + ": boarding must store the passenger in the carrier's saveable owner.");
            if (cargoKind == "inventory")
                Check(carrier.inventory.innerContainer.Contains(cargo) && !cargo.Spawned,
                    "Hand cargo must move to inventory without spawning or destroying it.");
            if (cargoKind is "ground" or "pawn" or "missingInventory")
                Check(cargo.Spawned && cargo.Map == departureMap && cargo.holdingOwner == null && !cargo.Destroyed,
                    "Cargo that cannot enter inventory must be placed safely on the departure map; pawns must never enter inventory.");
            Check(fixture.TryPreparePassengerStorage() && !fixture.TryStashPassengerForCarrierContainer("duplicate"),
                "Repeated boarding callbacks must not relocate an already stored passenger.");

            Map destination = new();
            carrier.Map = destination;
            carrier.Spawned = true;
            fixture.UnstashPassengerAt(carrier, new IntVec3(12), destination, true);
            Check(!fixture.passengerStored && passenger.Spawned && passenger.Map == destination &&
                passenger.holdingOwner == null && carrier.carryTracker.CarriedThing == null,
                "Arrival must restore the same passenger and remove it from the carry owner exactly once.");
            fixture.UnstashPassengerAt(carrier, new IntVec3(15), destination, true);
            Check(passenger.Position == new IntVec3(12), "Repeated arrival callbacks must not move an already restored passenger.");
        }

        dynamic rejected = PassengerStorageFixture();
        Pawn failedCarrier = new();
        Pawn failedPassenger = new() { Map = failedCarrier.Map };
        rejected.Wearer = failedCarrier;
        rejected.carriedPawn = failedPassenger;
        failedCarrier.carryTracker.innerContainer.RejectAdds = true;
        Check(!rejected.TryStashPassengerForCarrierContainer("rejected transfer") && failedPassenger.Spawned &&
            failedPassenger.Map == failedCarrier.Map && !rejected.passengerStored && failedPassenger.holdingOwner == null,
            "A rejected passenger transfer must respawn the original passenger without marking it stored.");
        failedCarrier.carryTracker.innerContainer.RejectAdds = false;
        failedCarrier.carryTracker.innerContainer.RejectedTransferAttempts = 1;
        Check(!rejected.TryStashPassengerForCarrierContainer("rejected after preflight") && failedPassenger.Spawned &&
            failedPassenger.Map == failedCarrier.Map && !rejected.passengerStored && failedPassenger.holdingOwner == null,
            "Transfer rejection after a successful preflight must restore the original passenger to the departure map.");
        Thing movedCargo = new() { Spawned = false };
        failedCarrier.carryTracker.innerContainer.RejectAdds = false;
        failedCarrier.carryTracker.innerContainer.TryAdd(movedCargo);
        failedCarrier.carryTracker.innerContainer.RejectAdds = true;
        Check(!rejected.TryPreparePassengerStorage() && failedCarrier.inventory.innerContainer.Contains(movedCargo) && failedPassenger.Spawned,
            "Successful cargo relocation must not bypass a rejected passenger-capacity check.");
        failedCarrier.carryTracker = null;
        Check(!rejected.TryPreparePassengerStorage() && failedPassenger.Spawned,
            "Missing carry trackers must fail without despawning the passenger.");
    }

    private static void TestPassengerBoardingGuards()
    {
        const string file = "Source/Patches/VehicleFramework_MedicalCarryRucksackPatches.cs";
        // Select only the boarding class; the file also contains a disembarking postfix.
        var boardingClass = Parse(file).DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(type => type.Identifier.Text == "VehicleFramework_TryAddPawn_MedicalCarryRucksackPatch");
        string boardingMethods = string.Join("\n", boardingClass.Members.OfType<MethodDeclarationSyntax>()
            .Where(method => method.Identifier.Text is "Prefix" or "Postfix"));
        object fixture = Fixture("PassengerBoardingGuardFixture", boardingMethods);
        Type type = fixture.GetType();
        Pawn carrier = new(), passenger = new();
        CompMedicalCarryRucksack comp = new() { Wearer = carrier, CarriedPawn = passenger };
        RucksackUtility.MedicalComp = comp;
        comp.PrepareStorage = () => false;
        object[] args = { carrier, true };
        Check(!(bool)type.GetMethod("Prefix").Invoke(null, args) && !(bool)args[1] && comp.CarriedPawn == passenger,
            "Blocked cargo storage must cancel vehicle boarding while preserving the mounted passenger.");
        comp.PrepareStorage = () => true;
        args = new object[] { carrier, false };
        Check((bool)type.GetMethod("Prefix").Invoke(null, args), "Successful cargo preflight must allow native boarding.");
        int attempts = 0;
        comp.StashPassenger = _ => { attempts++; return true; };
        type.GetMethod("Postfix").Invoke(null, new object[] { carrier, false });
        Check(attempts == 0 && comp.Releases == 0, "Rejected native boarding must not stash or release a passenger.");
        type.GetMethod("Postfix").Invoke(null, new object[] { carrier, true });
        Check(attempts == 1 && comp.Releases == 0, "Successful native boarding must stash the passenger.");
        comp.StashPassenger = _ => false;
        type.GetMethod("Postfix").Invoke(null, new object[] { carrier, true });
        Check(comp.Releases == 1, "Unexpected boarding transfer failure must release the passenger instead of leaving stale carry state.");
        comp.CarriedPawn = passenger;
        comp.PassengerStored = true;
        args = new object[] { carrier, false };
        comp.PrepareStorage = () => throw new InvalidOperationException("Stored passengers do not need another preflight.");
        Check((bool)type.GetMethod("Prefix").Invoke(null, args), "Nested boarding calls must allow an already stored passenger.");
        type.GetMethod("Postfix").Invoke(null, new object[] { carrier, true });
        Check(comp.Releases == 1, "Nested boarding callbacks must not attempt storage or release again.");
        comp.PassengerStored = false;

        var despawnClass = Parse("Source/Patches/Pawn_RucksackWorldTravelPatches.cs").DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(declaration => declaration.Identifier.Text == "Pawn_DeSpawn_RucksackCarrierWorldTravelPatch");
        object despawn = Fixture("PassengerDespawnGuardFixture", string.Join("\n", despawnClass.Members));
        comp.CarriedPawn = passenger;
        comp.Releases = 0;
        despawn.GetType().GetMethod("Postfix").Invoke(null, new object[] { carrier, DestroyMode.KillFinalize });
        Check(comp.Releases == 0, "Non-travel despawn modes must not run travel failure cleanup.");
        despawn.GetType().GetMethod("Postfix").Invoke(null, new object[] { carrier, DestroyMode.Vanish });
        Check(comp.Releases == 1, "Failed travel storage must release stale mounted state.");
        RucksackUtility.MedicalComp = null;
    }

    private sealed class TimedWeaponComp : ThingComp
    {
        public int Ticks, IntervalTicks, RareTicks, LongTicks;
        public bool DestroyOnTick;
        public override void CompTick() { Ticks++; if (DestroyOnTick) parent.Destroy(); }
        public override void CompTickInterval(int delta) { IntervalTicks += delta; }
        public override void CompTickRare() { RareTicks++; }
        public override void CompTickLong() { LongTicks++; }
    }

    private static void TestMountedWeaponTickLifecycle()
    {
        foreach (TickerType ticker in Enum.GetValues<TickerType>())
        {
            dynamic fixture = TurretCycleFixture();
            fixture.holdFire = true;
            ThingWithComps gun = fixture.mountedGun;
            gun.def.tickerType = ticker;
            TimedWeaponComp timed = new() { parent = gun };
            gun.Components[typeof(TimedWeaponComp)] = timed;
            Verb verb = gun.Equippable.PrimaryVerb;
            for (int tick = 1; tick <= 2000; tick++)
            {
                Find.TickManager.TicksGame = tick;
                verb.Bursting = true;
                verb.BurstRemaining = 2;
                int shots = verb.Shots;
                fixture.NotifyWearerTick();
                fixture.NotifyWearerTick();
                Check(verb.Shots == shots && !verb.Bursting,
                    ticker + ": hold fire must cancel the burst before any native weapon or manual verb tick.");
            }
            Check(timed.Ticks == (ticker == TickerType.Normal ? 2000 : 0) &&
                timed.IntervalTicks == (ticker == TickerType.Normal ? 2000 : 0) &&
                timed.RareTicks == (ticker == TickerType.Rare ? 8 : 0) && timed.LongTicks == (ticker == TickerType.Long ? 1 : 0),
                ticker + ": mounted weapons must run the correct native tick lifecycle once, including during hold fire.");

            fixture.holdFire = false;
            verb.Bursting = true;
            verb.BurstRemaining = 3;
            int before = verb.Shots;
            Find.TickManager.TicksGame = 2001;
            fixture.NotifyWearerTick();
            fixture.NotifyWearerTick();
            Check(verb.Shots == before + 1 && verb.BurstRemaining == 2,
                ticker + ": native normal ticks and manual non-normal ticks must advance a firing verb exactly once.");

            fixture.RetainTarget = false;
            Find.TickManager.TicksGame = 2002;
            fixture.NotifyWearerTick();
            Check(!verb.Bursting && verb.Shots == before + 1,
                ticker + ": target loss must cancel the burst before native component ticks advance it.");
            fixture.RetainTarget = true;
            fixture.Authorized = false;
            verb.Bursting = true;
            verb.BurstRemaining = 3;
            Find.TickManager.TicksGame = 2003;
            fixture.NotifyWearerTick();
            Check(!verb.Bursting && verb.Shots == before + 1,
                ticker + ": biocoding rejection must cancel firing before passive component ticking.");
            fixture.Authorized = true;
            verb.Bursting = true;
            fixture.Wearer.Spawned = false;
            Find.TickManager.TicksGame = 4000;
            fixture.NotifyWearerTick();
            Check(!verb.Bursting && verb.Shots == before + 1,
                ticker + ": loss of an operational wearer must stop firing before passive component ticks.");
        }

        dynamic destroyed = TurretCycleFixture();
        ThingWithComps doomed = destroyed.mountedGun;
        doomed.def.tickerType = TickerType.Normal;
        doomed.Components[typeof(TimedWeaponComp)] = new TimedWeaponComp { parent = doomed, DestroyOnTick = true };
        Find.TickManager.TicksGame = 5000;
        destroyed.NotifyWearerTick();
        Check(doomed.Destroyed && destroyed.mountedGun == null && destroyed.turretMount == null,
            "A weapon destroyed by its own component tick must clear the mount before another attack.");

        dynamic empty = TurretCycleFixture();
        empty.mountedGun = null;
        Find.TickManager.TicksGame = 5001;
        empty.NotifyWearerTick();
        Check(empty.turretMount == null, "An empty turret must skip weapon ticking and remove its caster.");
    }
}
