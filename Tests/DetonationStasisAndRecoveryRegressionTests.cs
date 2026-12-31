using System.Xml.Linq;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestDetonationStasisAndRecoveryFixes()
    {
        TestSingleDroneDetonation();
        TestCryoGenePause();
        TestRecoveryEligibility();
        TestRecoveryJobBoundaries();
        TestShieldRecoveryMenu();
    }

    private static dynamic DroneDetonationFixture()
    {
        string kill = Methods(DroneFile, "Kill").Replace("public void Kill(", "public override void Kill(");
        return Fixture("DroneDetonationFixture", """
            public bool detonating;
            public Pawn launcher;
            public CompDroneRucksack Source;
            public CompProperties_KamikazeDrone DroneProps = new();
            public int ShrapnelCalls;
            public Thing ShrapnelInstigator;
            private CompDroneRucksack GetSourceComp() => Source;
            private float? DirectionForExplosion() => null;
            private void ApplyVanillaShrapnel(IntVec3 cell, Map map, Thing instigator, float radius)
            { ShrapnelCalls++; ShrapnelInstigator = instigator; }
            """ + kill + Methods(DroneFile, "DetonateNow"), " : DroneExplosionTestThing");
    }

    private static void TestSingleDroneDetonation()
    {
        RucksackUtility.UseCeExplosion = false;
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement explosiveDef = XDocument.Parse(Read(version + "/Defs/RucksackDefs.xml")).Root.Elements("ThingDef")
                .Single(def => (string)def.Element("defName") == "Rucksack_KamikazeDrone")
                .Element("comps").Elements("li").Single(comp => (string)comp.Attribute("Class") == "RimWorld.CompProperties_Explosive");
            float disableNativeDamageExplosion = (float?)explosiveDef.Element("chanceNeverExplodeFromDamage") ?? 0f;
            Check(disableNativeDamageExplosion == 1f && (bool)explosiveDef.Element("explodeOnKilled") == false,
                version + ": native damage and destruction hooks must not duplicate the drone-owned explosion.");
            foreach (string trigger in new[] { "lethalHit", "partialThenLethal", "impact", "directKill", "noLauncher", "fallback" })
            {
                dynamic fixture = DroneDetonationFixture();
                DroneExplosionTestThing drone = (DroneExplosionTestThing)fixture;
                Pawn launcher = new(), shooter = new();
                fixture.launcher = trigger == "noLauncher" ? null : launcher;
                CompDroneRucksack source = new() { ActiveDrone = drone };
                fixture.Source = source;
                drone.HitPoints = 45;
                CompExplosive explosive = new();
                explosive.Props.chanceNeverExplodeFromDamage = disableNativeDamageExplosion;
                explosive.Props.damageAmountBase = (int)explosiveDef.Element("damageAmountBase");
                explosive.Props.explosiveRadius = (float)explosiveDef.Element("explosiveRadius");
                if (trigger != "fallback") drone.Components[typeof(CompExplosive)] = explosive;
                GenExplosion.Blasts.Clear();
                if (trigger == "partialThenLethal")
                {
                    explosive.ApplyDamage(drone, new DamageInfo(DamageDefOf.Bullet, 5, 0, 0, shooter));
                    Check(!drone.Destroyed && GenExplosion.Blasts.Count == 0 && drone.HitPoints == 40,
                        "Nonlethal damage must not detonate the drone.");
                }
                if (trigger == "impact" || trigger == "fallback") fixture.DetonateNow();
                else if (trigger == "directKill") drone.Kill();
                else explosive.ApplyDamage(drone, new DamageInfo(DamageDefOf.Bullet, 45, 0, 0, shooter));

                Thing owner = trigger == "noLauncher" ? drone : launcher;
                Check(drone.Destroyed && GenExplosion.Blasts.Count == 1 && GenExplosion.Blasts[0].Instigator == owner,
                    version + "/" + trigger + ": exactly one blast must retain drone ownership, not blame the shooter.");
                Check(fixture.ShrapnelCalls == 1 && fixture.ShrapnelInstigator == owner && source.ActiveDrone == null,
                    "One detonation must apply shrapnel once and release the source backpack's active-drone reference.");
                Check(GenExplosion.Blasts[0].Ignored.Contains(drone), "The custom blast must not hit its own drone recursively.");
                fixture.DetonateNow();
                drone.Kill();
                Check(GenExplosion.Blasts.Count == 1 && fixture.ShrapnelCalls == 1, "Repeated death callbacks must not detonate again.");
            }
        }

        dynamic control = DroneDetonationFixture();
        CompExplosive legacyExplosive = new();
        ((Thing)control).Components[typeof(CompExplosive)] = legacyExplosive;
        GenExplosion.Blasts.Clear();
        legacyExplosive.ApplyDamage((DroneExplosionTestThing)control, new DamageInfo(DamageDefOf.Bullet, 100, 0, 0, new Pawn()));
        Check(GenExplosion.Blasts.Count == 2, "The engine-hook model must reproduce the original double-blast bug when the XML guard is absent.");

        dynamic ce = DroneDetonationFixture();
        Pawn ceLauncher = new();
        ce.launcher = ceLauncher;
        RucksackUtility.UseCeExplosion = true;
        RucksackUtility.CeExplosions = 0;
        GenExplosion.Blasts.Clear();
        ((DroneExplosionTestThing)ce).Kill();
        ce.DetonateNow();
        Check(RucksackUtility.CeExplosions == 1 && RucksackUtility.CeExplosionInstigator == ceLauncher &&
            GenExplosion.Blasts.Count == 0 && ce.ShrapnelCalls == 0 && ((Thing)ce).Destroyed,
            "Combat Extended must still own one explosion and its own fragments without a vanilla fallback blast.");
        RucksackUtility.UseCeExplosion = false;
        GenExplosion.Blasts.Clear();
    }

    private static void TestCryoGenePause()
    {
        foreach (bool spawned in new[] { true, false })
        foreach (float severity in new[] { 1f, 0.25f })
        {
            Pawn pawn = new() { Spawned = spawned };
            Hediff stasis = new() { def = RucksackDefOf.Rucksack_CryoStasis, Severity = severity };
            pawn.health.hediffSet.hediffs.Add(stasis);
            float hemogen = 0.8f;
            int geneHealingTicks = 0;
            Pawn_GeneTracker genes = new()
            {
                OnTick = () => geneHealingTicks++,
                OnInterval = delta => hemogen -= delta / 60000f
            };
            void TickGenes()
            {
                if (Pawn_GeneTracker_GeneTrackerTick_CryoPatch.Prefix(pawn)) genes.GeneTrackerTick();
                if (Pawn_GeneTracker_GeneTrackerTickInterval_CryoPatch.Prefix(pawn)) genes.GeneTrackerTickInterval(150);
            }
            for (int tick = 0; tick < 20; tick++)
            {
                TickGenes();
                Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 150);
            }
            Check(genes.Ticks == 0 && genes.IntervalTicks == 0 && geneHealingTicks == 0 && hemogen == 0.8f,
                $"Cryo {spawned}/{severity}: both gene tick paths must pause for map and traveling pawns, including thawing.");
            Check(stasis.IntervalCount == 3000 && stasis.PostIntervalCount == 3000,
                "Pausing genes must leave the independent thaw timer advancing.");
            stasis.ShouldRemove = true;
            Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 150);
            TickGenes();
            Check(genes.Ticks == 1 && genes.IntervalTicks == 150 && geneHealingTicks == 1 && hemogen < 0.8f,
                "Gene activity and hemogen consumption must resume after stasis ends, without catching up frozen time.");
        }
        foreach (Pawn pawn in new Pawn[] { null, new(), new() { health = null } })
            Check(Pawn_GeneTracker_GeneTrackerTick_CryoPatch.Prefix(pawn) &&
                Pawn_GeneTracker_GeneTrackerTickInterval_CryoPatch.Prefix(pawn),
                "Gene patches must allow normal processing when no stasis hediff exists.");
    }

    private static CompBreachingCharge RecoveryCharge(ThingWithComps parent)
    {
        string guards = Methods("Source/Comps/CompBreachingCharge.cs", "CanPack", "CanArm")
            .Replace("public bool CanPack(", "public override bool CanPack(")
            .Replace("public bool CanArm(", "public override bool CanArm(");
        CompBreachingCharge comp = (CompBreachingCharge)Fixture("RecoveryChargeFixture", guards, " : CompBreachingCharge");
        comp.parent = parent;
        parent.Components[typeof(CompBreachingCharge)] = comp;
        parent.Components[typeof(CompExplosive)] = new CompExplosive();
        return comp;
    }

    private static void TestRecoveryEligibility()
    {
        foreach (string kind in new[] { "shield", "charge" })
        foreach (string state in new[] { "friendly", "neutral", "factionless", "targetHostile", "pawnHostile", "bothHostile",
            "nullPawn", "dead", "downed", "mental", "unreachable", "destroyed", "despawned", "missingDef", "armed" })
        {
            Pawn pawn = new() { Faction = Faction.OfPlayer };
            ThingWithComps deployed = kind == "shield" ? new Building_PortableShield() : new ThingWithComps();
            deployed.Faction = state == "neutral" ? new Faction() : state == "factionless" ? null : Faction.OfPlayer;
            CompBreachingCharge charge = kind == "charge" ? RecoveryCharge(deployed) : null;
            CompDeployedPortableShield shield = kind == "shield" ? new()
            {
                parent = deployed,
                props = new CompProperties_DeployedPortableShield { packedThingDef = new ThingDef() }
            } : null;
            switch (state)
            {
                case "targetHostile": deployed.IsHostile = true; break;
                case "pawnHostile": pawn.IsHostile = true; break;
                case "bothHostile": deployed.IsHostile = pawn.IsHostile = true; break;
                case "nullPawn": pawn = null; break;
                case "dead": pawn.Dead = true; break;
                case "downed": pawn.Downed = true; break;
                case "mental": pawn.InMentalState = true; break;
                case "unreachable": pawn.Reachable = false; break;
                case "destroyed": deployed.Destroyed = true; break;
                case "despawned": deployed.Spawned = false; break;
                case "missingDef":
                    if (charge != null) charge.Props.packedThingDef = null;
                    else shield.Props.packedThingDef = null;
                    break;
                case "armed": if (charge != null) charge.IsArmed = true; break;
            }
            bool allowed = kind == "shield" ? shield.CanPack(pawn, out _) : charge.CanPack(pawn, out _);
            bool expected = state is "friendly" or "neutral" or "factionless" || kind == "shield" && state == "armed";
            Check(allowed == expected, kind + "/" + state + ": eligibility must retain friendly salvage but reject unsafe recovery.");
            if (charge != null && state is "friendly" or "neutral" or "factionless" or "targetHostile" or "pawnHostile" or "bothHostile")
                Check(charge.CanArm(pawn, out _) == expected,
                    state + ": hostile charges must not be usable through arming instead of packing.");
        }
    }

    private static void TestRecoveryJobBoundaries()
    {
        foreach (string kind in new[] { "shield", "charge", "arm" })
        foreach (string phase in new[] { "beforeStart", "duringApproach", "duringWait" })
        foreach (bool pawnTurnsHostile in new[] { false, true })
        {
            Pawn pawn = new() { Faction = Faction.OfPlayer };
            ThingWithComps deployed = kind == "shield" ? new Building_PortableShield() : new ThingWithComps();
            deployed.Map = pawn.Map;
            CompPackedRucksack comp;
            JobDriver driver;
            if (kind == "shield")
            {
                comp = new CompDeployedPortableShield
                {
                    parent = deployed,
                    props = new CompProperties_DeployedPortableShield { packedThingDef = new ThingDef() }
                };
                deployed.Components[typeof(CompDeployedPortableShield)] = comp;
                driver = new JobDriver_PackPortableShield();
            }
            else
            {
                comp = RecoveryCharge(deployed);
                driver = kind == "arm" ? new JobDriver_ArmBreachingCharge() : new JobDriver_PackBreachingCharge();
            }
            Apparel original = new() { def = new ThingDef { apparel = new ApparelProperties() } };
            Check(comp.TryStorePackedApparel(original), "Recovery setup must preserve the original backpack.");
            driver.pawn = pawn;
            driver.job = new Job { targetA = deployed };
            void BecomeHostile()
            {
                if (pawnTurnsHostile) pawn.IsHostile = true;
                else deployed.IsHostile = true;
            }
            if (phase == "beforeStart")
            {
                BecomeHostile();
                Check(!driver.TryMakePreToilReservations(false) && pawn.Map.reservationManager.Reservations.Count == 0,
                    kind + ": hostile jobs must be rejected before acquiring reservations.");
            }
            else
                Check(driver.TryMakePreToilReservations(false), "Friendly recovery must reserve normally.");

            List<Toil> toils = driver.BuildToils();
            Check(toils.Count == 3 && toils[1].Kind == "wait", "Recovery must retain its approach, timed work, and completion.");
            if (phase != "beforeStart")
            {
                Check(!driver.FailConditions.Any(test => test()), "Friendly jobs must initially remain valid.");
                BecomeHostile();
            }
            Check(driver.FailConditions.Any(test => test()), kind + "/" + phase + ": hostility changes must cancel the running job.");
            toils[^1].initAction();
            Check(driver.Failures == 1 && !deployed.Destroyed && comp.GetDirectlyHeldThings().Contains(original) &&
                original.Wearer == null && !pawn.inventory.innerContainer.Contains(original),
                "A stale final callback must not remove or transfer hostile equipment.");
            if (kind == "arm")
                Check(!((CompBreachingCharge)comp).IsArmed && ((CompBreachingCharge)comp).Arms == 0,
                    "A stale arming callback must not start a hostile charge's fuse.");

            deployed.IsHostile = pawn.IsHostile = false;
            toils[^1].initAction();
            Check(kind == "arm" ? ((CompBreachingCharge)comp).IsArmed : deployed.Destroyed && original.Wearer == pawn,
                "Once the deployment is no longer hostile, normal interaction must work again.");
        }
    }

    private static void TestShieldRecoveryMenu()
    {
        dynamic menu = Fixture("ShieldRecoveryMenuFixture", """
            private CompDeployedPortableShield DeployedComp => GetComp<CompDeployedPortableShield>();
            """ + Methods("Source/Buildings/Building_PortableShield.cs", "GetFloatMenuOptions"), " : RecoveryMenuTestThing");
        ThingWithComps deployed = (ThingWithComps)menu;
        deployed.Components[typeof(CompDeployedPortableShield)] = new CompDeployedPortableShield
        {
            parent = deployed,
            props = new CompProperties_DeployedPortableShield { packedThingDef = new ThingDef() }
        };
        Pawn pawn = new() { Faction = Faction.OfPlayer, Map = deployed.Map };
        FloatMenuOption[] Options() => ((IEnumerable<FloatMenuOption>)menu.GetFloatMenuOptions(pawn)).ToArray();
        FloatMenuOption friendly = Options().Single();
        Check(friendly.action != null, "A friendly shield must offer its normal packing action.");
        deployed.IsHostile = true;
        FloatMenuOption denied = Options().Single();
        Check(denied.action == null && denied.Label == "Rucksacks_CannotPackHostilePortableShield",
            "A hostile shield must expose a disabled localized menu entry, not a recovery action.");
        friendly.action();
        Check(pawn.jobs.Orders == 0, "A menu opened before relations change must revalidate on click.");
        deployed.IsHostile = false;
        friendly.action();
        Check(pawn.jobs.Orders == 1 && pawn.CurJobDef == RucksackDefOf.Rucksack_PackPortableShield &&
            pawn.CurJob.targetA.Thing == deployed, "A still-valid menu must create the ordinary packing job.");
    }
}
