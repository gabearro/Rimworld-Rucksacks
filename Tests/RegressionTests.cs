using System.Reflection;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using Verse;

internal static partial class RegressionTests
{
    private static readonly string Root = FindRoot();
    private static int assertions;

    private static void Main(string[] args)
    {
        if (args.Length != 0)
        {
            if (args.Length != 2 || args[0] != "--check-package")
                throw new ArgumentException("Expected --check-package <mod directory>.");
            CheckPackages(Path.GetFullPath(args[1]));
        }
        TestTargetRetention();
        TestApproachJobs();
        TestGridMovement();
        TestSupplyPolicies();
        TestCryoTicks();
        TestReloadTiming();
        TestEvacuation();
        TestDroneAttribution();
        TestDeploymentFixes();
        TestCombatAndAccountingFixes();
        TestSafetyAndRecoveryFixes();
        TestCombatBehaviorFixes();
        TestRecoveryBoundaryFixes();
        TestMedicalAndPackingFixes();
        TestNeedsAndReloadFixes();
        TestTurretRecoveryAndControlFixes();
        TestCaravanTraversalAndMendingFixes();
        TestNestedCarryAndDroneRecoveryFixes();
        TestCeOwnerAndPassengerReloadFixes();
        TestDroneEvacuationAndPassengerTransitions();
        TestCryoAndReloadConsistency();
        TestMountReloadAndRecoveryBoundaries();
        TestPassengerStorageAndWeaponTicks();
        TestDeploymentPassengerAndCaravanFixes();
        TestDetonationStasisAndRecoveryFixes();
        TestLocalization();
        Console.WriteLine($"Passed {assertions} regression assertions.");
    }

    private static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private static T EquipTestRucksack<T>(Pawn pawn, T comp) where T : ThingComp
    {
        Apparel apparel = comp.parent as Apparel ?? new Apparel();
        comp.parent = apparel;
        apparel.Components[typeof(T)] = comp;
        pawn.apparel.Wear(apparel);
        return comp;
    }

    private static string FindRoot()
    {
        DirectoryInfo directory = new(Directory.GetCurrentDirectory());
        while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "Source"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Run from the repository or Tests directory.");
    }

    private static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));
    private static SyntaxNode Parse(string path) => CSharpSyntaxTree.ParseText(Read(path)).GetRoot();

    private static string Methods(string path, params string[] names)
    {
        var methods = Parse(path).DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(method => names.Contains(method.Identifier.Text)).ToArray();
        Check(names.All(name => methods.Any(method => method.Identifier.Text == name)), $"Missing fixture methods in {path}");
        return string.Join("\n", methods.Select(method => method.WithModifiers(SyntaxFactory.TokenList(
            new[] { SyntaxFactory.Token(SyntaxKind.PublicKeyword) }.Concat(method.Modifiers.Where(
                modifier => modifier.IsKind(SyntaxKind.StaticKeyword))))).NormalizeWhitespace().ToFullString()));
    }

    private static dynamic Fixture(string name, string members, string baseType = "")
    {
        string code = "using System; using System.Collections.Generic; using System.Reflection; " +
            "using Verse; using Verse.AI; using RimWorld; using Rucksacks; using UnityEngine; public class " + name + baseType +
            " { " + members + " }";
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
            .Append(typeof(RegressionTests).Assembly.Location).Distinct().Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(name + Guid.NewGuid().ToString("N"),
            new[] { CSharpSyntaxTree.ParseText(code) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using MemoryStream stream = new();
        var result = compilation.Emit(stream);
        Check(result.Success, string.Join("\n", result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        return Activator.CreateInstance(Assembly.Load(stream.ToArray()).GetType(name));
    }

    private const string TurretFile = "Source/Comps/CompAutoTurretRucksack.cs";
    private const string UtilityFile = "Source/Utility/RucksackUtility.cs";
    private const string DroneFile = "Source/Buildings/Thing_KamikazeDrone.cs";

    private static void TestTargetRetention()
    {
        dynamic fixture = Fixture("TargetFixture", """
            public Thing forcedTarget, lockOnTarget, warmupTarget, lastAttackedTarget;
            public bool forcedTargetWasHostile;
            public int lockOnStartTick, warmupStartTick, warmupCompleteTick, lastAttackTargetTick, nextTargetScanTick;
            public CompProperties_AutoTurretRucksack Props = new();
            private static bool CanMountedTurretHitTarget(Pawn p, Thing_AutoTurretRucksackMount c, Verb v, Thing t, out string reason)
            { reason = null; return true; }
            """ + Methods(TurretFile, "ClearInvalidTrackedTargets", "CanRetainTrackedTarget", "ForcedTargetRequiresThreat",
                "CanShootTarget", "IsThreatTarget", "IsInVerbRange", "ClearForcedTarget", "ResetWarmup", "IsLockedOnTo"));
        Pawn wearer = new();
        Thing target = new() { Map = wearer.Map, Position = new IntVec3(5) };
        fixture.forcedTarget = target;
        fixture.lockOnTarget = target;
        fixture.warmupTarget = target;
        fixture.lockOnStartTick = 100;
        Find.TickManager.TicksGame = 160;
        fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
        Check(fixture.lockOnTarget == target && fixture.warmupTarget == target, "Forced neutral objects must retain both aiming phases.");
        Check(fixture.IsLockedOnTo(target), "Forced neutral lock-on must complete.");

        fixture.forcedTargetWasHostile = true;
        fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
        Check(fixture.forcedTarget == null && fixture.lockOnTarget == null && fixture.warmupTarget == null,
            "A previously hostile target must clear after hostility ends.");

        Pawn enemy = new() { Map = wearer.Map, IsHostile = true, Downed = true };
        fixture.forcedTarget = enemy;
        fixture.forcedTargetWasHostile = true;
        fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
        Check(fixture.forcedTarget == null, "Downed hostiles must clear.");

        fixture.forcedTarget = target;
        fixture.lockOnTarget = target;
        target.Position = new IntVec3(50);
        fixture.ClearInvalidTrackedTargets(wearer, null, new Verb(), 900f);
        Check(fixture.forcedTarget == null && fixture.lockOnTarget == null, "Out-of-range targets must clear.");

        string tick = Parse(TurretFile).DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(node => node.Identifier.Text == "NotifyWearerTick").ToString();
        Check(tick.IndexOf("ClearInvalidTrackedTargets", StringComparison.Ordinal) < tick.LastIndexOf("TickMountedGun", StringComparison.Ordinal) &&
            tick.Contains("ResetVerb(verb)"), "Invalid targets must cancel an active burst before the next shot ticks.");
    }

    private static void TestApproachJobs()
    {
        foreach (string file in new[] { "JobDriver_PackPortableShield.cs", "JobDriver_PackBreachingCharge.cs", "JobDriver_ArmBreachingCharge.cs" })
        {
            var method = Parse("Source/Jobs/" + file).DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Single(node => node.Identifier.Text == "MakeNewToils");
            var touchChecks = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(
                node => node.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.Text == "FailOnCannotTouch").ToArray();
            Check(touchChecks.Length > 0 && touchChecks.All(node =>
                ((MemberAccessExpressionSyntax)node.Expression).Expression is not ThisExpressionSyntax),
                $"{file} must check immediate touch only during the working toil.");
            Check(method.ToString().Contains("Toils_Goto.GotoThing"), $"{file} must approach its target.");
        }
    }

    private static void TestGridMovement()
    {
        dynamic turret = Fixture("TurretMovementFixture", "public Thing_AutoTurretRucksackMount turretMount; " +
            Methods(TurretFile, "MoveTurretMountTo"));
        Thing_AutoTurretRucksackMount mount = new();
        mount.Map.thingGrid.Register(mount);
        turret.turretMount = mount;
        turret.MoveTurretMountTo(new IntVec3(10), mount.Map);
        Check(mount.Map.thingGrid.Count(new IntVec3(0)) == 0 && mount.Map.thingGrid.Count(mount.Position) == 1,
            "Turret movement must leave exactly one destination entry.");
        mount.Map.thingGrid.Deregister(mount);
        Check(mount.Map.thingGrid.Count(mount.Position) == 0, "Turret despawn must leave no ghost entry.");

        dynamic drone = Fixture("DroneMovementFixture", "public Vector3 exactPosition; " + Methods(DroneFile, "MoveToCell"), " : Thing");
        Thing thing = (Thing)drone;
        thing.Map.thingGrid.Register(thing);
        drone.MoveToCell(new IntVec3(10));
        Check(thing.Map.thingGrid.Count(new IntVec3(0)) == 0 && thing.Map.thingGrid.Count(thing.Position) == 1,
            "Drone movement must leave exactly one destination entry.");
        thing.Map.thingGrid.Deregister(thing);
        Check(thing.Map.thingGrid.Count(thing.Position) == 0, "Drone despawn must leave no ghost entry.");
    }

    private static void TestSupplyPolicies()
    {
        dynamic policy = Fixture("SupplyFixture", Methods("Source/Utility/RucksackReloadPolicyUtility.cs",
            "CreateFilter", "IsDefaultMedicine", "IsMendingSupply", "IsDefaultMendingSupply", "IsPreferred"));
        Type type = ((object)policy).GetType();
        bool DefaultMedicine(ThingDef def) => (bool)type.GetMethod("IsDefaultMedicine").Invoke(null, new object[] { def });
        bool DefaultMending(ThingDef def) => (bool)type.GetMethod("IsDefaultMendingSupply").Invoke(null, new object[] { def });
        bool Preferred(Thing a, Thing b, Pawn p) => (bool)type.GetMethod("IsPreferred").Invoke(null, new object[] { a, b, p });
        Check(DefaultMedicine(new ThingDef { IsMedicine = true, Value = 6f }), "Herbal-price medicine should be enabled by default.");
        Check(DefaultMedicine(ThingDefOf.MedicineIndustrial), "Industrial medicine should be enabled by default.");
        Check(!DefaultMedicine(new ThingDef { IsMedicine = true, Value = 50f }), "Premium medicine must require opt-in.");
        Check(DefaultMending(ThingDefOf.Steel) && DefaultMending(ThingDefOf.Cloth), "Steel and cloth should be enabled by default.");
        Check(!DefaultMending(new ThingDef { defName = "Plasteel" }), "Premium mending supplies must require opt-in.");
        Pawn pawn = new();
        Thing cheap = new() { MarketValue = 1f, Position = new IntVec3(20) };
        Thing expensive = new() { MarketValue = 20f, InInventory = true };
        Check(Preferred(cheap, expensive, pawn), "Price must take precedence over distance.");
        Thing nearby = new() { MarketValue = 1f, Position = new IntVec3(1) };
        Check(Preferred(nearby, cheap, pawn), "Distance should break equal-price ties.");
        Check(!Preferred(null, cheap, pawn), "Unavailable supplies must not replace a valid selection.");
        foreach (string file in new[] { "CompMendingRucksack.cs", "CompTriageRucksack.cs" })
        {
            string code = Read("Source/Comps/" + file);
            Check(code.Contains("Scribe_Deep.Look(ref reloadFilter") && code.Contains("ReloadFilter.Allows("),
                $"{file} must persist and enforce the reload policy.");
        }
        Check(Read(UtilityFile).Contains("!comp.ReloadFilter.Allows(medicine)"), "Ordered triage reloads must enforce the policy.");
        foreach (string file in new[] { "WorkGiver_ReloadTriageRucksack.cs", "WorkGiver_ReloadMendingRucksack.cs" })
        {
            Check(!Read("Source/Jobs/" + file).Contains("AllDefsListForReading"), "Automatic work must use the ranked selector.");
            string code = Read("Source/Jobs/" + file);
            Check(code.Contains("Job NonScanJob") && code.Contains("IsInPawnInventory"),
                "Inventory reloads must not rely on the map scanner accepting unspawned things.");
        }
    }

    private static void TestCryoTicks()
    {
        Pawn pawn = new();
        Hediff disease = new() { def = new HediffDef() };
        Hediff stasis = new() { def = RucksackDefOf.Rucksack_CryoStasis };
        pawn.health.hediffSet.hediffs.AddRange(new[] { disease, stasis });
        Check(!Pawn_HealthTracker_HealthTick_CryoPatch.Prefix(pawn), "Frozen pawns must bypass ordinary health ticking.");
        Check(!Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 60), "Frozen pawns must bypass interval health ticking.");
        Check(stasis.TickCount == 1 && stasis.PostTickCount == 1 && stasis.IntervalCount == 60 && stasis.PostIntervalCount == 60,
            "Both thaw tick paths must continue exactly once.");
        Check(disease.TickCount == 0 && disease.IntervalCount == 0, "Other conditions must not progress during stasis.");
        stasis.ShouldRemove = true;
        Pawn_HealthTracker_HealthTick_CryoPatch.Prefix(pawn);
        Check(pawn.health.RemovalCount == 1, "Finished stasis must be removed once.");
        Check(Pawn_HealthTracker_HealthTick_CryoPatch.Prefix(pawn), "Normal health ticking must resume after thaw.");

        pawn.health.hediffSet.hediffs.Add(stasis);
        stasis.OnPostTick = () => pawn.health.RemoveHediff(stasis);
        Pawn_HealthTracker_HealthTick_CryoPatch.Prefix(pawn);
        Check(pawn.health.RemovalCount == 2, "A comp removing stasis must not cause double removal.");
    }

    private static void TestReloadTiming()
    {
        RucksackReloadTimer timer = new();
        Check(!timer.TryFinish(100, 300) && timer.TicksRemaining(100) == 300, "Reloading must start without completing instantly.");
        Check(!timer.TryFinish(399, 1), "Repeated polling must not shorten an active reload.");
        Scribe_Values.Loading = false;
        timer.ExposeData();
        RucksackReloadTimer restored = new();
        Scribe_Values.Loading = true;
        restored.ExposeData();
        Scribe_Values.Loading = false;
        Check(restored.TryFinish(400, 300) && !restored.Active, "Reload completion must survive save/load.");
        Check(!timer.TryFinish(100, 300), "An unfinished timer must remain pending.");
        timer.Reset();
        Check(!timer.Active && !timer.TryFinish(1000, 300), "Interrupted reloads must restart rather than complete for free.");

        string accessors = Parse(TurretFile).DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(node => node.Identifier.Text == "CombatExtendedAmmoAccessors")
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword)))
            .NormalizeWhitespace().ToFullString();
        dynamic fixture = Fixture("CeReloadFixture", """
            public FakeAmmoComp Ammo = new();
            public ThingWithComps mountedGun = new();
            public Thing parent = new();
            public int nextAmmoReloadTick;
            public RucksackReloadTimer ceReloadTimer = new();
            public bool manualCeReload;
            private static void RefreshCombatExtendedInventory(Pawn pawn) { }
            public CompProperties_AutoTurretRucksack Props = new();
            private static readonly BindingFlags InstancePublic = BindingFlags.Instance | BindingFlags.Public;
            private static readonly Dictionary<Type, CombatExtendedAmmoAccessors> ceAmmoAccessorsByType = new();
            private ThingComp TryGetCombatExtendedAmmoUser(ThingWithComps gun) => Ammo;
            private static void PrepareVerbs(CompEquippable comp, Thing caster) => comp.PrimaryVerb.caster = caster;
            private void ResetWarmup() { }
            """ + accessors + Methods(TurretFile, "TryEnsureCombatExtendedAmmoReady", "GetCombatExtendedAmmoAccessors"));
        Pawn wearer = new();
        Thing_AutoTurretRucksackMount caster = new();
        CompEquippable gunComp = fixture.mountedGun.Equippable;
        FakeAmmoComp ammo = fixture.Ammo;
        Find.TickManager.TicksGame = 100;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && ammo.Loads == 0, "CE ammo must not load at timer start.");
        Find.TickManager.TicksGame = 399;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && ammo.Loads == 0, "CE weapon must remain unavailable before reload completion.");
        Find.TickManager.TicksGame = 400;
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && ammo.Loads == 1, "CE ammo should load after its full duration.");
        Check(gunComp.PrimaryVerb.caster == caster, "CE reload must restore the hidden caster.");
        ammo.CanBeFiredNow = false;
        ammo.HasAmmo = false;
        ammo.UseAmmo = false;
        Find.TickManager.TicksGame = 1000;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster), "Ammo-disabled CE must still take time to reload.");
        Find.TickManager.TicksGame = 1300;
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && ammo.Loads == 2, "Ammo-disabled CE magazines must still refill.");

        ammo.CanBeFiredNow = false;
        gunComp.PrimaryVerb.verbProps = new FakeCeVerbProperties();
        DefDatabase<StatDef>.AllDefsListForReading = new()
        {
            new StatDef { defName = "ReloadTime" }, new StatDef { defName = "CE_RangedWeapon_ReloadFactor" },
            new StatDef { defName = "ReloadSpeed" }
        };
        ThingWithComps weapon = fixture.mountedGun;
        weapon.Stats["ReloadTime"] = 10f;
        weapon.Stats["CE_RangedWeapon_ReloadFactor"] = 2f;
        wearer.Stats["ReloadSpeed"] = 2f;
        Find.TickManager.TicksGame = 1600;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster), "Modified reload must start pending.");
        Find.TickManager.TicksGame = 2199;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster), "Equipment reload time and speed modifiers must be honored.");
        Find.TickManager.TicksGame = 2200;
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && ammo.Loads == 3, "Modified reload must complete at the expected deadline.");

        ammo.CanBeFiredNow = false;
        ammo.UseAmmo = true;
        ammo.HasAmmo = false;
        Find.TickManager.TicksGame = 2600;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && !fixture.ceReloadTimer.Active,
            "No ammunition must leave reload inactive without granting rounds.");
        ammo.HasAmmo = true;
        Find.TickManager.TicksGame = 2700;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster), "Ammunition arrival must start a full reload.");
        wearer.Downed = true;
        Find.TickManager.TicksGame = 2750;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && !fixture.ceReloadTimer.Active,
            "Downing must cancel an incomplete reload.");
        wearer.Downed = false;
        Find.TickManager.TicksGame = 3000;
        Check(!fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster), "Recovery must restart reload timing.");
        Find.TickManager.TicksGame = 3600;
        Check(fixture.TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster) && ammo.Loads == 4,
            "A restarted reload must complete once after its full duration.");
    }

    private static void TestEvacuation()
    {
        dynamic fixture = Fixture("EvacuationFixture", "private const float BreachingChargeEvacuationMargin = 0.5f; " +
            Methods(UtilityFile, "ShouldEvacuateFromBreachingCharge"));
        MethodInfo predicate = ((object)fixture).GetType().GetMethod("ShouldEvacuateFromBreachingCharge");
        Thing charge = new() { Faction = new Faction() };
        Pawn raider = new() { Faction = charge.Faction, Map = charge.Map };
        bool Evacuates(Pawn pawn, Pawn instigator = null) => (bool)predicate.Invoke(null, new object[] { pawn, charge, 5f, instigator });
        Check(Evacuates(raider, raider), "The hostile arming pawn must retreat.");
        Check(Evacuates(raider), "Nearby same-faction raiders must retreat on later evacuation ticks.");
        Pawn colonist = new() { Map = charge.Map, Faction = Faction.OfPlayer };
        Check(Evacuates(colonist), "Existing player-pawn protection must be preserved.");
        Pawn enemy = new() { Map = charge.Map, Faction = new Faction() };
        enemy.Faction.Enemies.Add(charge.Faction);
        Check(!Evacuates(enemy), "Unrelated hostile factions should not receive forced orders.");
        raider.Downed = true;
        Check(!Evacuates(raider, raider), "Downed pawns must not receive movement jobs.");
        raider.Downed = false;
        raider.Position = new IntVec3(20);
        Check(!Evacuates(raider, raider), "Safe pawns must not be interrupted.");
        Check(Read("Source/Comps/CompBreachingCharge.cs").Contains("Scribe_References.Look(ref armingPawn"), "Arming identity must survive save/load.");
    }

    private static void TestDroneAttribution()
    {
        var root = Parse(DroneFile);
        var blamedThing = root.DescendantNodes().OfType<VariableDeclaratorSyntax>().Single(node => node.Identifier.Text == "blamedThing");
        Check(blamedThing.Initializer.Value.ToString() == "(Thing)launcher ?? this", "Drone damage must belong to its launcher, not its victim or shooter.");
        var calls = root.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(node => node.Expression.ToString() == "DetonateNow");
        Check(calls.All(call => call.ArgumentList.Arguments.Count == 0), "Impact and shot-down paths must not pass victims as instigators.");
    }

    private static void TestLocalization()
    {
        string[] usedKeys = Directory.EnumerateFiles(Path.Combine(Root, "Source"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            .Where(call => call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.Text == "Translate" &&
                member.Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            .Select(call => ((LiteralExpressionSyntax)((MemberAccessExpressionSyntax)call.Expression).Expression).Token.ValueText)
            .Where(key => key.StartsWith("Rucksacks_", StringComparison.Ordinal)).Distinct().ToArray();
        foreach (string version in new[] { "1.6", "1.7" })
        {
            var entries = XDocument.Parse(Read(version + "/Languages/English/Keyed/Rucksacks.xml")).Root.Elements().ToArray();
            var keys = entries.Select(entry => entry.Name.LocalName).ToHashSet();
            Check(keys.Count == entries.Length, $"{version} must not contain duplicate localization keys.");
            Check(usedKeys.All(keys.Contains), $"{version} is missing translation keys: " + string.Join(", ", usedKeys.Where(key => !keys.Contains(key))));
            foreach (string key in new[] { "Rucksacks_ReloadSupplies", "Rucksacks_ReloadSuppliesDesc", "Rucksacks_ReloadSuppliesTitle",
                "Rucksacks_ReloadSupplyDisallowed", "Rucksacks_TurretStateReloading" })
                Check(keys.Contains(key), $"{version} is missing {key}.");
        }
    }
}
