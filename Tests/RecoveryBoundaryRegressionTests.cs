using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using UnityEngine;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestRecoveryBoundaryFixes()
    {
        TestThawExcludesVitalParts();
        TestUnreachableDroneRecovery();
        TestRangedDroneFragments();
        TestChargeFaction();
        TestShieldSelectionOwnership();
        TestRepackingForcedWear();
    }

    private static void TestThawExcludesVitalParts()
    {
        dynamic fixture = Fixture("SafeThawPartsFixture", """
            public Hediff parent;
            public CryoWakeProperties Props = new();
            """ + Methods("Source/Comps/HediffComp_CryoOnRemoved.cs", "ApplyWakeDamage", "GetExtremityParts", "IsPartPresent"));
        Pawn pawn = new();
        string[] names = { "Heart", "Brain", "Liver", "Torso", "GearOrgan", "HeartValve", "Finger", "Toe", "Ear", "Nose" };
        foreach (string name in names)
            pawn.health.hediffSet.Parts.Add(new BodyPartRecord { def = new BodyPartDef { defName = name } });
        fixture.parent = new Hediff { pawn = pawn };
        MethodInfo getParts = ((object)fixture).GetType().GetMethod("GetExtremityParts");
        var selected = (List<BodyPartRecord>)getParts.Invoke(null, new object[] { pawn });
        Check(selected.Count == 4 && selected.All(part => new[] { "Finger", "Toe", "Ear", "Nose" }.Contains(part.def.defName)),
            "Thaw candidates must be explicit extremities, never organs containing an extremity's name.");
        pawn.OnDamage = damage => { if (damage.HitPart.def.defName == "Heart") pawn.Dead = true; };
        fixture.ApplyWakeDamage();
        Check(!pawn.Dead && pawn.DamageEvents.Count == 4 && pawn.DamageEvents.All(damage => selected.Contains(damage.HitPart)),
            "Thaw must not hit the heart even when the heart precedes all real extremities in the body definition.");
        pawn.DamageEvents.Clear();
        pawn.health.hediffSet.Parts.RemoveAll(part => selected.Contains(part));
        fixture.ApplyWakeDamage();
        Check(pawn.DamageEvents.Count == 0 && !pawn.Dead, "A pawn with no eligible extremities must not receive vital-organ substitute damage.");
        pawn.health.hediffSet.Parts.Add(new BodyPartRecord { def = new BodyPartDef { defName = "EAR" } });
        Check(((List<BodyPartRecord>)getParts.Invoke(null, new object[] { pawn })).Count == 1,
            "Exact extremity matching must retain the previous case-insensitive behavior.");
    }

    private static dynamic MovingDroneFixture()
    {
        string launched = Parse(DroneFile).DescendantNodes().OfType<PropertyDeclarationSyntax>()
            .Single(property => property.Identifier.Text == "IsLaunched").ToString();
        return Fixture("DroneRecoveryFixture", """
            public Thing targetThing;
            public bool targetWasHostile, targetThreatTracked, detonating;
            public Vector3 exactPosition;
            public PawnPath currentPath;
            public IntVec3 nextPathCell = IntVec3.Invalid, pathTargetCell = IntVec3.Invalid;
            public int nextRepathTick;
            public float lastHeading;
            public CompProperties_KamikazeDrone DroneProps = new();
            private const int RepathIntervalTicks = 90;
            public bool Detonated;
            public int TargeterOpens;
            private void BeginTargetingAttack() { TargeterOpens++; }
            public override Vector3 DrawPos => exactPosition == Vector3.zero ? base.DrawPos : exactPosition;
            private void DetonateNow() { Detonated = true; }
            """ + launched + Methods(DroneFile, "MoveTowardTarget", "MoveToCell", "TryEnsurePathToTarget",
                "TryConsumeNextPathCell", "ReleasePath", "DroneTraverseParms", "CanMoveThroughPathCell", "CanMoveToPathCell",
                "ReachedTarget", "CanDetonateFromCurrentPosition", "DistanceToImpactTarget", "HasImpactLineOfSight",
                "DetonationFallbackRadius", "DistanceToTargetRect", "TryOrderAttackTarget", "CanAttackTarget",
                "IsActiveHostileTarget", "CanRetainAttackTarget", "StopAttack", "Tick", "GetGizmos"), " : Thing");
    }

    private static void TestUnreachableDroneRecovery()
    {
        Find.TickManager.TicksGame = 1000;
        dynamic fixture = MovingDroneFixture();
        Thing drone = (Thing)fixture;
        drone.Position = new IntVec3(5, 0, 5);
        Pawn target = new() { Map = drone.Map, Position = new IntVec3(5, 0, 10) };
        fixture.targetThing = target;
        PawnPath oldPath = new();
        oldPath.Nodes.Enqueue(drone.Position);
        oldPath.Nodes.Enqueue(new IntVec3(5, 0, 6));
        fixture.currentPath = oldPath;
        fixture.nextPathCell = new IntVec3(5, 0, 6);
        drone.Map.Edifices[new IntVec3(5, 0, 6)] = new Building_Door();
        drone.Map.reachability.Allowed = false;
        drone.Map.ClearSight = false;
        fixture.MoveTowardTarget();
        Check(!fixture.IsLaunched && fixture.targetThing == null && !fixture.Detonated && !drone.Destroyed,
            "A route lost behind a closed door must return the drone to idle without consuming or detonating it.");
        Check(drone.Position == new IntVec3(5, 0, 5) && oldPath.Releases == 1 && fixture.currentPath == null,
            "Aborting a blocked mission must release the path without teleporting to a neighboring cell.");
        for (int tick = 0; tick < 20; tick++)
            if (fixture.IsLaunched) fixture.MoveTowardTarget();
        Check(drone.Position == new IntVec3(5, 0, 5), "Idle drones must not oscillate outside an unreachable room.");
        drone.Map.reachability.Allowed = true;
        PawnPath reachable = new();
        reachable.Nodes.Enqueue(drone.Position);
        reachable.Nodes.Enqueue(new IntVec3(6, 0, 5));
        drone.Map.pathFinder.Next = reachable;
        Check(fixture.TryOrderAttackTarget(target, false) && fixture.IsLaunched,
            "An aborted mission must not prevent a new attack order after a route becomes available.");

        dynamic replan = MovingDroneFixture();
        Thing replanningDrone = (Thing)replan;
        replanningDrone.Position = new IntVec3(5, 0, 5);
        Pawn movingTarget = new() { Map = replanningDrone.Map, Position = new IntVec3(5, 0, 10) };
        replan.targetThing = movingTarget;
        replan.pathTargetCell = movingTarget.Position;
        PawnPath stale = new();
        stale.Nodes.Enqueue(replanningDrone.Position);
        stale.Nodes.Enqueue(new IntVec3(5, 0, 6));
        replan.currentPath = stale;
        replanningDrone.Map.Edifices[new IntVec3(5, 0, 6)] = new Building();
        replan.MoveTowardTarget();
        Check(replan.IsLaunched && stale.Releases == 1 && replan.currentPath == null,
            "A newly obstructed path node must allow the pathfinder to replan on the next tick.");
        PawnPath alternate = new();
        alternate.Nodes.Enqueue(replanningDrone.Position);
        alternate.Nodes.Enqueue(new IntVec3(6, 0, 5));
        replanningDrone.Map.pathFinder.Next = alternate;
        Vector3 before = replanningDrone.DrawPos;
        replan.MoveTowardTarget();
        float moved = (replanningDrone.DrawPos - before).magnitude;
        Check(replan.IsLaunched && replanningDrone.Map.pathFinder.Finds == 1 && moved > 0f && moved <= 0.1201f,
            "A valid alternate path must resume at normal drone speed rather than hopping a whole cell.");
        Check(replanningDrone.Position == new IntVec3(5, 0, 5), "Partial movement along a reroute must not prematurely change the logical cell.");

        dynamic blocked = MovingDroneFixture();
        Thing blockedDrone = (Thing)blocked;
        blockedDrone.Position = new IntVec3(5, 0, 5);
        blocked.targetThing = new Pawn { Map = blockedDrone.Map, Position = new IntVec3(5, 0, 10) };
        PawnPath blockedNodes = new();
        blockedNodes.Nodes.Enqueue(blockedDrone.Position);
        blockedNodes.Nodes.Enqueue(new IntVec3(5, 0, 6));
        blocked.currentPath = blockedNodes;
        blocked.pathTargetCell = ((Thing)blocked.targetThing).Position;
        blockedDrone.Map.Edifices[new IntVec3(5, 0, 6)] = new Building();
        blockedDrone.Map.reachability.Allowed = false;
        blockedDrone.Map.ClearSight = false;
        blocked.MoveTowardTarget();
        blocked.MoveTowardTarget();
        Check(!blocked.IsLaunched && !blocked.Detonated, "If replanning also fails, a blocked-node mission must promptly return to idle.");
    }

    private static void TestRangedDroneFragments()
    {
        dynamic fixture = Fixture("RangedFragmentsFixture", "public CompProperties_KamikazeDrone DroneProps = new(); " +
            Methods(DroneFile, "ApplyVanillaShrapnel"));
        Map map = new();
        IntVec3 origin = new(10, 0, 9);
        Pawn wearer = new() { Map = map, Position = new IntVec3(10, 0, 10) };
        Thing launcher = new() { Map = map, Position = new IntVec3(10, 0, 15) };
        map.mapPawns.AllPawnsSpawned.Add(wearer);
        fixture.ApplyVanillaShrapnel(origin, map, launcher, 3.1f);
        Check(wearer.DamageEvents.Count > 0 && wearer.DamageEvents.All(damage => damage.Def == DamageDefOf.Bullet && damage.Def.isRanged),
            "Vanilla drone fragments must use ranged damage so shield belts can intercept them.");
        DamageInfo fragment = wearer.DamageEvents[0];
        Check(fragment.Instigator == launcher && fragment.ArmorPenetration == 0.35f && Math.Abs(fragment.Angle) < 0.001f,
            "Ranged classification must retain launcher attribution, penetration, and the explosion-origin impact angle.");
        RucksackUtility.ShieldComp = new();
        float originalDamage = fragment.Amount;
        RucksackDamageUtility.TryMitigateBackShield(wearer, ref fragment);
        Check(Math.Abs(fragment.Amount - originalDamage * 0.45f) < 0.001f,
            "The actual emitted fragment must receive rear-shield mitigation even if the launcher stands in front.");
        Pawn passenger = new() { Map = map };
        RucksackUtility.MedicalComp = new() { Wearer = wearer, CarriedPawn = passenger };
        DamageInfo intercepted = wearer.DamageEvents[0];
        Check(RucksackDamageUtility.TryRedirectDamageToPassenger(wearer, ref intercepted, out _) && passenger.DamageEvents.Count == 1,
            "The actual emitted fragment must also qualify for passenger interception.");
        Check(Math.Abs(passenger.DamageEvents[0].Amount - originalDamage * 0.8f) < 0.001f &&
            Math.Abs(intercepted.Amount - originalDamage * 0.2f) < 0.001f,
            "Fragment interception must preserve the existing passenger/carrier damage split.");
        wearer.DamageEvents.Clear();
        map.ClearSight = false;
        fixture.ApplyVanillaShrapnel(origin, map, launcher, 3.1f);
        Check(wearer.DamageEvents.Count == 0, "Changing fragment damage classification must not allow fragments through solid cover.");
        RucksackUtility.ShieldComp = null;
        RucksackUtility.MedicalComp = null;
    }

    private static void TestChargeFaction()
    {
        object fixture = Fixture("ChargeFactionFixture", """
            private static bool CanDeployBreachingChargeAt(Thing target, IntVec3 cell, Map map, ThingDef def, out string reason)
            { reason = null; return true; }
            """ + Methods(UtilityFile, "DeployBreachingCharge", "CanUseWornRucksack"));
        var deploy = fixture.GetType().GetMethod("DeployBreachingCharge")
            .CreateDelegate<Func<Pawn, CompBreachingRucksack, Thing, IntVec3, Thing>>();
        foreach (bool canOwn in new[] { false, true })
        {
            Pawn wearer = new() { Faction = Faction.OfPlayer };
            Apparel pack = new();
            wearer.apparel.Wear(pack);
            Thing wall = new() { Map = wearer.Map };
            ThingWithComps charge = new();
            CompBreachingCharge deployed = new() { parent = charge };
            charge.Components[typeof(CompBreachingCharge)] = deployed;
            CompBreachingRucksack comp = new() { parent = pack };
            comp.DeployedThingDef = new ThingDef { CanHaveFaction = canOwn, Factory = () => charge };
            Thing result = deploy(wearer, comp, wall, wall.Position);
            Check(result == charge && charge.Spawned && deployed.TargetStructure == wall,
                "The breaching charge must be placed on its target regardless of faction support.");
            Check(charge.Faction == (canOwn ? wearer.Faction : null),
                "Only charge definitions that support factions can receive the wearer's faction.");
            GenSpawn.SpawnedThings.Remove(charge);
        }
    }

    private static void TestShieldSelectionOwnership()
    {
        dynamic fixture = Fixture("ShieldSelectionFixture", """
            private static bool CanDeployShieldAt(IntVec3 cell, Map map, ThingDef def, Rot4 rotation, out string reason)
            { reason = null; return true; }
            """ + Methods(UtilityFile, "DeployShield", "CanUseWornRucksack"));
        MethodInfo deploy = ((object)fixture).GetType().GetMethod("DeployShield");
        foreach (string scenario in new[] { "raider", "raiderSelected", "playerUnselected", "playerSelected", "otherMap", "noSelector" })
        {
            Pawn wearer = new() { Faction = scenario.StartsWith("raider", StringComparison.Ordinal) ? new Faction() : Faction.OfPlayer };
            Apparel apparel = new();
            wearer.apparel.Wear(apparel);
            CompPortableShieldRucksack comp = new() { parent = apparel };
            comp.Props.deployedThingDef = new ThingDef { Factory = () =>
            {
                Building_PortableShield shield = new();
                shield.Components[typeof(CompDeployedPortableShield)] = new CompDeployedPortableShield
                {
                    parent = shield,
                    props = new CompProperties_DeployedPortableShield { packedThingDef = new ThingDef() }
                };
                return shield;
            } };
            Find.CurrentMap = scenario == "otherMap" ? new Map() : wearer.Map;
            Selector selector = new();
            object prior = scenario is "playerSelected" or "otherMap" or "raiderSelected" ? wearer : new Pawn();
            selector.Select(prior);
            Find.Selector = scenario == "noSelector" ? null : selector;
            deploy.Invoke(null, new object[] { wearer, comp, new IntVec3(5), new Rot4() });
            Thing deployed = GenSpawn.SpawnedThings.Last();
            Check(deployed.Faction == wearer.Faction && apparel.holdingOwner != null && apparel.Wearer == null,
                $"{scenario}: guarding selection must not interfere with actual shield deployment.");
            if (scenario == "playerSelected")
                Check(selector.Clears == 1 && selector.Selected.SetEquals(new[] { deployed }),
                    "A selected player wearer on the current map should still hand selection to the deployed shield.");
            else
                Check(selector.Clears == 0 && selector.IsSelected(prior),
                    $"{scenario}: an unrelated or off-screen deployment must preserve the player's selection.");
        }
        Find.Selector = null;
        Find.CurrentMap = null;
    }

    private static void TestRepackingForcedWear()
    {
        foreach (string kind in new[] { "shield", "charge" })
        {
            dynamic fixture = Fixture("ForcedPackingFixture", """
                public Pawn pawn;
                public ThingWithComps TargetThingA;
                public bool WearAllowed = true;
                public int Failures;
                private bool CanWearWithoutReplacing(Apparel apparel) => WearAllowed;
                private void EndJobWith(JobCondition condition) { Failures++; }
                """ + (kind == "shield" ? Methods("Source/Jobs/JobDriver_PackPortableShield.cs", "PackShield") :
                    Methods("Source/Jobs/JobDriver_PackBreachingCharge.cs", "PackCharge", "GetChargeComp")));
            foreach (string destination in new[] { "originalWearer", "differentWearer", "inventory", "noOutfits", "legacy" })
            {
                Pawn originalWearer = new();
                Apparel apparel = new();
                originalWearer.apparel.Wear(apparel);
                originalWearer.outfits.forcedHandler.SetForced(apparel, true);
                ThingWithComps deployed;
                CompPackedRucksack comp;
                if (kind == "shield")
                {
                    deployed = new Building_PortableShield();
                    comp = new CompDeployedPortableShield
                    {
                        parent = deployed,
                        props = new CompProperties_DeployedPortableShield { packedThingDef = new ThingDef() }
                    };
                    deployed.Components[typeof(CompDeployedPortableShield)] = comp;
                }
                else
                {
                    deployed = new ThingWithComps();
                    comp = new CompBreachingCharge { parent = deployed };
                    deployed.Components[typeof(CompBreachingCharge)] = comp;
                }
                if (destination != "legacy")
                {
                    Check(comp.TryStorePackedApparel(apparel) && !originalWearer.outfits.forcedHandler.IsForced(apparel),
                        $"{kind}: deployment must exercise vanilla's clearing of forced wear when the item is removed.");
                }
                Pawn recipient = destination == "originalWearer" ? originalWearer : new Pawn();
                if (destination == "noOutfits") recipient.outfits = null;
                fixture.pawn = recipient;
                fixture.TargetThingA = deployed;
                fixture.WearAllowed = destination != "inventory";
                if (kind == "shield") fixture.PackShield(); else fixture.PackCharge();
                Check(fixture.Failures == 0 && deployed.Destroyed, $"{kind}/{destination}: packing should complete normally.");
                if (destination == "inventory")
                {
                    Check(recipient.inventory.innerContainer.Contains(apparel) && !recipient.outfits.forcedHandler.IsForced(apparel),
                        $"{kind}: packing into inventory must not force an item that is not being worn.");
                }
                else
                {
                    Apparel worn = recipient.apparel.WornApparel.Single();
                    Check((destination == "legacy" || worn == apparel) && !worn.Destroyed &&
                        (recipient.outfits == null || recipient.outfits.forcedHandler.IsForced(worn)),
                        $"{kind}/{destination}: packing-and-wearing must preserve the recovered item and behave like a manual forced Wear order.");
                }
            }
        }
    }
}
