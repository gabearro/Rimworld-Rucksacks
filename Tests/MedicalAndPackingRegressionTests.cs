using System.Reflection;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestMedicalAndPackingFixes()
    {
        TestStrapContactAndResistance();
        TestEffectiveTriageBleeding();
        TestNativePackingCompatibility();
    }

    private static void TestStrapContactAndResistance()
    {
        object fixture = Fixture("StrapContactFixture", """
            private static readonly Dictionary<Pawn, Pawn> strapLockCarriersByPassenger = new();
            private static CompMedicalCarryRucksack GetMedicalCarryComp(Pawn pawn) => RucksackUtility.GetMedicalCarryComp(pawn);
            private static bool IsBeingCarried(Pawn pawn) => TryGetRegisteredCarrierCompForPassenger(pawn, out _);
            private static bool TryGetRegisteredCarrierCompForPassenger(Pawn pawn, out CompMedicalCarryRucksack comp)
            {
                comp = RucksackUtility.MedicalComp;
                return pawn != null && comp?.CarriedPawn == pawn;
            }
            """ + Methods(UtilityFile, "CanStrapPawn", "TraceCanStrapRejected", "IsColonyPrisoner",
                "BeginStrapLock", "EndStrapLock", "MaintainStrapLock", "TryGetStrapLockCarrier",
                "StartPassengerCarriedJob", "IsPassengerCarriedJobForCarrier", "ReleasePassengerCarriedJob",
                "WakeReleasedPassenger", "IsPassengerMovementLocked", "CanMountedPassengerUseWeapons"));
        Type type = fixture.GetType();
        var begin = type.GetMethod("BeginStrapLock").CreateDelegate<Action<Pawn, Pawn>>();
        var end = type.GetMethod("EndStrapLock").CreateDelegate<Action<Pawn, Pawn>>();
        var maintain = type.GetMethod("MaintainStrapLock").CreateDelegate<Action<Pawn>>();
        var locked = type.GetMethod("IsPassengerMovementLocked").CreateDelegate<Func<Pawn, bool>>();
        MethodInfo canStrap = type.GetMethod("CanStrapPawn");

        foreach (string scenario in new[] { "colonist", "prisoner", "berserk", "prisonBreak", "downedPrisoner", "nonHostileMentalState" })
        {
            Pawn carrier = new() { Faction = Faction.OfPlayer };
            Pawn passenger = new() { Faction = carrier.Faction, Map = carrier.Map };
            RucksackUtility.MedicalComp = new CompMedicalCarryRucksack { Wearer = carrier };
            passenger.IsPrisonerOfColony = scenario is "prisoner" or "prisonBreak" or "downedPrisoner";
            if (passenger.IsPrisonerOfColony) passenger.Faction = new Faction();
            passenger.IsHostile = scenario is "berserk" or "prisonBreak" or "downedPrisoner";
            passenger.InMentalState = scenario is "berserk" or "nonHostileMentalState";
            passenger.Downed = scenario == "downedPrisoner";
            bool expected = scenario is not ("berserk" or "prisonBreak");
            object[] args = { carrier, passenger, null };
            Check((bool)canStrap.Invoke(null, args) == expected,
                $"{scenario}: only standing actively hostile passengers should be rejected, not ordinary prisoners or nonviolent mental states.");
            if (!expected)
                Check((string)args[2] == "Rucksacks_PassengerResisting", "Resistance needs a localized rejection reason.");
            begin(carrier, passenger);
            Check(locked(passenger) == expected, $"{scenario}: beginning a lock must repeat passenger validation.");
            end(carrier, passenger);
        }

        foreach (string interruption in new[] { "hostility", "lostContact", "carrierDowned", "carrierDead", "carrierDestroyed", "removedRucksack", "cancelled", "changedMap" })
        {
            Pawn carrier = new() { Faction = Faction.OfPlayer, Touching = false };
            Pawn passenger = new() { Faction = carrier.Faction, Map = carrier.Map };
            RucksackUtility.MedicalComp = new CompMedicalCarryRucksack { Wearer = carrier };
            carrier.jobs.curJob = new Job { def = RucksackDefOf.Rucksack_StrapPawn, targetA = passenger };
            Job originalJob = new() { def = new JobDef() };
            passenger.jobs.curJob = originalJob;
            begin(carrier, passenger);
            Check(!locked(passenger) && passenger.jobs.curJob == originalJob && passenger.pather.Stops == 0,
                "An accepted order must not stop or interrupt a distant passenger before physical contact.");
            carrier.Touching = true;
            begin(carrier, passenger);
            Check(locked(passenger) && passenger.CurJobDef == RucksackDefOf.Rucksack_PassengerCarried,
                "Contact with an eligible passenger should start the temporary carried wait job.");
            maintain(passenger);
            Check(locked(passenger) && passenger.jobs.Starts == 1,
                "Maintaining a valid strap lock must not restart its wait job every tick.");
            switch (interruption)
            {
                case "hostility": passenger.IsHostile = true; break;
                case "lostContact": carrier.Touching = false; break;
                case "carrierDowned": carrier.Downed = true; break;
                case "carrierDead": carrier.Dead = true; break;
                case "carrierDestroyed": carrier.Destroyed = true; break;
                case "removedRucksack": RucksackUtility.MedicalComp = null; break;
                case "cancelled": carrier.jobs.curJob = null; break;
                case "changedMap": passenger.Map = new Map(); break;
            }
            maintain(passenger);
            Check(!locked(passenger) && passenger.CurJobDef != RucksackDefOf.Rucksack_PassengerCarried && passenger.jobs.Overrides == 1,
                $"{interruption}: an invalid lock must release the passenger's job and let normal job selection resume.");
        }
        RucksackUtility.MedicalComp = null;

        var targeter = Parse("Source/Comps/CompMedicalCarryRucksack.cs").DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(method => method.Identifier.Text == "BeginTargetingPassenger");
        Check(!targeter.ToString().Contains("BeginStrapLock"), "Target selection must only issue an order, never restrain the target.");
        var toils = Parse("Source/Jobs/JobDriver_StrapPawn.cs").DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(method => method.Identifier.Text == "MakeNewToils");
        var lockCalls = toils.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(call => call.Expression.ToString().EndsWith(".BeginStrapLock")).ToArray();
        Check(lockCalls.Length == 2 && lockCalls.All(call => call.Ancestors().OfType<InvocationExpressionSyntax>()
                .Any(outer => outer.Expression.ToString() is "strapWait.AddPreInitAction" or "strapWait.AddPreTickAction")),
            "Only the adjacent working toil may acquire or refresh the strap lock, never the approach toil.");
        Check(toils.ToString().Contains("CanUseWornRucksack(pawn, comp)") &&
            toils.ToString().Contains("ReleasePassengerCarriedJob(TargetPawnA)") &&
            toils.ToString().Contains("!RucksackUtility.IsPassengerMovementLocked(TargetPawnA)"),
            "Interrupted strap jobs must release unmounted passengers and fail if their original rucksack was removed.");
    }

    private static void TestEffectiveTriageBleeding()
    {
        const string file = "Source/Comps/CompTriageRucksack.cs";
        dynamic fixture = Fixture("EffectiveTriageFixture", """
            public CompTriageRucksack.Properties Props = new();
            """ + Methods(file, "BleedRate", "HasBleedingHediff", "CanTriageTarget", "CanAutoTriageTarget",
                "IsOperational", "FindBestTriageTarget"));
        Type type = ((object)fixture).GetType();
        var rate = type.GetMethod("BleedRate").CreateDelegate<Func<Pawn, float>>();
        var bleeding = type.GetMethod("HasBleedingHediff").CreateDelegate<Func<Pawn, bool>>();
        Pawn wearer = new() { Faction = Faction.OfPlayer };
        Pawn active = new() { Map = wearer.Map, Faction = wearer.Faction, Position = new IntVec3(1) };
        active.health.hediffSet.hediffs.Add(new Hediff { BleedRate = 1f });
        active.health.hediffSet.BleedRateTotal = 1f;
        foreach ((string name, float effective) in new[] { ("cryo", 0f), ("bloodless", 0f), ("deathrest", 0f),
            ("stabilized", 0.7f), ("healthScaled", 0.5f), ("critical", 3f) })
        {
            Pawn patient = new() { Map = wearer.Map, Faction = wearer.Faction, Position = new IntVec3(2) };
            patient.health.hediffSet.hediffs.Add(new Hediff { BleedRate = 2f });
            patient.health.hediffSet.BleedRateTotal = effective;
            Check(rate(patient) == effective && bleeding(patient) == (effective > 0f),
                $"{name}: triage must read the engine's effective total, not raw wound bleeding.");
            foreach (bool automatic in new[] { false, true })
            {
                string reason;
                bool eligible = fixture.CanTriageTarget(wearer, patient, out reason, automatic);
                Check(eligible == (effective > 0f) && (eligible || reason == "Rucksacks_TriageTargetNotBleeding"),
                    $"{name}/{automatic}: both manual and automatic treatment must reject effectively nonbleeding patients.");
            }
            wearer.Map.mapPawns.AllPawnsSpawned.Clear();
            wearer.Map.mapPawns.AllPawnsSpawned.AddRange(new[] { patient, active });
            Check(fixture.FindBestTriageTarget(wearer) == (effective > 1f ? patient : active),
                $"{name}: automatic triage must rank patients by effective bleeding urgency.");
        }
        Check(rate(null) == 0f && !bleeding(null), "A missing triage patient is not bleeding.");
        Pawn noHealth = new() { health = null };
        Check(rate(noHealth) == 0f, "Missing health data must not break triage scans.");
    }

    private static void TestNativePackingCompatibility()
    {
        foreach (string kind in new[] { "shield", "charge" })
        {
            string file = "Source/Jobs/JobDriver_" + (kind == "shield" ? "PackPortableShield" : "PackBreachingCharge") + ".cs";
            dynamic fixture = Fixture("NativePackingFixture", """
                public Pawn pawn;
                public ThingWithComps TargetThingA;
                public int Failures;
                private void EndJobWith(JobCondition condition) { Failures++; }
                """ + (kind == "shield" ? Methods(file, "PackShield", "CanWearWithoutReplacing") :
                    Methods(file, "PackCharge", "GetChargeComp", "CanWearWithoutReplacing")));
            foreach (string scenario in new[] { "compatible", "overlappingBodyGroups", "missingParts", "wearRejected", "inventoryFull", "nowhere" })
            {
                Pawn pawn = new();
                Apparel existing = new();
                pawn.apparel.Wear(existing);
                Apparel recovered = new() { def = new ThingDef { apparel = new ApparelProperties() }, Spawned = false };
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
                Check(comp.TryStorePackedApparel(recovered), $"{kind}/{scenario}: preserve the original apparel for packing.");
                pawn.HasApparelParts = scenario != "missingParts";
                pawn.apparel.WearCompatible = _ => scenario is "compatible" or "wearRejected";
                pawn.apparel.RejectWear = scenario == "wearRejected";
                pawn.inventory.innerContainer.RejectAdds = scenario is "inventoryFull" or "nowhere";
                GenPlace.Reject = scenario == "nowhere";
                fixture.pawn = pawn;
                fixture.TargetThingA = deployed;
                fixture.Failures = 0;
                if (kind == "shield") fixture.PackShield(); else fixture.PackCharge();
                Check(pawn.apparel.WornApparel.Contains(existing), $"{kind}/{scenario}: packing must preserve existing apparel.");
                Check(pawn.apparel.CompatibilityChecks == (scenario == "missingParts" ? 0 : 1),
                    $"{kind}/{scenario}: use native body-aware compatibility after checking required body parts.");
                if (scenario == "nowhere")
                {
                    Check(!deployed.Destroyed && comp.GetDirectlyHeldThings().Contains(recovered) && fixture.Failures == 1,
                        $"{kind}: a failed recovery must restore apparel to the still-deployed object rather than orphan it.");
                }
                else
                {
                    Check(deployed.Destroyed && fixture.Failures == 0, $"{kind}/{scenario}: packing must finish after a successful transfer.");
                    if (scenario == "compatible")
                        Check(recovered.Wearer == pawn && pawn.outfits.forcedHandler.IsForced(recovered),
                            $"{kind}: compatible recovered apparel should be force-worn.");
                    else if (scenario == "inventoryFull")
                        Check(recovered.Spawned && GenSpawn.SpawnedThings.Contains(recovered),
                            $"{kind}: a full inventory should fall back to placing the recovered apparel nearby.");
                    else
                        Check(pawn.inventory.innerContainer.Contains(recovered) && recovered.Wearer == null &&
                            !pawn.outfits.forcedHandler.IsForced(recovered),
                            $"{kind}/{scenario}: incompatible or rejected apparel must go into inventory, not be reported as equipped.");
                }
                GenPlace.Reject = false;
            }
        }
    }
}
