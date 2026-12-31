using System.Reflection;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestNestedCarryAndDroneRecoveryFixes()
    {
        TestNestedMedicalCarryGuards();
        TestHostileIdleDroneRecovery();
        TestFallbackChargePacking();
    }

    private static void TestNestedMedicalCarryGuards()
    {
        dynamic fixture = Fixture("NestedMedicalCarryFixture", """
            public static readonly Dictionary<Pawn, Pawn> strapLockCarriersByPassenger = new();
            public static readonly HashSet<Pawn> Mounted = new();
            private static bool IsBeingCarried(Pawn pawn) => Mounted.Contains(pawn);
            private static CompMedicalCarryRucksack GetMedicalCarryComp(Pawn pawn) => RucksackUtility.GetMedicalCarryComp(pawn);
            private static void StartPassengerCarriedJob(Pawn carrier, Pawn passenger) { throw new Exception("Unexpected strap lock"); }
            """ + Methods(UtilityFile, "CanStrapPawn", "TraceCanStrapRejected", "IsColonyPrisoner", "TryGetStrapLockCarrier", "BeginStrapLock"));
        Type type = ((object)fixture).GetType();
        var canStrap = type.GetMethod("CanStrapPawn");
        var begin = type.GetMethod("BeginStrapLock").CreateDelegate<Action<Pawn, Pawn>>();
        var mounted = (HashSet<Pawn>)type.GetField("Mounted").GetValue(null);
        var locks = (Dictionary<Pawn, Pawn>)type.GetField("strapLockCarriersByPassenger").GetValue(null);
        Pawn outer = new() { Faction = Faction.OfPlayer };
        Pawn inner = new() { Map = outer.Map, Faction = outer.Faction };
        Pawn passenger = new() { Map = outer.Map, Faction = outer.Faction };
        CompMedicalCarryRucksack outerComp = new() { Wearer = outer };
        CompMedicalCarryRucksack innerComp = new() { Wearer = inner, CarriedPawn = passenger };
        RucksackUtility.MedicalComps[outer] = outerComp;
        RucksackUtility.MedicalComps[inner] = innerComp;
        bool Allowed(string expectedReason = null)
        {
            object[] args = { outer, inner, null };
            bool result = (bool)canStrap.Invoke(null, args);
            Check((string)args[2] == expectedReason, "Nested-carry validation must return the specific localized reason.");
            return result;
        }
        Check(!Allowed("Rucksacks_PassengerAlreadyCarrying"), "A carrier with a passenger must not become another carrier's passenger.");
        begin(outer, inner);
        Check(locks.Count == 0 && inner.pather.Stops == 0 && innerComp.CarriedPawn == passenger,
            "Rejecting a nested strap must not lock the target or detach their original passenger.");
        innerComp.CarriedPawn = null;
        Check(Allowed(), "A passenger may wear an empty medical pack.");
        mounted.Add(outer);
        Check(!Allowed("Rucksacks_MountedCarrierCannotStrap"), "An already mounted passenger must not initiate another carry.");
        mounted.Clear();
        locks[outer] = passenger;
        Check(!Allowed("Rucksacks_MountedCarrierCannotStrap"), "A pawn being strapped must not initiate a conflicting carry.");
        locks.Clear();
        Check(Allowed(), "Validation must recover after an interrupted lock is removed.");
        innerComp.CarriedPawn = passenger;
        begin(outer, inner);
        Check(locks.Count == 0, "Contact-time validation must catch a passenger acquired after the initial order.");

        dynamic legacy = Fixture("LegacyNestedCarryFixture", """
            public Pawn carriedPawn;
            public bool passengerStored;
            public new bool HasPassenger => carriedPawn != null;
            public int Releases, Follows;
            private void ReleasePassenger(Pawn carrier, bool forced) { Releases++; carriedPawn = null; }
            private static void RemoveCarrierHediff(Pawn pawn) { }
            private static void AddCarrierHediff(Pawn pawn) { }
            private void KeepPassengerWithCarrier(Pawn pawn) { Follows++; }
            """ + Methods("Source/Comps/CompMedicalCarryRucksack.cs", "MaintainCarry"), " : CompMedicalCarryRucksack");
        legacy.Wearer = outer;
        legacy.carriedPawn = inner;
        legacy.MaintainCarry();
        Check(legacy.Releases == 1 && legacy.carriedPawn == null && innerComp.CarriedPawn == passenger,
            "Legacy chains must release the outer mount while preserving the original inner carrier/passenger pair.");
        innerComp.CarriedPawn = null;
        legacy.carriedPawn = inner;
        legacy.MaintainCarry();
        Check(legacy.Releases == 1 && legacy.Follows == 1, "Ordinary single-passenger carrying must continue normally.");
        legacy.passengerStored = true;
        innerComp.CarriedPawn = passenger;
        legacy.MaintainCarry();
        Check(legacy.Releases == 1, "Stored passengers must not be released into an unavailable map during transport.");
        RucksackUtility.MedicalComps.Clear();
    }

    private static void TestHostileIdleDroneRecovery()
    {
        dynamic fixture = Fixture("HostileDroneRecoveryFixture", """
            private const int HostileRucksackAiIntervalTicks = 120;
            public static Pawn Enemy;
            public static bool DeployCellValid = true;
            public static int DeploymentSearches;
            private static CompAutoTurretRucksack GetAutoTurretRucksackComp(Pawn pawn) => null;
            private static CompDroneRucksack GetDroneRucksackComp(Pawn pawn) => RucksackUtility.DroneComp;
            private static bool TryFindNearbyRucksackEnemy(Pawn pawn, float radius, out Pawn enemy) { enemy = Enemy; return enemy != null; }
            private static bool TryFindHostileDroneDeployCell(Pawn pawn, Pawn enemy, CompDroneRucksack comp, out IntVec3 cell)
            { DeploymentSearches++; cell = new IntVec3(2); return DeployCellValid; }
            private static bool TryStartHostileDecoyLaunch(Pawn pawn, Pawn enemy) => false;
            private static bool TryStartHostileShieldDeploy(Pawn pawn, Pawn enemy) => false;
            private static bool TryStartHostileBreachingCharge(Pawn pawn) => false;
            """ + Methods(UtilityFile, "MaintainHostileRucksackAI", "TryStartHostileDroneAction", "IsHostileRucksackUser", "IsRucksackSafetyMovement"));
        Type type = ((object)fixture).GetType();
        void Set(string name, object value) => type.GetField(name).SetValue(null, value);
        void Run(Pawn pawn) => type.GetMethod("MaintainHostileRucksackAI").Invoke(null, new object[] { pawn });
        Pawn raider = new() { Faction = new Faction(), IsHostile = true };
        Pawn enemy = new() { Map = raider.Map, IsHostile = true, Faction = Faction.OfPlayer };
        CompDroneRucksack comp = new() { DronesRemaining = 2 };
        RucksackUtility.DroneComp = comp;
        Thing_KamikazeDrone drone = new() { Map = raider.Map, Faction = raider.Faction };
        comp.ActiveDrone = drone;
        Find.TickManager.TicksGame = 120;
        Set("Enemy", enemy);
        Run(raider);
        Check(drone.IsLaunched && drone.AttackTarget == enemy && drone.AttackOrders == 1 && raider.jobs.Orders == 0 && comp.DronesRemaining == 2,
            "An idle deployed drone must retarget without consuming another drone or interrupting the carrier's current job.");
        Run(raider);
        Check(drone.AttackOrders == 1 && raider.jobs.Orders == 0, "An active mission must not be restarted or recalled.");
        drone.IsLaunched = false;
        drone.CanAttack = false;
        Run(raider);
        Job pack = raider.CurJob;
        Check(pack.def == RucksackDefOf.Rucksack_PackKamikazeDrone && pack.targetA.Thing == drone &&
            !pack.playerForced && pack.expiryInterval == 900 && pack.checkOverrideOnExpire,
            "If retargeting fails, AI must order the normal bounded packing job without claiming a player-forced command.");
        int orders = raider.jobs.Orders;
        Run(raider);
        Check(ReferenceEquals(pack, raider.CurJob) && raider.jobs.Orders == orders,
            "Subsequent AI ticks must not restart a packing job before it completes.");
        raider.jobs.curJob = null;
        Set("Enemy", null);
        Run(raider);
        Check(raider.CurJobDef == RucksackDefOf.Rucksack_PackKamikazeDrone, "Idle drones must also be recoverable after all nearby enemies disappear.");

        foreach (string blocked in new[] { "unreachable", "reserved", "otherMap", "otherFaction", "busy", "cannotPack" })
        {
            raider.jobs.curJob = null;
            raider.Reachable = blocked != "unreachable";
            raider.Reservable = blocked != "reserved";
            drone.Map = blocked == "otherMap" ? new Map() : raider.Map;
            drone.Faction = blocked == "otherFaction" ? Faction.OfPlayer : raider.Faction;
            drone.IsLaunched = blocked == "busy";
            drone.CanPack = blocked != "cannotPack";
            int before = raider.jobs.Orders;
            Run(raider);
            Check(raider.jobs.Orders == before, $"{blocked}: no invalid recovery job may be created.");
        }
        raider.Reachable = raider.Reservable = true;
        drone.Map = raider.Map;
        drone.Faction = raider.Faction;
        drone.IsLaunched = false;
        drone.CanAttack = drone.CanPack = true;
        Set("Enemy", enemy);
        foreach (string safety in new[] { "flee", "exitJob", "exitDuty", "evacuation", "downed", "mentalState", "player" })
        {
            raider.jobs.curJob = new Job { def = JobDefOf.Goto, exitMapOnArrival = safety == "exitJob" };
            if (safety == "flee") raider.jobs.curJob.def = JobDefOf.Flee;
            if (safety == "evacuation")
            {
                Thing charge = new();
                charge.Components[typeof(CompBreachingCharge)] = new CompBreachingCharge();
                raider.jobs.curJob.targetC = charge;
            }
            raider.mindState.duty = safety == "exitDuty" ? new PawnDuty { def = DutyDefOf.ExitMapBest } : null;
            raider.Downed = safety == "downed";
            raider.InMentalState = safety == "mentalState";
            Faction faction = raider.Faction;
            if (safety == "player") raider.Faction = Faction.OfPlayer;
            Job original = raider.CurJob;
            int before = drone.AttackOrders;
            Run(raider);
            Check(ReferenceEquals(original, raider.CurJob) && drone.AttackOrders == before,
                $"{safety}: idle drone management must preserve safety movement and player control.");
            raider.Faction = faction;
        }
        raider.Downed = raider.InMentalState = false;
        raider.mindState.duty = null;
        raider.jobs.curJob = null;
        comp.ActiveDrone = null;
        Set("Enemy", null);
        Run(raider);
        Check(raider.CurJob == null && (int)type.GetField("DeploymentSearches").GetValue(null) == 0,
            "An undeployed pack must not create a drone or search placement cells without an enemy.");
        Set("Enemy", enemy);
        Run(raider);
        Check(raider.CurJobDef == RucksackDefOf.Rucksack_DeployDrone && raider.CurJob.targetB.Thing == enemy,
            "Ordinary deployment must resume after the active drone is packed or destroyed.");

        foreach (bool player in new[] { false, true })
        {
            dynamic recovery = Fixture("DronePackCompletionFixture", """
                public bool packingAway;
                private bool CanPackInto(Pawn pawn, out string reason) { reason = null; return true; }
                private CompDroneRucksack GetSourceComp() => RucksackUtility.DroneComp;
                """ + Methods(DroneFile, "PackInto"), " : ThingWithComps");
            Thing packedDrone = recovery;
            comp.ActiveDrone = packedDrone;
            comp.DronesRemaining = 2;
            Pawn packer = player ? new Pawn { Faction = Faction.OfPlayer } : raider;
            int notifications = Messages.PositiveMessages;
            Check(recovery.PackInto(packer) && packedDrone.Destroyed && comp.ActiveDrone == null && comp.DronesRemaining == 3,
                "Completing the normal packing mutation must restore one drone and clear the deployed-drone reference.");
            Check(comp.CanDeploy(out _) && !comp.CanReload,
                "A recovered full magazine must allow deployment again without requiring an unnecessary reload pod.");
            Check(Messages.PositiveMessages == notifications + (player ? 1 : 0),
                "Raider recovery must not emit player success messages, while manual player packing retains its notification.");
        }
        RucksackUtility.DroneComp = null;
        Find.TickManager.TicksGame = 0;
    }

    private static void TestFallbackChargePacking()
    {
        var initializer = Parse("Source/Defs/BreachingChargeThingDefUtility.cs").DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(method => method.Identifier.Text == "MakeFallbackDef").DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
            .Single(creation => creation.Type.ToString() == "CompProperties_BreachingCharge");
        dynamic fixture = Fixture("FallbackChargePackingFixture", """
            private const int CountdownTicks = 300;
            private const float EvacuationRadius = 5f;
            public static CompProperties_BreachingCharge MakeProps() =>
            """ + initializer + ";\n" + """
            public CompProperties_BreachingCharge Props;
            public ThingWithComps parent;
            public bool IsArmed;
            """ + Methods("Source/Comps/CompBreachingCharge.cs", "CanPack"));
        var make = ((object)fixture).GetType().GetMethod("MakeProps").CreateDelegate<Func<CompProperties_BreachingCharge>>();
        ThingDef packedDef = new() { defName = "Rucksack_Breaching", apparel = new ApparelProperties() };
        var previousDefs = DefDatabase<ThingDef>.AllDefsListForReading;
        DefDatabase<ThingDef>.AllDefsListForReading = new() { packedDef };
        CompProperties_BreachingCharge props = make();
        fixture.Props = props;
        fixture.parent = new ThingWithComps();
        Pawn pawn = new() { Map = ((ThingWithComps)fixture.parent).Map };
        string reason;
        Check(props.packedThingDef == packedDef && fixture.CanPack(pawn, out reason),
            "Generated fallback charges must resolve the actual breaching pack definition and permit normal recovery.");
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement xml = XDocument.Parse(Read(version + "/Defs/RucksackDefs.xml")).Root.Elements("ThingDef")
                .Single(def => (string)def.Element("defName") == "Rucksack_DeployedBreachingCharge")
                .Element("comps").Elements("li").Single(comp => (string)comp.Attribute("Class") == "Rucksacks.CompProperties_BreachingCharge");
            Check((string)xml.Element("packedThingDef") == props.packedThingDef.defName &&
                (int)xml.Element("packTicks") == props.packTicks && (int)xml.Element("armTicks") == props.armTicks &&
                (int)xml.Element("countdownTicks") == props.countdownTicks && (float)xml.Element("evacuationRadius") == props.evacuationRadius,
                $"{version}: fallback recovery and arming settings must match the XML definition.");
        }
        CompBreachingCharge deployed = new() { parent = fixture.parent };
        deployed.Props.packedThingDef = props.packedThingDef;
        Apparel original = new() { def = packedDef };
        Check(deployed.TryStorePackedApparel(original) && ReferenceEquals(deployed.TakePackedApparel(props.packedThingDef), original),
            "Fallback recovery must return the retained original apparel, not replace it with a newly generated pack.");
        fixture.IsArmed = true;
        Check(!fixture.CanPack(pawn, out reason) && reason == "Rucksacks_BreachingChargeArmed",
            "Generated charges must remain impossible to pack after arming.");
        fixture.IsArmed = false;
        pawn.Reachable = false;
        Check(!fixture.CanPack(pawn, out reason), "Fallback packing must still honor reachability.");
        DefDatabase<ThingDef>.AllDefsListForReading = new();
        fixture.Props = make();
        Check(!fixture.CanPack(pawn, out reason) && reason == "Rucksacks_BreachingChargeMissingPackedDef",
            "A genuinely missing packed apparel definition must fail safely rather than invent an item.");
        DefDatabase<ThingDef>.AllDefsListForReading = previousDefs;
    }
}
