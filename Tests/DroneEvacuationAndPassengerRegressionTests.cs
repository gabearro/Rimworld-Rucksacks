using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestDroneEvacuationAndPassengerTransitions()
    {
        TestDroneThreatTransitionsAndCommands();
        TestDroneThreatHistory();
        TestOverlappingChargeEvacuation();
        TestMountedPassengerRelationshipTransitions();
    }

    private static void TestDroneThreatTransitionsAndCommands()
    {
        dynamic fixture = MovingDroneFixture();
        Thing drone = fixture;
        drone.Faction = Faction.OfPlayer;
        drone.Position = new IntVec3(20, 0, 20);
        PawnPath Route()
        {
            PawnPath path = new();
            path.Nodes.Enqueue(drone.Position);
            path.Nodes.Enqueue(new IntVec3(21, 0, 20));
            drone.Map.pathFinder.Next = path;
            return path;
        }
        foreach (string invalid in new[] { "downed", "dead", "captured", "peace", "destroyed", "despawned", "otherMap", "fog" })
        {
            Thing target = invalid == "peace" ? new Building() : new Pawn();
            target.Map = drone.Map;
            target.Position = new IntVec3(25, 0, 20);
            target.IsHostile = true;
            PawnPath path = Route();
            Check(fixture.TryOrderAttackTarget(target, false) && fixture.targetWasHostile && fixture.targetThreatTracked,
                invalid + ": an attack must record its initially hostile origin.");
            switch (invalid)
            {
                case "downed": ((Pawn)target).Downed = true; target.Position = drone.Position; break;
                case "dead": ((Pawn)target).Dead = true; break;
                case "captured": ((Pawn)target).IsPrisonerOfColony = true; target.IsHostile = false; break;
                case "peace": target.IsHostile = false; break;
                case "destroyed": target.Destroyed = true; break;
                case "despawned": target.Spawned = false; break;
                case "otherMap": target.Map = new Map(); break;
                case "fog": drone.Map.Fog.Add(target.Position); break;
            }
            fixture.Tick();
            Check(!fixture.IsLaunched && fixture.targetThing == null && !fixture.Detonated && !drone.Destroyed &&
                path.Releases == 1 && fixture.currentPath == null && !fixture.nextPathCell.IsValid,
                invalid + ": a stale mission must stop and release its route before movement or impact detonation.");
            Check(!fixture.targetWasHostile && !fixture.targetThreatTracked, invalid + ": stopping must clear target history.");
            drone.Map.Fog.Clear();
        }

        Thing neutral = new() { Map = drone.Map, Position = new IntVec3(25, 0, 20) };
        PawnPath neutralPath = Route();
        Check(fixture.TryOrderAttackTarget(neutral, false) && fixture.CanRetainAttackTarget() && !fixture.targetWasHostile,
            "Forced attacks on neutral items must remain valid.");
        neutral.IsHostile = true;
        Check(fixture.CanRetainAttackTarget() && fixture.targetWasHostile, "A neutral target that becomes hostile must acquire threat tracking.");
        neutral.IsHostile = false;
        fixture.Tick();
        Check(!fixture.IsLaunched && neutralPath.Releases == 1, "Once hostile, a target must clear when hostility ends again.");

        Thing second = new Building { Map = drone.Map, Position = new IntVec3(26, 0, 20) };
        PawnPath firstRoute = Route();
        Check(fixture.TryOrderAttackTarget(neutral, false), "An idle drone must accept a fresh forced attack.");
        var commands = ((IEnumerable<Gizmo>)fixture.GetGizmos()).Cast<Command_Action>().ToArray();
        Command_Action attack = commands.Single(command => command.defaultLabel == "Rucksacks_AttackTarget");
        Command_Action stop = commands.Single(command => command.defaultLabel == "Rucksacks_StopDroneAttack");
        Check(attack.DisabledReason == null && stop.DisabledReason == null, "Launched player drones must expose enabled retarget and stop commands.");
        attack.action();
        Check(fixture.TargeterOpens == 1, "The attack command must still open targeting during an existing mission.");
        PawnPath secondRoute = Route();
        Check(fixture.TryOrderAttackTarget(second, false) && fixture.targetThing == second && firstRoute.Releases == 1,
            "Retargeting must replace the target and release the previous route.");
        stop.action();
        Check(!fixture.IsLaunched && !fixture.Detonated && drone.Spawned && !drone.Destroyed && secondRoute.Releases == 1,
            "Stop must leave the same reusable drone idle, without detonation or refunding another drone.");
        fixture.Tick();
        Check(secondRoute.Releases == 1 && ((IEnumerable<Gizmo>)fixture.GetGizmos()).Cast<Command_Action>()
            .All(command => command.defaultLabel != "Rucksacks_StopDroneAttack"), "Idle ticks must not release a pooled route twice or show an obsolete stop command.");
        Route();
        Check(fixture.TryOrderAttackTarget(neutral, false), "A stopped drone must be available for another mission.");
        fixture.detonating = true;
        fixture.StopAttack();
        Check(fixture.targetThing == neutral && !((IEnumerable<Gizmo>)fixture.GetGizmos()).Any(),
            "Stop and retarget must not interrupt an explosion already committed to detonation.");
        fixture.detonating = false;
        fixture.StopAttack();
        Pawn downed = new() { Map = drone.Map, Position = neutral.Position, IsHostile = true, Downed = true };
        Check(!fixture.TryOrderAttackTarget(downed, false), "A new order must not launch at an already downed hostile.");
        foreach (bool player in new[] { false, true })
        {
            drone.Faction = player ? Faction.OfPlayer : new Faction();
            downed.Downed = false;
            Route();
            Check(fixture.TryOrderAttackTarget(downed, false), "Both AI and player drones must accept active hostile targets.");
            downed.Downed = true;
            fixture.Tick();
            Check(!fixture.IsLaunched, "Threat-loss cleanup must apply to AI and player missions alike.");
        }
    }

    private static void TestDroneThreatHistory()
    {
        var saveStatements = Parse(DroneFile).DescendantNodes().OfType<ExpressionStatementSyntax>()
            .Where(statement => statement.Expression is InvocationExpressionSyntax call &&
                call.Expression.ToString() == "Scribe_Values.Look" &&
                call.ArgumentList.Arguments.Any(argument => argument.Expression.ToString() is "targetWasHostile" or "targetThreatTracked"));
        dynamic saved = Fixture("DroneThreatHistoryFixture", "public bool targetWasHostile, targetThreatTracked; public void Save() { " +
            string.Join("\n", saveStatements) + " }");
        foreach (bool wasHostile in new[] { false, true })
        {
            Scribe_Values.Data.Clear();
            Scribe_Values.Loading = false;
            saved.targetWasHostile = wasHostile;
            saved.targetThreatTracked = true;
            saved.Save();
            Check(Scribe_Values.Data.ContainsKey("targetWasHostile") && Scribe_Values.Data.ContainsKey("targetThreatTracked"),
                "Both target origin and known-history state must be serialized.");
            dynamic restored = MovingDroneFixture();
            Thing drone = restored;
            Thing target = new() { Map = drone.Map };
            restored.targetThing = target;
            saved.targetWasHostile = !wasHostile;
            saved.targetThreatTracked = false;
            Scribe_Values.Loading = true;
            saved.Save();
            restored.targetWasHostile = saved.targetWasHostile;
            restored.targetThreatTracked = saved.targetThreatTracked;
            Check(restored.CanRetainAttackTarget() == !wasHostile,
                "Save/load must preserve the difference between deliberate neutral attacks and former hostile targets.");
        }
        Scribe_Values.Loading = false;
        Scribe_Values.Data.Clear();
        foreach (string legacy in new[] { "pawn", "object", "hostileObject" })
        {
            dynamic restored = MovingDroneFixture();
            Thing drone = restored;
            Thing target = legacy == "pawn" ? new Pawn { IsPrisonerOfColony = true } : new Thing();
            target.Map = drone.Map;
            target.IsHostile = legacy == "hostileObject";
            restored.targetThing = target;
            Check(restored.CanRetainAttackTarget() == (legacy != "pawn") && restored.targetThreatTracked,
                legacy + ": missing legacy history must conservatively validate pawns while retaining neutral-object orders.");
            if (legacy == "hostileObject")
            {
                target.IsHostile = false;
                Check(!restored.CanRetainAttackTarget(), "A legacy hostile object must acquire persistent threat history.");
            }
        }
    }

    private static void TestOverlappingChargeEvacuation()
    {
        dynamic fixture = Fixture("OverlappingChargeFixture", """
            private const float BreachingChargeEvacuationMargin = 0.5f;
            private const float BreachingChargeSearchRadiusExtra = 16f;
            """ + Methods(UtilityFile, "EvacuatePawnsFromBlastRadius", "ShouldEvacuateFromBreachingCharge",
                "FindArmedBreachingCharges", "IsOutsideBreachingChargeBlastRadii", "ExistingGotoJobLeavesBlastRadius",
                "TryFindBreachingChargeEvacuationCell", "IsValidBreachingChargeEvacuationCell"));
        Type type = ((object)fixture).GetType();
        var collect = type.GetMethod("FindArmedBreachingCharges").CreateDelegate<Func<Map, List<CompBreachingCharge>>>();
        var outside = type.GetMethod("IsOutsideBreachingChargeBlastRadii")
            .CreateDelegate<Func<IntVec3, Thing, float, List<CompBreachingCharge>, bool>>();
        var valid = type.GetMethod("IsValidBreachingChargeEvacuationCell")
            .CreateDelegate<Func<Pawn, Thing, IntVec3, float, List<CompBreachingCharge>, bool>>();
        var evacuate = type.GetMethod("EvacuatePawnsFromBlastRadius").CreateDelegate<Action<Thing, float, Pawn>>();
        Map map = new();
        CompBreachingCharge Charge(IntVec3 cell, float radius = 5f)
        {
            ThingWithComps thing = new() { Map = map, Position = cell, Faction = new Faction() };
            CompBreachingCharge comp = new() { parent = thing, IsArmed = true };
            comp.Props.evacuationRadius = radius;
            thing.Components[typeof(CompBreachingCharge)] = comp;
            map.listerThings.All.Add(thing);
            return comp;
        }
        CompBreachingCharge first = Charge(new IntVec3(40, 0, 50));
        CompBreachingCharge second = Charge(new IntVec3(45, 0, 50));
        Pawn pawn = new() { Map = map, Position = new IntVec3(42, 0, 50), Faction = Faction.OfPlayer };
        map.mapPawns.AllPawnsSpawned.Add(pawn);
        var radial = GenRadial.Cells;
        GenRadial.Cells = EvacuationGridCells;
        List<CompBreachingCharge> hazards = collect(map);
        Check(hazards.Count == 2 && !outside(new IntVec3(46, 0, 50), first.parent, 5f, hazards),
            "A destination outside the current charge but inside another armed charge must be rejected.");
        second.Props.evacuationRadius = 10f;
        Check(!outside(new IntVec3(54, 0, 50), first.parent, 5f, collect(map)),
            "Other charges must use their own configured radius rather than the initiating charge's radius.");
        second.Props.evacuationRadius = 5f;
        Job unsafeGoto = new() { def = JobDefOf.Goto, targetA = new IntVec3(46, 0, 50) };
        pawn.jobs.curJob = unsafeGoto;
        evacuate(first.parent, 5f, null);
        Job escape = pawn.CurJob;
        IntVec3 destination = escape.targetA.Cell;
        Check(escape != unsafeGoto && outside(destination, first.parent, 5f, collect(map)) &&
            escape.targetC.Thing == first.parent && escape.playerForced && escape.locomotionUrgency == LocomotionUrgency.Sprint,
            "An unsafe existing goto must be replaced with sprinting movement outside all armed blast zones.");
        int starts = pawn.jobs.Starts;
        for (int tick = 0; tick < 10; tick++)
        {
            evacuate(second.parent, 5f, null);
            evacuate(first.parent, 5f, null);
        }
        Check(pawn.jobs.Starts == starts && pawn.CurJob == escape && pawn.CurJob.targetA.Cell == destination,
            "Overlapping charge pulses must share a safe destination without restarting or reversing the job.");
        CompBreachingCharge third = Charge(destination, 2f);
        evacuate(first.parent, 5f, null);
        Check(pawn.CurJob != escape && pawn.jobs.Starts == starts + 1 &&
            outside(pawn.CurJob.targetA.Cell, first.parent, 5f, collect(map)),
            "A newly armed charge covering an escape destination must cause one fresh shared-safe plan.");
        Job revised = pawn.CurJob;
        evacuate(second.parent, 5f, null);
        Check(pawn.CurJob == revised && pawn.jobs.Starts == starts + 1, "Other charges must retain the revised safe plan.");

        CompBreachingCharge ignored = Charge(new IntVec3(20, 0, 20), 50f);
        foreach (string state in new[] { "unarmed", "despawned", "destroyed", "otherMap" })
        {
            ignored.IsArmed = state != "unarmed";
            ignored.parent.Spawned = state != "despawned";
            ignored.parent.Destroyed = state == "destroyed";
            ignored.parent.Map = state == "otherMap" ? new Map() : map;
            Check(!collect(map).Contains(ignored), state + ": inactive or unavailable charges must not create phantom blast zones.");
        }
        ignored.IsArmed = false;
        ignored.parent.Spawned = true;
        ignored.parent.Destroyed = false;
        ignored.parent.Map = map;
        IntVec3 safe = new(20, 0, 20);
        Check(valid(pawn, first.parent, safe, 5f, collect(map)), "An unarmed charge must not block a safe escape destination.");
        map.Fog.Add(safe);
        Check(!valid(pawn, first.parent, safe, 5f, collect(map)), "Joint safety must not allow fogged destinations.");
        map.Fog.Clear();
        map.Unwalkable.Add(safe);
        Check(!valid(pawn, first.parent, safe, 5f, collect(map)), "Joint safety must retain standability checks.");
        map.Unwalkable.Clear();
        pawn.UnreachableCells.Add(safe);
        Check(!valid(pawn, first.parent, safe, 5f, collect(map)), "Joint safety must retain reachability checks.");
        pawn.UnreachableCells.Clear();
        pawn.Reachable = false;
        Job working = new() { def = new JobDef() };
        pawn.jobs.curJob = working;
        starts = pawn.jobs.Starts;
        int stops = pawn.pather.Stops;
        evacuate(first.parent, 5f, null);
        Check(pawn.CurJob == working && pawn.jobs.Starts == starts && pawn.pather.Stops == stops,
            "When no joint-safe cell is reachable, evacuation must not issue an unsafe fallback or repeatedly stop the pawn.");
        GenRadial.Cells = radial;
    }

    private static IEnumerable<IntVec3> EvacuationGridCells(IntVec3 center, float radius, bool useCenter)
    {
        int extent = (int)Math.Ceiling(radius);
        for (int x = Math.Max(0, center.x - extent); x <= Math.Min(99, center.x + extent); x++)
        for (int z = Math.Max(0, center.z - extent); z <= Math.Min(99, center.z + extent); z++)
        {
            IntVec3 cell = new(x, 0, z);
            if ((useCenter || cell != center) && cell.DistanceTo(center) <= radius) yield return cell;
        }
    }

    private static void TestMountedPassengerRelationshipTransitions()
    {
        const string carryFile = "Source/Comps/CompMedicalCarryRucksack.cs";
        dynamic fixture = Fixture("PassengerRelationshipFixture", """
            public Pawn carriedPawn;
            public bool passengerStored;
            public new bool HasPassenger => carriedPawn != null && !carriedPawn.Destroyed && !carriedPawn.Dead;
            public int Follows;
            private void KeepPassengerWithCarrier(Pawn pawn) { Follows++; }
            public static class RucksackUtility {
                public static readonly HashSet<Pawn> Mounted = new(), Visual = new(), Locks = new();
                public static bool IsPassengerMovementLocked(Pawn pawn) => Mounted.Contains(pawn) || Locks.Contains(pawn);
                public static CompMedicalCarryRucksack GetMedicalCarryComp(Pawn pawn) => null;
                public static bool TryGetActiveCarrierFlyer(Pawn pawn, out PawnFlyer flyer) { flyer = null; return false; }
                public static void MaintainCarrierFlyer(PawnFlyer flyer) { }
                public static void RegisterMountedPassenger(object comp, Pawn pawn) { Mounted.Add(pawn); Visual.Add(pawn); }
                public static void UnregisterMountedPassenger(object comp, Pawn pawn) { Mounted.Remove(pawn); }
                public static void EndPassengerVisualFollow(Pawn pawn) { Visual.Remove(pawn); }
                public static void EndStrapLock(Pawn carrier, Pawn pawn) { Locks.Remove(pawn); }
                public static IntVec3 FindReleaseCell(Pawn carrier) => new IntVec3(carrier.Position.x + 1, 0, carrier.Position.z);
            """ + Methods(UtilityFile, "ReleasePassengerCarriedJob", "WakeReleasedPassenger") + "}\n" +
            Methods(carryFile, "MaintainCarry", "ReleasePassenger", "AddCarrierHediff", "RemoveCarrierHediff"), " : CompMedicalCarryRucksack");
        Type utility = ((object)fixture).GetType().GetNestedType("RucksackUtility");
        var mounted = (HashSet<Pawn>)utility.GetField("Mounted").GetValue(null);
        var visual = (HashSet<Pawn>)utility.GetField("Visual").GetValue(null);
        var locks = (HashSet<Pawn>)utility.GetField("Locks").GetValue(null);
        foreach (string change in new[] { "berserk", "prisonBreak", "factionChange", "carrierFactionChange", "carrierMentalBreak",
            "ordinaryMentalState", "prisonerRecruited", "downedPrisoner", "prisonerWakesHostile", "storedPrisoner", "existingCombatJob" })
        {
            mounted.Clear(); visual.Clear(); locks.Clear();
            fixture.Follows = 0;
            fixture.passengerStored = false;
            Pawn carrier = new() { Faction = Faction.OfPlayer };
            Pawn passenger = new() { Map = carrier.Map, Faction = carrier.Faction };
            bool prisoner = change is "prisonBreak" or "prisonerRecruited" or "downedPrisoner" or "prisonerWakesHostile" or "storedPrisoner";
            if (prisoner)
            {
                passenger.Faction = new Faction();
                passenger.IsPrisonerOfColony = true;
            }
            if (change == "prisonerWakesHostile") { passenger.Downed = true; passenger.IsHostile = true; }
            fixture.Wearer = carrier;
            fixture.carriedPawn = passenger;
            passenger.jobs.curJob = new Job { def = RucksackDefOf.Rucksack_PassengerCarried, targetA = carrier };
            fixture.MaintainCarry();
            Check(fixture.Follows == 1 && mounted.Contains(passenger) && visual.Contains(passenger) &&
                carrier.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger),
                change + ": the initial ordinary carry must be preserved.");
            switch (change)
            {
                case "berserk": passenger.InMentalState = true; passenger.IsHostile = true; break;
                case "prisonBreak": passenger.IsHostile = true; break;
                case "factionChange": passenger.Faction = new Faction(); break;
                case "carrierFactionChange": carrier.Faction = new Faction(); break;
                case "carrierMentalBreak": carrier.InMentalState = true; break;
                case "ordinaryMentalState": passenger.InMentalState = true; break;
                case "prisonerRecruited": passenger.Faction = carrier.Faction; passenger.IsPrisonerOfColony = false; break;
                case "downedPrisoner": passenger.Downed = true; passenger.IsHostile = true; break;
                case "prisonerWakesHostile": passenger.Downed = false; break;
                case "storedPrisoner":
                    fixture.passengerStored = true;
                    carrier.Spawned = passenger.Spawned = false;
                    passenger.IsHostile = true;
                    fixture.MaintainCarry();
                    Check(fixture.carriedPawn == passenger && fixture.passengerStored && fixture.Follows == 1,
                        "Stored passengers must not be detached into an unavailable map while transported.");
                    carrier.Spawned = passenger.Spawned = true;
                    fixture.passengerStored = false;
                    break;
                case "existingCombatJob": passenger.IsHostile = true; passenger.jobs.curJob = new Job { def = JobDefOf.AttackStatic }; break;
            }
            bool retained = change is "ordinaryMentalState" or "prisonerRecruited" or "downedPrisoner";
            Job previousJob = passenger.CurJob;
            locks.Add(passenger);
            fixture.MaintainCarry();
            if (retained)
                Check(fixture.carriedPawn == passenger && fixture.Follows == 2 && mounted.Contains(passenger) && passenger.jobs.Overrides == 0,
                    change + ": nonviolent mental states, recruitment, and downed prisoners must retain valid carrying.");
            else
            {
                Check(fixture.carriedPawn == null && !mounted.Contains(passenger) && !visual.Contains(passenger) && !locks.Contains(passenger) &&
                    !carrier.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger),
                    change + ": release must clear the relationship, movement lock, visual state, and carrier penalty.");
                Check(passenger.jobs.Overrides == 1 && fixture.Follows == 1 && passenger.Teleports == 1 &&
                    (change == "existingCombatJob" ? passenger.CurJob == previousJob : passenger.CurJob == null),
                    change + ": release must stop only the carried wait job, restore normal job selection, and avoid restarting follow.");
                fixture.MaintainCarry();
                Check(passenger.jobs.Overrides == 1, change + ": subsequent maintenance must not repeat release or job selection.");
            }
        }
    }
}
