using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using RimWorld.Planet;
using Rucksacks;
using Verse;

internal static partial class RegressionTests
{
    private static void TestDeploymentFixes()
    {
        TestPassengerRelease();
        TestPackedApparel();
        TestWornDeploymentGuards();
        TestTurretFaction();
        TestDroneInventoryReload();
        TestDecoyLanding();
        TestPassengerVisualRestoration();
        Check(!Directory.EnumerateFiles(Path.Combine(Root, "Source/Patches"), "*.cs").Any(path =>
            File.ReadAllText(path).Contains("typeof(RecipeWorkerCounter)")),
            "Reload-pod bills must use vanilla map, stockpile, validity, and include-equipped counting.");
    }

    private static void TestPassengerRelease()
    {
        Pawn carrier = new() { Spawned = false, Map = null, Caravan = new Caravan() };
        Pawn passenger = new() { Spawned = false, Map = null };
        carrier.carryTracker.innerContainer.TryAddOrTransfer(passenger, false);
        Check(RucksackPassengerReleaseUtility.TryReleaseStoredPassenger(carrier, passenger), "Caravan release should succeed.");
        Check(carrier.Caravan.contents.Contains(passenger) && carrier.carryTracker.CarriedThing == null && passenger.WorldPawn,
            "Released passengers must belong to the caravan and remain registered world pawns.");

        carrier.carryTracker.innerContainer.TryAddOrTransfer(passenger, false);
        carrier.Caravan.contents.RejectAdds = true;
        Check(!RucksackPassengerReleaseUtility.TryReleaseStoredPassenger(carrier, passenger) &&
            passenger.holdingOwner == carrier.carryTracker.innerContainer, "Rejected caravan transfers must keep the original owner.");
        carrier.Caravan = null;
        Check(!RucksackPassengerReleaseUtility.TryReleaseStoredPassenger(carrier, passenger) &&
            carrier.carryTracker.CarriedThing == passenger, "Vehicle/transport releases must defer without orphaning the passenger.");
        carrier.health.hediffSet.hediffs.Add(new Hediff { def = RucksackDefOf.Rucksack_CarryingPassenger });
        carrier.Spawned = true;
        carrier.Map = new Map();
        carrier.carryTracker.innerContainer.RejectDrops = true;
        RucksackPassengerReleaseUtility.TryReleaseDetachedPassenger(carrier);
        Check(passenger.holdingOwner != null && carrier.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger),
            "A failed drop must preserve ownership and the deferred-release marker.");
        carrier.carryTracker.innerContainer.RejectDrops = false;
        RucksackPassengerReleaseUtility.TryReleaseDetachedPassenger(carrier);
        Check(passenger.Spawned && passenger.Map == carrier.Map && passenger.holdingOwner == null &&
            !carrier.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger),
            "Returning to a map must release a detached passenger and clear the marker.");

        carrier.carryTracker.innerContainer.TryAddOrTransfer(passenger, false);
        passenger.Spawned = false;
        carrier.health.hediffSet.hediffs.Add(new Hediff { def = RucksackDefOf.Rucksack_CarryingPassenger });
        RucksackUtility.MedicalComp = new() { Wearer = carrier, CarriedPawn = passenger, PassengerStored = true };
        RucksackPassengerReleaseUtility.TryReleaseDetachedPassenger(carrier);
        Check(carrier.carryTracker.CarriedThing == passenger, "Still-mounted passengers must not be treated as detached.");
        RucksackUtility.MedicalComp = null;
        Pawn unowned = new() { Spawned = false, Map = null };
        Check(RucksackPassengerReleaseUtility.TryReleaseStoredPassenger(null, unowned) && unowned.WorldPawn,
            "A truly unowned off-map passenger must be retained by WorldPawns.");
        foreach (string file in new[] { "Pawn_RucksackWorldTravelPatches.cs", "Pawn_Tick_AutoTurretRucksackPatch.cs" })
            Check(Read("Source/Patches/" + file).Contains("TryReleaseDetachedPassenger"), "Deferred release must run after spawn and during ticks.");
    }

    private static void TestPackedApparel()
    {
        Pawn wearer = new();
        Apparel original = new() { HitPoints = 150, MaxHitPoints = 200, WornByCorpse = true, Dye = "red", Style = "ideology" };
        original.Components[typeof(CompQuality)] = new CompQuality { Quality = QualityCategory.Legendary };
        wearer.apparel.Wear(original);
        PackedRucksackFixture comp = new() { parent = new ThingWithComps { MaxHitPoints = 400 } };
        Check(comp.TryStorePackedApparel(original) && wearer.apparel.WornApparel.Count == 0,
            "Deployment must transfer the original item out of worn apparel.");
        Check(original.holdingOwner == comp.GetDirectlyHeldThings() && comp.parent.HitPoints == 300,
            "Deployed apparel must have a persistent owner and preserve its health percentage.");
        Check(!comp.TryStorePackedApparel(new Apparel()), "A deployed object must not accept a second backpack.");
        comp.parent.HitPoints = 200;
        Apparel restored = comp.TakePackedApparel(new ThingDef());
        Check(ReferenceEquals(original, restored) && restored.HitPoints == 100 && restored.holdingOwner == null,
            "Packing must recover the same item, with deployed damage applied.");
        Check(restored.WornByCorpse && restored.Dye == "red" && restored.Style == "ideology" &&
            restored.TryGetComp<CompQuality>().Quality == QualityCategory.Legendary,
            "Taint, dye, style, and component state must survive deployment.");
        comp.PostDestroy(DestroyMode.Vanish, wearer.Map);
        Check(!original.Destroyed, "Packing must detach the original before destroying the deployed object.");

        PackedRucksackFixture destroyed = new() { parent = new ThingWithComps() };
        Apparel doomed = new();
        destroyed.TryStorePackedApparel(doomed);
        destroyed.PostDestroy(DestroyMode.Vanish, wearer.Map);
        Check(doomed.Destroyed && destroyed.TakePackedApparel(new ThingDef()) == null,
            "Destroying a deployed object must destroy its stored pack without minting a replacement.");
        PackedRucksackFixture rejected = new() { parent = new ThingWithComps() };
        rejected.GetDirectlyHeldThings().RejectAdds = true;
        wearer.apparel.Wear(original);
        Check(!rejected.TryStorePackedApparel(original) && original.Wearer == wearer,
            "A failed deployment transfer must leave the original backpack worn.");

        PackedRucksackFixture legacy = new() { parent = new ThingWithComps { HitPoints = 25 } };
        Scribe_Values.Data.Clear();
        Scribe_Values.Data["storedQualityValid"] = 1;
        Scribe_Values.Data["storedQuality"] = (int)QualityCategory.Excellent;
        Scribe_Values.Loading = true;
        legacy.PostExposeData();
        Scribe_Values.Loading = false;
        ThingDef oldDef = new() { Factory = () =>
        {
            Apparel apparel = new();
            apparel.Components[typeof(CompQuality)] = new CompQuality();
            return apparel;
        } };
        Apparel migrated = legacy.TakePackedApparel(oldDef);
        Check(migrated.HitPoints == 25 && migrated.TryGetComp<CompQuality>().Quality == QualityCategory.Excellent,
            "Legacy deployed objects must still restore their saved quality and damage.");
        Check(Read("Source/Comps/CompPackedRucksack.cs").Contains("Scribe_Deep.Look(ref packedApparel"),
            "The complete original item must be deep-saved with the deployed object.");
    }

    private static void TestWornDeploymentGuards()
    {
        dynamic fixture = Fixture("WornDeploymentFixture", Methods(UtilityFile, "CanUseWornRucksack"));
        var method = ((object)fixture).GetType().GetMethod("CanUseWornRucksack");
        Pawn pawn = new();
        Apparel apparel = new();
        ThingComp comp = new() { parent = apparel };
        bool CanUse() => (bool)method.Invoke(null, new object[] { pawn, comp });
        Check(!CanUse(), "An unworn backpack must not deploy.");
        pawn.apparel.Wear(apparel);
        Check(CanUse(), "An intact worn backpack should deploy.");
        apparel.Destroyed = true;
        Check(!CanUse(), "Destroyed backpacks must not finish queued deployment.");
        apparel.Destroyed = false;
        pawn.Downed = true;
        Check(!CanUse(), "Downed wearers must not deploy.");
        pawn.Downed = false;
        pawn.InMentalState = true;
        Check(!CanUse(), "Mental breaks must stop deployment.");
        pawn.InMentalState = false;
        pawn.apparel.contents.Remove(apparel);
        new Pawn().apparel.Wear(apparel);
        Check(!CanUse(), "A backpack transferred to another pawn must invalidate its cached job comp.");
        foreach (string name in new[] { "Shield", "Breaching", "Drone", "Decoy" })
        {
            var calls = Parse($"Source/Jobs/JobDriver_Deploy{name}Rucksack.cs").DescendantNodes().OfType<InvocationExpressionSyntax>();
            Check(calls.Any(call => call.Expression.ToString() == "this.FailOn" &&
                call.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(nested =>
                    nested.ToString().StartsWith("RucksackDeploymentUtility.GetSourceComp<", StringComparison.Ordinal))),
                $"{name} deployment must revalidate the same worn comp during its job.");
        }
        foreach (string name in new[] { "DeployShield", "DeployBreachingCharge", "DeployDrone", "LaunchDecoy", "DeployDecoy" })
            Check(Methods(UtilityFile, name).Contains("CanUseWornRucksack(pawn, comp)"), $"{name} must revalidate at the mutation boundary.");
    }

    private static void TestTurretFaction()
    {
        dynamic fixture = Fixture("FactionFixture", """
            public Thing_AutoTurretRucksackMount turretMount;
            public ThingWithComps mountedGun = new();
            private const string AutoTurretMountDefName = "mount";
            private bool IsTurretOperational(Pawn pawn) => true;
            private void DestroyTurretMount() { turretMount = null; }
            """ + Methods(TurretFile, "EnsureTurretMount", "MoveTurretMountTo", "IsMountedGunAuthorized"));
        Pawn pawn = new() { Faction = new Faction() };
        Thing_AutoTurretRucksackMount mount = new() { Map = pawn.Map, Faction = pawn.Faction };
        fixture.turretMount = mount;
        pawn.Faction = Faction.OfPlayer;
        Check(fixture.EnsureTurretMount(pawn) == mount && mount.Faction == Faction.OfPlayer,
            "Recruitment must update the existing hidden caster's faction.");
        pawn.Faction = null;
        fixture.EnsureTurretMount(pawn);
        Check(mount.Faction == null, "Losing a faction must also clear the hidden caster's faction.");
    }

    private static void TestDroneInventoryReload()
    {
        dynamic fixture = Fixture("DroneReloadFixture", Methods("Source/Jobs/WorkGiver_ReloadDroneRucksack.cs", "NonScanJob"));
        RucksackUtility.DroneComp = new();
        RucksackUtility.InventoryPod = new Thing { Spawned = false, InInventory = true };
        Verse.AI.Job job = fixture.NonScanJob(new Pawn());
        Check(job?.targetA.Thing == RucksackUtility.InventoryPod, "Inventory pods must reload without entering the spawned-thing scanner.");
        RucksackUtility.DroneComp.DronesRemaining = 1;
        Check(fixture.NonScanJob(new Pawn()) == null, "Automatic reload must not top up a nonempty magazine.");
        RucksackUtility.DroneComp.DronesRemaining = 0;
        RucksackUtility.CanReload = false;
        Check(fixture.NonScanJob(new Pawn()) == null, "Invalid reloads must still be rejected by the common job factory.");
        RucksackUtility.CanReload = true;
    }

    private static void TestDecoyLanding()
    {
        const string file = "Source/Things/Thing_LaunchedDecoy.cs";
        dynamic fixture = Fixture("LandingFixture", """
            public CompDecoyRucksack Source;
            public Pawn launcher;
            public ThingDef decoyThingDef;
            public int decoyLifetimeTicks = 900;
            public IntVec3 targetCell = new(5);
            private CompDecoyRucksack GetSourceComp() => Source;
            """ + Methods(file, "Land", "TryFindFallbackLandingCell"), " : Thing");
        Thing flight = (Thing)fixture;
        flight.Faction = Faction.OfPlayer;
        Map launchMap = flight.Map;
        ThingDef decoyDef = new() { Factory = () => new Thing_RucksackDecoy() };
        fixture.decoyThingDef = decoyDef;
        fixture.launcher = new Pawn { Map = new Map(), Faction = new Faction() };
        fixture.Land();
        Thing_RucksackDecoy decoy = (Thing_RucksackDecoy)GenSpawn.SpawnedThings.Last();
        Check(decoy.Map == launchMap && decoy.Faction == Faction.OfPlayer && decoy.Lifetime == 900,
            "Landing must use flight map, faction, and snapshotted lifetime rather than a transferred launcher's state.");
        fixture.launcher = null;
        fixture.Land();
        Check(GenSpawn.SpawnedThings.Last().Map == launchMap, "A decoy must land even if the launcher and source pack are gone.");
        fixture.Source = new CompDecoyRucksack();
        fixture.Source.Props.decoyThingDef = decoyDef;
        fixture.Source.Props.lifetimeTicks = 600;
        fixture.decoyThingDef = null;
        fixture.Land();
        Check(((Thing_RucksackDecoy)GenSpawn.SpawnedThings.Last()).Lifetime == 600,
            "Legacy in-flight saves must fall back to the original pack's definition and lifetime.");
        fixture.Source.Active = flight;
        RucksackUtility.CanLand = false;
        int before = GenSpawn.SpawnedThings.Count;
        fixture.Land();
        Check(GenSpawn.SpawnedThings.Count == before && fixture.Source.Active == null,
            "Blocked landings must clear the source's active-flight reference.");
        RucksackUtility.CanLand = true;
        Check(Read(file).Contains("Scribe_Defs.Look(ref decoyThingDef") && Read(file).Contains("Scribe_Values.Look(ref decoyLifetimeTicks"),
            "In-flight definition and lifetime must survive save/load.");
    }

    private static void TestPassengerVisualRestoration()
    {
        dynamic fixture = Fixture("VisualRestoreFixture", """
            public static Dictionary<Pawn, CompMedicalCarryRucksack> mountedCompsByPassenger = new(), mountedCompsByCarrier = new();
            public static HashSet<Pawn> Following = new();
            public static void BeginPassengerVisualFollow(Pawn carrier, Pawn passenger) { Following.Add(passenger); }
            """ + Methods(UtilityFile, "RegisterMountedPassenger"));
        var method = ((object)fixture).GetType().GetMethod("RegisterMountedPassenger");
        Pawn passenger = new();
        CompMedicalCarryRucksack comp = new() { Wearer = new Pawn(), CarriedPawn = passenger };
        method.Invoke(null, new object[] { comp, passenger });
        var following = (HashSet<Pawn>)((object)fixture).GetType().GetField("Following").GetValue(null);
        Check(following.Contains(passenger), "Re-registering mounted pawns after load must recreate visual following.");
        following.Clear();
        comp.PassengerStored = true;
        method.Invoke(null, new object[] { comp, passenger });
        Check(following.Count == 0, "Stored off-map passengers must not create visual followers.");
    }
}
