using System.Xml.Linq;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestNeedsAndReloadFixes()
    {
        TestCryoNeedsPause();
        TestCryoWakeRest();
        TestReloadSupplyAccess();
        TestReloadSupplyTransitions();
    }

    private static void TestCryoNeedsPause()
    {
        foreach (float severity in new[] { 0.75f, 0.25f })
        foreach (bool starving in new[] { false, true })
        {
            Pawn pawn = new();
            Hediff stasis = new() { def = RucksackDefOf.Rucksack_CryoStasis, Severity = severity };
            Hediff malnutrition = new() { def = new HediffDef(), Severity = 0.3f };
            pawn.health.hediffSet.hediffs.AddRange(new[] { stasis, malnutrition });
            float food = starving ? 0f : 0.8f;
            pawn.needs.rest.CurLevelPercentage = 0.7f;
            pawn.needs.OnInterval = () =>
            {
                food = Math.Max(0f, food - 0.01f);
                pawn.needs.rest.CurLevelPercentage -= 0.01f;
                if (food <= 0f) malnutrition.Severity += 0.01f;
            };
            void NeedsInterval()
            {
                if (Pawn_NeedsTracker_NeedsTrackerTickInterval_CryoPatch.Prefix(pawn))
                    pawn.needs.NeedsTrackerTickInterval(150);
            }
            for (int i = 0; i < 20; i++)
            {
                NeedsInterval();
                Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 150);
            }
            Check(pawn.needs.Intervals == 0 && food == (starving ? 0f : 0.8f) &&
                pawn.needs.rest.CurLevelPercentage == 0.7f && malnutrition.Severity == 0.3f,
                $"Cryo stage {severity}/{starving}: needs and need-driven malnutrition must remain paused, including an already-empty food need.");
            Check(stasis.IntervalCount == 3000 && stasis.PostIntervalCount == 3000 && malnutrition.IntervalCount == 0,
                "Pausing needs must not stop thawing or resume other health conditions.");
            stasis.ShouldRemove = true;
            Pawn_HealthTracker_HealthTickInterval_CryoPatch.Prefix(pawn, 150);
            NeedsInterval();
            Check(pawn.needs.Intervals == 1 && pawn.needs.rest.CurLevelPercentage < 0.7f &&
                (starving ? malnutrition.Severity > 0.3f : food < 0.8f),
                "Normal needs and starvation progression must resume when stasis is removed.");
        }
        Check(Pawn_NeedsTracker_NeedsTrackerTickInterval_CryoPatch.Prefix(new Pawn()) &&
            Pawn_NeedsTracker_NeedsTrackerTickInterval_CryoPatch.Prefix(null) &&
            Pawn_NeedsTracker_NeedsTrackerTickInterval_CryoPatch.Prefix(new Pawn { health = null }),
            "The needs patch must leave unfrozen pawns and missing health data alone.");
    }

    private static void TestCryoWakeRest()
    {
        dynamic fixture = Fixture("WakeRestFixture", """
            public Hediff parent;
            public CryoWakeProperties Props = new();
            public bool fired;
            """ + Methods("Source/Comps/HediffComp_CryoOnRemoved.cs", "ApplyWakeDamage", "GetExtremityParts",
                "IsPartPresent", "TryApplyWakeEffects"));
        foreach (float initialRest in new[] { 1f, 0.3f, 0.1f, 0f })
        {
            Pawn pawn = new();
            pawn.needs.rest.CurLevelPercentage = initialRest;
            fixture.parent = new Hediff { pawn = pawn };
            fixture.fired = false;
            fixture.TryApplyWakeEffects("tick");
            Check(pawn.needs.rest.CurLevelPercentage == 0f,
                "Thaw must apply exhaustion through the actual Rest need, without increasing an already-lower rest level.");
            pawn.needs.rest.CurLevelPercentage = 0.8f;
            fixture.TryApplyWakeEffects("removed");
            Check(pawn.needs.rest.CurLevelPercentage == 0.8f,
                "The tick and removal callbacks must not apply wake exhaustion twice.");
        }
        foreach (string scenario in new[] { "noNeeds", "noRest", "dead", "destroyed", "noHealth" })
        {
            Pawn pawn = new();
            Need_Rest rest = pawn.needs.rest;
            switch (scenario)
            {
                case "noNeeds": pawn.needs = null; break;
                case "noRest": pawn.needs.rest = null; break;
                case "dead": pawn.Dead = true; break;
                case "destroyed": pawn.Destroyed = true; break;
                case "noHealth": pawn.health = null; break;
            }
            fixture.parent = new Hediff { pawn = pawn };
            fixture.ApplyWakeDamage();
            Check(rest.CurLevelPercentage == 1f, $"{scenario}: wake exhaustion must skip inapplicable pawns safely.");
        }
        foreach (float configured in new[] { -1f, 0.2f, 2f })
        {
            Pawn pawn = new();
            pawn.needs.rest.CurLevelPercentage = 0.5f;
            fixture.parent = new Hediff { pawn = pawn };
            ((CryoWakeProperties)fixture.Props).wakeRestLevel = configured;
            fixture.ApplyWakeDamage();
            Check(pawn.needs.rest.CurLevelPercentage == Math.Min(0.5f, Math.Clamp(configured, 0f, 1f)),
                "Configured wake rest must be clamped to the valid need range and must never heal fatigue.");
        }
        Pawn exhausted = new();
        exhausted.needs.rest.CurLevelPercentage = 0.02f;
        fixture.parent = new Hediff { pawn = exhausted };
        ((CryoWakeProperties)fixture.Props).wakeRestLevel = 0.1f;
        fixture.ApplyWakeDamage();
        Check(exhausted.needs.rest.CurLevelPercentage == 0.02f, "A configured wake limit must never refill an already-lower Rest need.");
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement comp = XDocument.Parse(Read(version + "/Defs/RucksackDefs.xml")).Descendants("li")
                .Single(element => (string)element.Attribute("Class") == "Rucksacks.HediffCompProperties_CryoOnRemoved");
            Check((float)comp.Element("wakeRestLevel") == 0f && comp.Element("wakeSleepDeprivationSeverity") == null,
                $"{version}: the cryo definition must configure the implemented Rest penalty, not a nonexistent sleep hediff.");
        }
    }

    private static void TestReloadSupplyAccess()
    {
        Pawn pawn = new();
        Thing supply = new() { Spawned = false, Map = null };
        Job job = new() { targetA = supply, count = 1 };
        pawn.inventory.innerContainer.TryAdd(supply);
        Check(RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "Owned inventory supplies need no map reservation.");
        Pawn other = new();
        other.inventory.innerContainer.TryAdd(supply);
        Check(!RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "Another pawn's inventory must never supply the reload.");
        other.inventory.innerContainer.Remove(supply);
        supply.Spawned = true;
        supply.Map = pawn.Map;
        Check(!RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "Touching a ground stack without a reservation is insufficient.");
        pawn.Map.reservationManager.Reservations.Add((supply, other, job));
        Check(!RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "Another pawn's reservation must not authorize consumption.");
        pawn.Map.reservationManager.Reservations.Add((supply, pawn, new Job()));
        Check(!RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "A reservation from a different job is insufficient.");
        pawn.Map.reservationManager.Reservations.Add((supply, pawn, job));
        Check(RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "The current job may consume its immediately reachable reserved stack.");
        pawn.Touching = false;
        Check(!RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "Path reachability must not substitute for physical contact.");
        pawn.Touching = true;
        supply.Map = new Map();
        Check(!RucksackReloadSupplyUtility.CanConsume(pawn, supply, job), "A reserved supply on another map must be rejected.");
        Check(!RucksackReloadSupplyUtility.CanConsume(null, supply, job) &&
            !RucksackReloadSupplyUtility.CanConsume(pawn, null, job) &&
            !RucksackReloadSupplyUtility.CanConsume(pawn, supply, null), "Missing reload inputs must fail safely.");
    }

    private static void TestReloadSupplyTransitions()
    {
        RucksackUtility.MedicineCount = (comp, medicine, automatic) => Math.Min(medicine.stackCount,
            automatic ? (comp.Props.maxCharges - comp.Charges) / comp.Props.chargesPerMedicine :
                (int)Math.Ceiling((double)(comp.Props.maxCharges - comp.Charges) / comp.Props.chargesPerMedicine));
        foreach (string kind in new[] { "drone", "triage", "mending" })
        foreach (string scenario in new[] { "inventory", "map", "droppedNearby", "droppedFar", "otherInventory",
            "destroyed", "empty", "mapReservationLost", "mapOtherJob", "mapOutOfReach", "mapChanged",
            "supplyDisallowed", "carrierDowned", "carrierDespawned" })
        {
            Pawn pawn = new();
            Thing supply = new() { Spawned = false, Map = null, stackCount = 5 };
            pawn.inventory.innerContainer.TryAdd(supply);
            RucksackUtility.DroneComp = EquipTestRucksack(pawn, new CompDroneRucksack());
            RucksackUtility.TriageComp = EquipTestRucksack(pawn, new CompTriageRucksack { Charges = 0 });
            RucksackUtility.MendingComp = EquipTestRucksack(pawn, new CompMendingRucksack());
            RucksackUtility.ReloadSupplyAllowed = true;
            JobDriver driver = kind switch
            {
                "drone" => new JobDriver_ReloadDroneRucksack(),
                "triage" => new JobDriver_ReloadTriageRucksack(),
                _ => new JobDriver_ReloadMendingRucksack()
            };
            driver.pawn = pawn;
            Thing sourcePack = kind == "drone" ? RucksackUtility.DroneComp.parent :
                kind == "triage" ? RucksackUtility.TriageComp.parent : RucksackUtility.MendingComp.parent;
            driver.job = new Job { targetA = supply, targetB = sourcePack, count = 1 };
            bool mapStart = scenario.StartsWith("map", StringComparison.Ordinal);
            void DropSupply()
            {
                pawn.inventory.innerContainer.Remove(supply);
                supply.Spawned = true;
                supply.Map = pawn.Map;
            }
            if (mapStart) DropSupply();
            Check(driver.TryMakePreToilReservations(false), $"{kind}/{scenario}: the initial reload reservation should succeed.");
            List<Toil> toils = driver.BuildToils();
            Check(toils.Count == (mapStart ? 3 : 2) && toils.Last().Kind == "do" &&
                toils.Any(toil => toil.Kind == "goto") == mapStart,
                $"{kind}/{scenario}: inventory reloads should wait in place, while map supplies must be approached.");
            Toil wait = toils.Single(toil => toil.Kind == "wait");
            Check(wait.FailConditions.All(condition => !condition()), $"{kind}/{scenario}: a valid initial supply must not fail its wait.");
            switch (scenario)
            {
                case "droppedNearby": DropSupply(); break;
                case "droppedFar": DropSupply(); pawn.Touching = false; break;
                case "otherInventory": new Pawn().inventory.innerContainer.TryAdd(supply); break;
                case "destroyed": supply.Destroyed = true; break;
                case "empty": supply.stackCount = 0; break;
                case "mapReservationLost": pawn.Map.reservationManager.Reservations.Clear(); break;
                case "mapOtherJob":
                    pawn.Map.reservationManager.Reservations.Clear();
                    pawn.Map.reservationManager.Reservations.Add((supply, pawn, new Job()));
                    break;
                case "mapOutOfReach": pawn.Touching = false; break;
                case "mapChanged": supply.Map = new Map(); break;
                case "supplyDisallowed": RucksackUtility.ReloadSupplyAllowed = false; break;
                case "carrierDowned": pawn.Downed = true; break;
                case "carrierDespawned": pawn.Spawned = false; break;
            }
            if (scenario is "droppedNearby" or "droppedFar" or "otherInventory")
                Check(wait.FailConditions.Any(condition => condition()),
                    $"{kind}/{scenario}: losing inventory ownership must interrupt the waiting toil, even if the stack is adjacent.");
            int countBefore = supply.stackCount;
            toils.Last().initAction();
            int charges = kind == "drone" ? RucksackUtility.DroneComp.DronesRemaining :
                kind == "triage" ? RucksackUtility.TriageComp.Charges : RucksackUtility.MendingComp.Charges;
            bool valid = scenario is "inventory" or "map";
            Check(valid ? driver.Failures == 0 && charges > 0 && (supply.Destroyed || supply.stackCount < countBefore) :
                driver.Failures == 1 && charges == 0 && supply.stackCount == countBefore &&
                    supply.Destroyed == (scenario == "destroyed"),
                $"{kind}/{scenario}: completion must revalidate physical access and eligibility before consuming supplies or granting charges.");
        }
        RucksackUtility.DroneComp = null;
        RucksackUtility.TriageComp = null;
        RucksackUtility.MendingComp = null;
        RucksackUtility.ReloadSupplyAllowed = true;
    }
}
