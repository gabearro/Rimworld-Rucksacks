using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using RimWorld.Planet;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestCaravanTraversalAndMendingFixes()
    {
        TestMedicalCaravanEntry();
        TestDronePassableCover();
        TestSharedMendingCooldown();
        TestRemainingLocalizedControls();
    }

    private static void TestMedicalCaravanEntry()
    {
        foreach (string order in new[] { "carrierOnly", "carrierFirst", "passengerFirst", "occupiedHands", "carriedPawn" })
        foreach (bool register in new[] { false, true })
        {
            Pawn carrier = new(), passenger = new();
            passenger.Map = carrier.Map;
            CompMedicalCarryRucksack comp = new() { Wearer = carrier, CarriedPawn = passenger };
            RucksackUtility.MedicalComp = comp;
            carrier.health.hediffSet.hediffs.Add(new Hediff { def = RucksackDefOf.Rucksack_CarryingPassenger });
            Caravan caravan = new();
            caravan.DuringDespawn = pawn =>
            {
                if (pawn != carrier || pawn.carryTracker.CarriedThing != null) return;
                passenger.Spawned = false;
                passenger.Map = null;
                pawn.carryTracker.innerContainer.TryAddOrTransfer(passenger, false);
                comp.PassengerStored = true;
            };
            Thing cargo = order == "carriedPawn" ? new Pawn { Spawned = false, Map = null } : new Thing();
            if (order is "occupiedHands" or "carriedPawn") carrier.carryTracker.innerContainer.TryAddOrTransfer(cargo, false);
            Pawn[] selected = order switch
            {
                "carrierFirst" => new[] { carrier, passenger },
                "passengerFirst" => new[] { passenger, carrier },
                _ => new[] { carrier }
            };
            foreach (Pawn pawn in selected)
                if (!caravan.ContainsPawn(pawn)) caravan.AddPawn(pawn, register);

            Check(caravan.ContainsPawn(carrier) && caravan.ContainsPawn(passenger) && caravan.contents.Count == (order == "carriedPawn" ? 3 : 2),
                $"{order}/{register}: both medical passengers and carriers must become ordinary caravan members exactly once.");
            Check(passenger.holdingOwner == caravan.contents && !carrier.carryTracker.innerContainer.Contains(passenger),
                $"{order}/{register}: the passenger must not remain in hands where ExitMap would remove them.");
            Check(!comp.HasPassenger && !comp.PassengerStored && comp.CaravanJoins == 1 &&
                !carrier.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CarryingPassenger),
                $"{order}/{register}: only a successful transfer may finish unstrapping and clear the carrying penalty.");
            Check(passenger.WorldPawn == register && caravan.RejectedAdds == 0,
                $"{order}/{register}: preserve native world-registration timing without double-add ownership errors.");
            if (order == "occupiedHands")
                Check(carrier.carryTracker.CarriedThing == cargo, "Caravan transfer must not overwrite unrelated hand-carried cargo.");
            if (order == "carriedPawn")
                Check(caravan.ContainsPawn((Pawn)cargo) && carrier.carryTracker.CarriedThing == null,
                    "Vanilla hand-carried pawns must join the roster alongside medical passengers, without restoring either to hands.");
            foreach (Pawn pawn in caravan.contents.Cast<Pawn>()) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
            Check(passenger.WorldPawn, "Deferred native registration must include passengers added outside the original selected list.");
        }

        foreach (bool stored in new[] { false, true })
        {
            Pawn carrier = new() { Spawned = false, Map = null }, passenger = new();
            Caravan caravan = new();
            caravan.contents.TryAdd(carrier);
            carrier.Caravan = caravan;
            Map originalMap = passenger.Map;
            if (stored)
            {
                passenger.Spawned = false;
                passenger.Map = null;
                carrier.carryTracker.innerContainer.TryAddOrTransfer(passenger, false);
            }
            CompMedicalCarryRucksack comp = new() { Wearer = carrier, CarriedPawn = passenger, PassengerStored = stored };
            RucksackUtility.MedicalComp = comp;
            caravan.RejectPawns.Add(passenger);
            RucksackPassengerCaravanUtility.NotifyCarrierJoinedCaravan(caravan, carrier, true);
            Check(comp.HasPassenger && comp.PassengerStored == stored && comp.CaravanJoins == 0 && !passenger.WorldPawn,
                "A rejected caravan add must retain the mounted relationship and must not register or release an unowned passenger.");
            Check(stored ? passenger.holdingOwner == carrier.carryTracker.innerContainer : passenger.Spawned && passenger.Map == originalMap,
                "A rejected add must restore the passenger's previous container or map.");
        }

        Pawn member = new() { Spawned = false, Map = null }, existingPassenger = new() { Spawned = false, Map = null };
        Caravan existing = new();
        existing.contents.TryAdd(member);
        existing.contents.TryAdd(existingPassenger);
        CompMedicalCarryRucksack existingComp = new() { Wearer = member, CarriedPawn = existingPassenger, PassengerStored = true };
        RucksackUtility.MedicalComp = existingComp;
        RucksackPassengerCaravanUtility.NotifyCarrierJoinedCaravan(existing, member, true);
        Check(existing.Adds == 0 && existingPassenger.holdingOwner == existing.contents && existingPassenger.WorldPawn && !existingComp.HasPassenger,
            "An existing roster member must not be removed, re-added, or duplicated when completing a legacy mounted relationship.");

        CompMedicalCarryRucksack unattached = new() { Wearer = new Pawn(), CarriedPawn = new Pawn() };
        RucksackUtility.MedicalComp = unattached;
        RucksackPassengerCaravanUtility.NotifyCarrierJoinedCaravan(existing, unattached.Wearer, true);
        Check(unattached.HasPassenger && unattached.CaravanJoins == 0, "A failed carrier add must leave its passenger untouched.");
        RucksackUtility.MedicalComp = null;

        dynamic cleanup = Fixture("CaravanUnmountFixture", """
            public bool passengerStored = true, Released, WasStoredDuringRelease, Forced;
            public Pawn Wearer = new();
            private void ReleasePassenger(Pawn carrier, bool forced)
            { Released = carrier == Wearer; WasStoredDuringRelease = passengerStored; Forced = forced; }
            """ + Methods("Source/Comps/CompMedicalCarryRucksack.cs", "Notify_PassengerJoinedCaravan"));
        cleanup.Notify_PassengerJoinedCaravan();
        Check(cleanup.Released && cleanup.Forced && !cleanup.WasStoredDuringRelease,
            "Caravan unmount must use normal release cleanup without rerunning deferred transport release or premature world registration.");

        dynamic wake = Fixture("PassengerWakeOnMapFixture", """
            private static bool IsPassengerMovementLocked(Pawn pawn) => false;
            """ + Methods(UtilityFile, "WakeReleasedPassenger"));
        Action<Pawn> wakePassenger = ((object)wake).GetType().GetMethod("WakeReleasedPassenger").CreateDelegate<Action<Pawn>>();
        Pawn returning = new() { Spawned = false, Map = null };
        wakePassenger(returning);
        Check(returning.jobs.Overrides == 0 && returning.pather.Stops == 0,
            "Off-map caravan unmount must not run a map think tree or path follower.");
        returning.Spawned = true;
        returning.Map = new Map();
        wakePassenger(returning);
        Check(returning.jobs.Overrides == 1, "A released passenger on a map must still resume normal job selection.");
    }

    private static void TestDronePassableCover()
    {
        dynamic fixture = Fixture("PassableCoverDroneFixture", """
            public PawnPath currentPath;
            public IntVec3 nextPathCell = IntVec3.Invalid, pathTargetCell = IntVec3.Invalid;
            """ + Methods(DroneFile, "CanMoveThroughPathCell", "CanMoveToPathCell", "TryConsumeNextPathCell", "ReleasePath"), " : Thing");
        Thing drone = fixture;
        drone.Position = new IntVec3(5, 0, 5);
        IntVec3 coverCell = new(6, 0, 5);
        foreach (Traversability passability in Enum.GetValues<Traversability>())
        {
            drone.Map.Edifices[coverCell] = new Building { def = new ThingDef { passability = passability } };
            bool expected = passability != Traversability.Impassable;
            Check(fixture.CanMoveToPathCell(coverCell) == expected, $"{passability}: drone steps must agree with native building passability.");
            PawnPath route = new();
            route.Nodes.Enqueue(drone.Position);
            route.Nodes.Enqueue(coverCell);
            fixture.currentPath = route;
            Check(fixture.TryConsumeNextPathCell() == expected && (expected ? (IntVec3)fixture.nextPathCell == coverCell : route.Releases == 1),
                $"{passability}: calculated routes through passable cover must remain consumable, but walls must invalidate them.");
        }
        drone.Map.Edifices[coverCell].def.passability = Traversability.PassThroughOnly;
        drone.Map.FenceBlocked.Add(coverCell);
        Check(!coverCell.Walkable(drone.Map) && fixture.CanMoveToPathCell(coverCell),
            "Drone steps must use the same normal grid as their fence-unblocked pathfinding, not the combined fence-blocked grid.");
        Check(fixture.CanMoveToPathCell(new IntVec3(6, 0, 6)), "Pass-through cover must not be mistaken for a wall beside a diagonal step.");
        drone.Map.Unwalkable.Add(coverCell);
        Check(!fixture.CanMoveToPathCell(coverCell) && !fixture.CanMoveToPathCell(new IntVec3(6, 0, 6)),
            "Unwalkable terrain must block direct steps and diagonal corners even under passable cover.");
        drone.Map.Unwalkable.Clear();
        drone.Map.Fog.Add(coverCell);
        Check(!fixture.CanMoveToPathCell(coverCell), "Passable cover must not bypass fog restrictions.");
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement shield = XDocument.Parse(Read(version + "/Defs/RucksackDefs.xml")).Root.Elements("ThingDef")
                .Single(def => (string)def.Element("defName") == "Rucksack_DeployedPortableShield");
            Check((string)shield.Element("passability") == "PassThroughOnly" && (bool)shield.Element("building").Element("isEdifice"),
                $"{version}: the deployed shield remains the pass-through-edifice regression case.");
        }
    }

    private static void TestSharedMendingCooldown()
    {
        dynamic fixture = Fixture("SharedMendingCooldownFixture", """
            public Pawn Wearer = new();
            public MendingCycleProperties Props = new();
            public int nextRepairTick, nextRepairScanTick, Charges = 40, InventoryReloads;
            public Apparel Target = new() { HitPoints = 1, MaxHitPoints = 200 };
            private Apparel FindBestRepairTarget(Pawn pawn, bool requireAvailableSupply) => Target;
            private bool HasDamagedApparel(Pawn pawn) => Target?.HitPoints < Target?.MaxHitPoints;
            private MendingResourceKind RepairResourceKindFor(Apparel apparel) => MendingResourceKind.Steel;
            private int ChargesFor(MendingResourceKind kind) => Charges;
            private bool TryReloadFromInventory(MendingResourceKind kind, bool showMessages) { InventoryReloads++; Charges += 40; return true; }
            private int HitPointsPerCharge(MendingResourceKind kind) => 8;
            private void SpendCharges(MendingResourceKind kind, int amount) { Charges -= amount; }
            """ + Methods("Source/Comps/CompMendingRucksack.cs", "NotifyWearerTick", "TryMendBestApparel", "TryMendApparel", "IsOperational"));
        Find.TickManager.TicksGame = 1000;
        Check(fixture.TryMendBestApparel(true) && fixture.Target.HitPoints == 13 && fixture.Charges == 38 && fixture.nextRepairTick == 1300,
            "A successful manual repair must spend supplies and start the full configured cooldown.");
        fixture.NotifyWearerTick();
        for (int click = 0; click < 5; click++)
            Check(!fixture.TryMendBestApparel(true) && !fixture.TryMendApparel(fixture.Target, false),
                "Repeated manual clicks and direct repair calls must not bypass the shared cooldown.");
        Check(fixture.Target.HitPoints == 13 && fixture.Charges == 38, "Blocked repairs must not spend supplies or change hit points.");
        Find.TickManager.TicksGame = 1299;
        fixture.NotifyWearerTick();
        Check(fixture.Target.HitPoints == 13 && !fixture.TryMendBestApparel(true), "Both repair paths must wait until the exact deadline.");
        Find.TickManager.TicksGame = 1300;
        fixture.NotifyWearerTick();
        Check(fixture.Target.HitPoints == 25 && fixture.nextRepairTick == 1600 && !fixture.TryMendBestApparel(true),
            "An automatic repair must succeed at the deadline and block manual repairs for another full interval.");
        fixture.Charges = 0;
        Check(!fixture.TryMendBestApparel(true) && fixture.InventoryReloads == 0, "Clicking during cooldown must not trigger an inventory refill.");
        Scribe_Values.Data.Clear();
        int savedDeadline = fixture.nextRepairTick;
        Scribe_Values.Look(ref savedDeadline, "nextMendingRepairTick");
        fixture.nextRepairTick = 0;
        Scribe_Values.Loading = true;
        Scribe_Values.Look(ref savedDeadline, "nextMendingRepairTick");
        fixture.nextRepairTick = savedDeadline;
        Scribe_Values.Loading = false;
        Check(!fixture.TryMendBestApparel(true) && Read("Source/Comps/CompMendingRucksack.cs").Contains("Scribe_Values.Look(ref nextRepairTick"),
            "A restored saved cooldown must continue to block manual repairs.");
        Find.TickManager.TicksGame = 1600;
        Check(!fixture.TryMendBestApparel(true) && fixture.InventoryReloads == 0 && fixture.Target.HitPoints == 25,
            "An expired cooldown must not let manual repair bypass a timed inventory reload.");
        fixture.Charges = 40;
        Check(fixture.TryMendBestApparel(true) && fixture.InventoryReloads == 0 && fixture.Target.HitPoints == 37,
            "Repair must resume after a reload supplies charges.");
        fixture.Target.HitPoints = fixture.Target.MaxHitPoints;
        Find.TickManager.TicksGame = 1900;
        Check(!fixture.TryMendBestApparel(true) && fixture.nextRepairTick == 1900, "An unsuccessful manual action must not extend cooldown.");
        fixture.NotifyWearerTick();
        Check(fixture.nextRepairScanTick == 2200 && fixture.nextRepairTick == 1900,
            "Idle automatic scans must be throttled without pretending a repair occurred.");
        fixture.Target.HitPoints -= 12;
        fixture.NotifyWearerTick();
        Check(fixture.Target.HitPoints == fixture.Target.MaxHitPoints - 12,
            "An idle scan must not cause automatic rescanning every tick.");
        Check(fixture.TryMendBestApparel(true) && fixture.Target.HitPoints == fixture.Target.MaxHitPoints && fixture.nextRepairTick == 2200,
            "New damage after an idle scan must still be manually repairable when no actual repair cooldown is active.");
        var gizmos = Parse("Source/Comps/CompMendingRucksack.cs").DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(method => method.Identifier.Text == "CompGetWornGizmosExtra").ToString();
        Check(gizmos.Contains("Find.TickManager.TicksGame < nextRepairTick") && gizmos.Contains("mendCommand.Disable(\"Rucksacks_MendingRecharging\".Translate())"),
            "The Mend command must visibly disable itself while recharging.");
        Find.TickManager.TicksGame = 0;
    }

    private static void TestRemainingLocalizedControls()
    {
        string release = Read("Source/Patches/Pawn_GetGizmos_RucksackReleasePatch.cs");
        string turret = Read(TurretFile);
        Check(release.Contains("\"Rucksacks_UnstrapFromCarrier\".Translate()") &&
            release.Contains("\"Rucksacks_UnstrapFromCarrierDesc\".Translate()") &&
            release.Contains("\"Rucksacks_UnstrapFromNamedCarrierDesc\".Translate(carrier.LabelShortCap)"),
            "Passenger release labels and both descriptions must use keyed translations and formatted carrier names.");
        Check(turret.Contains("\"Rucksacks_WeaponSourceEquipped\".Translate()") &&
            turret.Contains("\"Rucksacks_WeaponSourceInventory\".Translate()") &&
            !turret.Contains("Mounted weapon has no CE line of fire."), "Turret source labels and the CE fallback must not insert hard-coded English.");
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement keys = XDocument.Parse(Read(version + "/Languages/English/Keyed/Rucksacks.xml")).Root;
            Check(keys.Element("Rucksacks_UnstrapFromNamedCarrierDesc").Value.Contains("{0}"),
                $"{version}: translators must be able to reposition the carrier name.");
        }
    }
}
