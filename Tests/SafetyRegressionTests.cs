using System.Reflection;
using System.Xml.Linq;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestSafetyAndRecoveryFixes()
    {
        TestMountedBurstCleanup();
        TestRelayAccuracyScale();
        TestHostileSafetyAndBreaching();
        TestEvacuationJobTagging();
        TestDistinctThawDamage();
    }

    private static void TestMountedBurstCleanup()
    {
        dynamic fixture = Fixture("BurstCleanupFixture", Methods(TurretFile, "ClearVerbCasters", "ResetVerb"));
        MethodInfo clear = ((object)fixture).GetType().GetMethod("ClearVerbCasters");
        CompEquippable comp = new();
        Verb active = comp.PrimaryVerb;
        active.Bursting = true;
        active.caster = new Thing_AutoTurretRucksackMount();
        active.CurrentTarget = new Thing();
        bool notifiedBeforeClear = false;
        active.OnEquipmentLost = () => notifiedBeforeClear = active.caster != null && active.Bursting && active.ResetCount == 0;
        Verb idle = new() { caster = active.caster };
        comp.ExtraVerbs.AddRange(new[] { idle, null });
        clear.Invoke(null, new object[] { comp });
        active.VerbTick();
        Check(notifiedBeforeClear && active.EquipmentLostCount == 1 && active.ResetCount == 1,
            "Active verbs must receive equipment-loss notification before their burst state and caster are cleared.");
        Check(!active.Bursting && active.caster == null && active.CurrentTarget.Thing == null && active.Shots == 0,
            "Dismounted verbs must not fire, retain an old target, or tick with an active null caster.");
        Check(idle.EquipmentLostCount == 0 && idle.ResetCount == 1 && idle.caster == null,
            "Idle verbs should reset without notifying an unrelated pawn attack job of equipment loss.");
        clear.Invoke(null, new object[] { null });

        dynamic detach = Fixture("BurstDetachFixture", """
            public ThingWithComps mountedGun;
            public Pawn Wearer = new();
            private void ClearMountedGunTrackingState() { }
            private void DestroyTurretMount() { }
            private static void RefreshCombatExtendedInventory(Pawn pawn) { }
            """ + Methods(TurretFile, "TryDetachMountedGunToMap", "ClearVerbCasters", "ResetVerb"));
        ThingWithComps gun = new() { Spawned = false, Map = null };
        gun.Equippable.PrimaryVerb.Bursting = true;
        gun.Equippable.PrimaryVerb.caster = new Thing_AutoTurretRucksackMount();
        gun.Equippable.PrimaryVerb.OnEquipmentLost = () => gun.Destroy();
        detach.mountedGun = gun;
        GenPlace.Attempts = 0;
        Check(detach.TryDetachMountedGunToMap(new IntVec3(0), new Map(), false) && gun.Destroyed &&
            detach.mountedGun == null && GenPlace.Attempts == 0,
            "A single-use gun consumed by equipment-loss notification must not be spawned as a destroyed item.");

        ThingWithComps reusable = new() { Spawned = false, Map = null };
        reusable.Equippable.PrimaryVerb.Bursting = true;
        reusable.Equippable.PrimaryVerb.caster = new Thing_AutoTurretRucksackMount();
        detach.mountedGun = reusable;
        GenPlace.Reject = true;
        Check(!detach.TryDetachMountedGunToMap(new IntVec3(0), new Map(), false) && detach.mountedGun == reusable &&
            !reusable.Spawned && !reusable.Equippable.PrimaryVerb.Bursting,
            "Rejected placement must keep ownership in the pack while still cancelling the burst.");
        GenPlace.Reject = false;
        Check(detach.TryDetachMountedGunToMap(new IntVec3(0), new Map(), false) && reusable.Spawned && detach.mountedGun == null,
            "A reusable gun must remain recoverable after a failed drop.");
        reusable.Equippable.PrimaryVerb.VerbTick();
        Check(reusable.Equippable.PrimaryVerb.Shots == 0, "A recovered weapon must not resume its old burst on the ground.");

        dynamic lifecycle = Fixture("MountLifecycleCleanupFixture", """
            public ThingWithComps mountedGun;
            public Thing_AutoTurretRucksackMount turretMount;
            public RucksackReloadTimer ceReloadTimer = new();
            public bool forceTargetingActive, manualCeReload;
            public Pawn Wearer = new();
            public int TrackingClears;
            public static int InventoryRefreshes;
            private void ClearMountedGunTrackingState() { TrackingClears++; }
            private static void RefreshCombatExtendedInventory(Pawn pawn) { InventoryRefreshes++; }
            private void ResetWarmup() { }
            """ + Methods(TurretFile, "DestroyTurretMount", "ClearVerbCasters", "ResetVerb"));
        reusable.Equippable.PrimaryVerb.Bursting = true;
        reusable.Equippable.PrimaryVerb.caster = new Thing_AutoTurretRucksackMount();
        lifecycle.mountedGun = reusable;
        lifecycle.turretMount = (Thing_AutoTurretRucksackMount)reusable.Equippable.PrimaryVerb.caster;
        lifecycle.DestroyTurretMount();
        Check(lifecycle.turretMount == null && !reusable.Equippable.PrimaryVerb.Bursting && reusable.Equippable.PrimaryVerb.caster == null,
            "Unequipping or despawning a mount must also cancel its mounted weapon's active burst.");
        ThingWithComps disposable = new();
        disposable.Equippable.PrimaryVerb.Bursting = true;
        disposable.Equippable.PrimaryVerb.OnEquipmentLost = () => disposable.Destroy();
        lifecycle.mountedGun = disposable;
        lifecycle.DestroyTurretMount();
        Check(disposable.Destroyed && lifecycle.mountedGun == null && lifecycle.TrackingClears == 1 &&
            (int)((object)lifecycle).GetType().GetField("InventoryRefreshes").GetValue(null) == 1,
            "A weapon consumed during mount removal must clear tracking and refresh CE inventory immediately.");
    }

    private static void TestRelayAccuracyScale()
    {
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement relay = XDocument.Parse(Read(version + "/Defs/RucksackDefs.xml")).Root.Elements("HediffDef")
                .Single(def => (string)def.Element("defName") == "Rucksack_RelayLinked");
            XElement offsets = relay.Element("stages").Element("li").Element("statOffsets");
            float accuracy = (float)offsets.Element("ShootingAccuracyPawn");
            Check(Math.Abs(accuracy - 0.03f) < 0.00001f, $"{version}: relay accuracy must be +3 percentage points, not +300.");
            Check(0.90f + accuracy < 1f, $"{version}: a relay must not automatically cap an ordinary shooter's accuracy.");
            Check((float)offsets.Element("AimingDelayFactor") == -0.2f, $"{version}: the existing aiming-delay bonus must remain intact.");
        }
    }

    private static void TestHostileSafetyAndBreaching()
    {
        dynamic fixture = Fixture("HostileSafetyFixture", """
            private const int HostileRucksackAiIntervalTicks = 120;
            public static bool NearEnemy, DroneStarts, DecoyStarts, ShieldStarts, BreachTargetValid = true, HasBreachPack = true;
            public static int DroneCalls, DecoyCalls, ShieldCalls, BreachSearches;
            public static Thing BreachTarget = new();
            private static CompAutoTurretRucksack GetAutoTurretRucksackComp(Pawn pawn) => null;
            private static bool TryFindNearbyRucksackEnemy(Pawn pawn, float radius, out Pawn enemy)
            { enemy = NearEnemy ? new Pawn() : null; return NearEnemy; }
            private static bool TryStartHostileDroneAction(Pawn pawn, Pawn enemy) { DroneCalls++; return DroneStarts; }
            private static bool TryStartHostileDecoyLaunch(Pawn pawn, Pawn enemy) { DecoyCalls++; return DecoyStarts; }
            private static bool TryStartHostileShieldDeploy(Pawn pawn, Pawn enemy) { ShieldCalls++; return ShieldStarts; }
            private static CompBreachingRucksack GetBreachingRucksackComp(Pawn pawn) => HasBreachPack ? new() : null;
            private static bool TryFindHostileBreachingTarget(Pawn pawn, CompBreachingRucksack comp, out Thing structure, out IntVec3 cell)
            { BreachSearches++; structure = BreachTarget; cell = new IntVec3(2); return BreachTargetValid; }
            """ + Methods(UtilityFile, "MaintainHostileRucksackAI", "IsHostileRucksackUser", "IsRucksackSafetyMovement", "TryStartHostileBreachingCharge"));
        Type type = ((object)fixture).GetType();
        void Set(string name, object value) => type.GetField(name).SetValue(null, value);
        int Count(string name) => (int)type.GetField(name).GetValue(null);
        bool Eligible(Pawn pawn) => (bool)type.GetMethod("IsHostileRucksackUser").Invoke(null, new object[] { pawn });
        void Run(Pawn pawn) => type.GetMethod("MaintainHostileRucksackAI").Invoke(null, new object[] { pawn });
        Pawn raider = new() { Faction = new Faction(), IsHostile = true };
        Find.TickManager.TicksGame = 120;
        Check(Eligible(raider), "An ordinary hostile pawn must remain eligible when it has no current job.");
        foreach (JobDef fleeing in new[] { JobDefOf.Flee, JobDefOf.FleeAndCower, JobDefOf.FleeAndCowerShort })
        {
            raider.jobs.curJob = new Job { def = fleeing };
            Check(!Eligible(raider), "Fleeing jobs must not be replaced by backpack deployment.");
            Run(raider);
        }
        raider.jobs.curJob = new Job { def = JobDefOf.Goto, exitMapOnArrival = true };
        Check(!Eligible(raider), "An exit-on-arrival job must be preserved even without a flee job definition.");
        foreach (DutyDef duty in new[] { DutyDefOf.ExitMapRandom, DutyDefOf.ExitMapBest, DutyDefOf.ExitMapBestAndDefendSelf,
            DutyDefOf.ExitMapNearDutyTarget, DutyDefOf.TravelOrLeave, DutyDefOf.PrisonerEscape, DutyDefOf.PrisonerEscapeSapper })
        {
            raider.jobs.curJob = new Job { def = new JobDef() };
            raider.mindState.duty = new PawnDuty { def = duty };
            Check(!Eligible(raider), "Exit duties must remain protected while their immediate job is not a Goto or Flee.");
            Run(raider);
        }
        Check(raider.jobs.Orders == 0 && Count("DroneCalls") == 0 && Count("BreachSearches") == 0,
            "Retreating raiders must not even attempt offensive deployments.");

        raider.mindState.duty = new PawnDuty { def = DutyDefOf.AssaultColony };
        Thing charge = new();
        charge.Components[typeof(CompBreachingCharge)] = new CompBreachingCharge();
        raider.jobs.curJob = new Job { def = JobDefOf.Goto, targetA = new IntVec3(10), targetC = charge };
        Check(!Eligible(raider), "A persisted blast-evacuation job must not be replaced by deployment.");
        Run(raider);
        Check(raider.jobs.Orders == 0, "An evacuation marker must block the actual AI dispatcher.");
        raider.jobs.curJob = new Job { def = JobDefOf.Goto, targetA = new IntVec3(10), targetC = new Thing() };
        Check(Eligible(raider), "An unrelated Goto must not be mistaken for blast evacuation.");
        raider.jobs.curJob = null;
        JobDef shortFlee = JobDefOf.FleeAndCowerShort;
        JobDefOf.FleeAndCowerShort = null;
        Check(Eligible(raider), "Missing optional-DLC flee definitions must not block idle raiders.");
        JobDefOf.FleeAndCowerShort = shortFlee;

        Run(raider);
        Check(raider.CurJobDef == RucksackDefOf.Rucksack_DeployBreachingCharge && Count("BreachSearches") == 1,
            "A valid nearby structure must be breached without a nearby enemy pawn.");
        Check(Count("DroneCalls") == 1 && Count("DecoyCalls") == 0 && Count("ShieldCalls") == 0,
            "Drone recovery may run without an enemy, but decoy and shield deployment must retain their enemy gate.");
        raider.jobs.curJob = null;
        int before = raider.jobs.Orders;
        Set("BreachTargetValid", false);
        Run(raider);
        Check(raider.jobs.Orders == before, "Breaching without a valid structure must not create an order.");
        Set("BreachTargetValid", true);
        Set("HasBreachPack", false);
        int searched = Count("BreachSearches");
        Run(raider);
        Check(Count("BreachSearches") == searched, "A pawn without a breaching pack must not scan for breach targets.");
        Set("HasBreachPack", true);
        Set("NearEnemy", true);
        Set("DroneStarts", true);
        int droneCalls = Count("DroneCalls");
        Run(raider);
        Check(Count("DroneCalls") == droneCalls + 1 && Count("DecoyCalls") == 0 && Count("BreachSearches") == searched,
            "Existing nearby-enemy deployment priority must be retained.");
        string selection = Methods(UtilityFile, "TryFindHostileBreachingTarget");
        Check(selection.Contains("CanDeployBreachingChargeAt") && selection.Contains("pawn.CanReserve(structure)") &&
            selection.Contains("pawn.CanReach(structure,") && selection.Contains("IsHostileBreachingStructure"),
            "Structure hostility, placement, reservation, and reachability checks must remain in the breaching selector.");
    }

    private static void TestEvacuationJobTagging()
    {
        dynamic fixture = Fixture("EvacuationMarkerFixture", """
            private const float BreachingChargeEvacuationMargin = 0.5f;
            private static bool TryFindBreachingChargeEvacuationCell(Pawn pawn, Thing charge, float radius, out IntVec3 cell,
                List<CompBreachingCharge> armedCharges)
            { cell = new IntVec3(10); return true; }
            """ + Methods(UtilityFile, "EvacuatePawnsFromBlastRadius", "ShouldEvacuateFromBreachingCharge",
                "ExistingGotoJobLeavesBlastRadius", "IsRucksackSafetyMovement", "FindArmedBreachingCharges",
                "IsOutsideBreachingChargeBlastRadii", "IsValidBreachingChargeEvacuationCell"));
        Type type = ((object)fixture).GetType();
        Thing charge = new() { Faction = new Faction() };
        charge.Components[typeof(CompBreachingCharge)] = new CompBreachingCharge();
        Pawn ally = new() { Map = charge.Map, Faction = charge.Faction };
        charge.Map.mapPawns.AllPawnsSpawned.Add(ally);
        void Evacuate() => type.GetMethod("EvacuatePawnsFromBlastRadius").Invoke(null, new object[] { charge, 5f, null });
        bool Safety() => (bool)type.GetMethod("IsRucksackSafetyMovement").Invoke(null, new object[] { ally });
        Evacuate();
        Job evacuation = ally.CurJob;
        Check(evacuation.def == JobDefOf.Goto && evacuation.targetC.Thing == charge && Safety(),
            "New evacuation orders must carry a charge reference in their saved target slot.");
        Check(evacuation.targetB.Thing == null, "An evacuation marker must not force a pawn to face the charge while fleeing.");
        Check(evacuation.locomotionUrgency == LocomotionUrgency.Sprint && !evacuation.playerForced,
            "Hostile evacuation must retain sprint behavior without pretending it is a player order.");
        int starts = ally.jobs.Starts;
        Evacuate();
        Check(ReferenceEquals(ally.CurJob, evacuation) && ally.jobs.Starts == starts,
            "An existing safe evacuation must not be repeatedly restarted.");
        Thing lookAt = new();
        Job existingMovement = new() { def = JobDefOf.Goto, targetA = new IntVec3(12), targetB = lookAt };
        ally.jobs.curJob = existingMovement;
        Evacuate();
        Check(ReferenceEquals(ally.CurJob, existingMovement) && existingMovement.targetC.Thing == charge &&
            existingMovement.targetB.Thing == lookAt && Safety(),
            "Pre-existing movement out of a blast radius must be preserved and marked as safety movement.");
        ally.jobs.curJob = new Job { def = existingMovement.def, targetA = existingMovement.targetA,
            targetB = existingMovement.targetB, targetC = existingMovement.targetC };
        Check(Safety(), "Reconstructed job targets must preserve evacuation protection after loading.");
    }

    private static void TestDistinctThawDamage()
    {
        dynamic fixture = Fixture("ThawDamageFixture", """
            public Hediff parent;
            public CryoWakeProperties Props = new();
            public bool fired;
            """ + Methods("Source/Comps/HediffComp_CryoOnRemoved.cs", "ApplyWakeDamage", "GetExtremityParts", "IsPartPresent", "TryApplyWakeEffects"));
        Pawn NewPawn(int parts)
        {
            Pawn pawn = new();
            for (int i = 0; i < parts; i++) pawn.health.hediffSet.Parts.Add(new BodyPartRecord { def = new BodyPartDef { defName = "Finger" } });
            fixture.parent = new Hediff { pawn = pawn };
            fixture.fired = false;
            return pawn;
        }
        Pawn pawn = NewPawn(5);
        pawn.OnDamage = _ => Check(RucksackUtility.WakeDamagePawns.Contains(pawn), "Each thaw hit must be allowed through stasis immunity.");
        fixture.TryApplyWakeEffects("test");
        Check(pawn.DamageEvents.Count == 5 && pawn.DamageEvents.Select(damage => damage.HitPart).Distinct().Count() == 5,
            "Deterministic repeated random indices must still select distinct extremities.");
        Check(pawn.DamageEvents.All(damage => damage.Amount <= 8f) && !RucksackUtility.WakeDamagePawns.Contains(pawn),
            "Each part must receive at most one capped hit and the immunity exception must be cleared afterwards.");
        fixture.TryApplyWakeEffects("removed");
        Check(pawn.DamageEvents.Count == 5, "Thaw tick and removal callbacks must not apply wake damage twice.");

        Pawn sparse = NewPawn(2);
        fixture.ApplyWakeDamage();
        Check(sparse.DamageEvents.Count == 2 && sparse.DamageEvents[0].HitPart != sparse.DamageEvents[1].HitPart,
            "Pawns with few extremities must not receive repeated hits to reach the requested count.");
        Pawn missing = NewPawn(5);
        BodyPartRecord removedDuringDamage = missing.health.hediffSet.Parts[1];
        missing.OnDamage = _ => missing.health.hediffSet.Missing.Add(removedDuringDamage);
        fixture.ApplyWakeDamage();
        Check(missing.DamageEvents.Count == 4 && missing.DamageEvents.All(damage => damage.HitPart != removedDuringDamage),
            "A part removed during an earlier hit must not remain a valid target in the cached candidates.");
        Pawn severed = NewPawn(5);
        BodyPartRecord hand = new() { def = new BodyPartDef { defName = "Hand" } };
        BodyPartRecord lostFinger = severed.health.hediffSet.Parts[1];
        lostFinger.parent = hand;
        severed.OnDamage = _ => severed.health.hediffSet.Missing.Add(hand);
        fixture.ApplyWakeDamage();
        Check(severed.DamageEvents.Count == 4 && severed.DamageEvents.All(damage => damage.HitPart != lostFinger),
            "An extremity whose parent was removed must also be excluded from later thaw hits.");
        Pawn dead = NewPawn(5);
        dead.OnDamage = _ => dead.Dead = true;
        fixture.ApplyWakeDamage();
        Check(dead.DamageEvents.Count == 1 && !RucksackUtility.WakeDamagePawns.Contains(dead),
            "Thaw damage must stop if a pawn dies, while still restoring normal immunity handling.");
        Pawn empty = NewPawn(0);
        fixture.ApplyWakeDamage();
        Check(empty.DamageEvents.Count == 0, "Pawns without eligible extremities must not receive substitute core-part damage.");
        Pawn error = NewPawn(5);
        error.OnDamage = _ => throw new InvalidOperationException("Injected damage failure");
        try { fixture.ApplyWakeDamage(); throw new Exception("Expected damage hook failure."); }
        catch (InvalidOperationException) { }
        Check(!RucksackUtility.WakeDamagePawns.Contains(error), "A failed thaw hit must not leave a pawn permanently exempt from stasis immunity.");
    }
}
