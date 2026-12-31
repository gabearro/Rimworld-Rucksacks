using System.Reflection;
using System.Xml.Linq;
using CombatExtended;
using RimWorld;
using Rucksacks;
using Verse;
using Verse.AI;

internal static partial class RegressionTests
{
    private static void TestCeOwnerAndPassengerReloadFixes()
    {
        TestCeMountedAmmoOwnership();
        TestShieldPackingOnly();
        TestPassengerInventoryReloadJobs();
        TestPassengerReloadSupplySelection();
    }

    private static void TestCeMountedAmmoOwnership()
    {
        var targets = CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.TargetMethods().ToArray();
        Check(targets.Select(method => method.Name).Order().SequenceEqual(new[] { "get_Holder", "get_Wielder" }),
            "Both CE ammunition-owner getters must be patched.");
        Check(CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Prepare(),
            "Harmony must apply the owner patch when CE supplies matching getters.");
        var resolve = HarmonyLib.AccessTools.ResolveType;
        try
        {
            HarmonyLib.AccessTools.ResolveType = _ => null;
            Check(!CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.TargetMethods().Any(),
                "CE must remain an optional dependency.");
            Check(!CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Prepare(),
                "Without CE, Harmony must skip the patch before attempting untargeted patching.");
            HarmonyLib.AccessTools.ResolveType = _ => typeof(Thing);
            Check(!CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.TargetMethods().Any(),
                "Missing CE accessors must not produce invalid patch targets.");
            Check(!CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Prepare(),
                "An incompatible CE version must not prevent the rest of the mod from initializing.");
        }
        finally
        {
            HarmonyLib.AccessTools.ResolveType = resolve;
        }

        Pawn wearer = new();
        Apparel pack = new();
        wearer.apparel.Wear(pack);
        ThingWithComps gun = new() { Spawned = false, Map = null };
        CompAutoTurretRucksack comp = new() { parent = pack, MountedGun = gun, Wearer = wearer };
        Thing_AutoTurretRucksackMount mount = new() { Map = wearer.Map, OwnerComp = comp };
        gun.Equippable.PrimaryVerb.caster = mount;
        CompAmmoUser ammo = new() { parent = gun, CurMagCount = 3 };
        Job currentJob = new();
        wearer.jobs.curJob = currentJob;
        CompAmmoUser.OwnerPatchEnabled = false;
        Check(ammo.Wielder == null && ammo.Holder == null, "The unpatched hidden caster must reproduce CE's missing owner.");
        bool error = false;
        try { ammo.Notify_ShotFired(); }
        catch (InvalidOperationException) { error = true; }
        Check(error, "The unpatched magazine shot must reproduce the missing-wielder callback error.");
        CompAmmoUser.OwnerPatchEnabled = true;
        for (int shot = 0; shot < 3; shot++)
        {
            Check(ammo.Wielder == wearer && ammo.Holder == wearer && ammo.TryPrepareShot(),
                "Each magazine/burst shot must retain CE's real ammunition owner.");
            ammo.Notify_ShotFired();
            Check(ammo.CurMagCount == 2 - shot && gun.Equippable.PrimaryVerb.caster == mount && wearer.CurJob == currentJob,
                "Magazine callbacks must consume ammo without changing ballistic caster or wearer job.");
        }
        Check(!ammo.CanBeFiredNow && !ammo.TryPrepareShot(), "The owner bridge must not create ammunition for an empty magazine.");

        ThingDef ammoDef = new() { defName = "InventoryAmmo" };
        Thing supply = new() { def = ammoDef, stackCount = 3, Spawned = false, Map = null };
        wearer.inventory.innerContainer.TryAdd(supply);
        CompInventory inventory = new();
        wearer.Components[typeof(CompInventory)] = inventory;
        ammo.MagSize = 0;
        ammo.SelectedAmmo = ammo.CurrentAmmo = ammoDef;
        CompAmmoUser.OwnerPatchEnabled = false;
        Check(!ammo.TryPrepareShot(), "The unpatched inventory-fed weapon must reproduce failed shot preparation.");
        CompAmmoUser.OwnerPatchEnabled = true;
        for (int shot = 0; shot < 3; shot++)
        {
            Check(ammo.CanBeFiredNow && ammo.TryPrepareShot(), "Inventory-fed weapons must prepare ammunition from the wearer.");
            ammo.Notify_ShotFired();
            Check(inventory.Updates == shot + 1 && gun.Equippable.PrimaryVerb.caster == mount,
                "Inventory-fed shot callbacks must refresh CE's inventory without replacing the hidden caster.");
        }
        Check(supply.Destroyed && !wearer.inventory.innerContainer.Contains(supply) && !ammo.CanBeFiredNow && !ammo.TryPrepareShot(),
            "Inventory-fed ammunition must be consumed exactly once and firing must stop when exhausted.");
        ammo.UseAmmo = false;
        Check(ammo.TryPrepareShot(), "Disabling CE ammunition must not require inventory rounds.");
        ammo.Notify_ShotFired();
        Check(inventory.Updates == 3, "Ammo-disabled firing must not consume or refresh nonexistent ammunition.");

        foreach (string invalid in new[] { "orphan", "replacedGun", "destroyedPack", "destroyedMount", "unspawnedMount",
            "deadWearer", "destroyedWearer", "unspawnedWearer", "differentMap", "destroyedGun", "otherInventory" })
        {
            mount.OwnerComp = invalid == "orphan" ? null : comp;
            comp.MountedGun = invalid == "replacedGun" ? new ThingWithComps() : gun;
            pack.Destroyed = invalid == "destroyedPack";
            mount.Destroyed = invalid == "destroyedMount";
            mount.Spawned = invalid != "unspawnedMount";
            wearer.Dead = invalid == "deadWearer";
            wearer.Destroyed = invalid == "destroyedWearer";
            wearer.Spawned = invalid != "unspawnedWearer";
            mount.Map = invalid == "differentMap" ? new Map() : wearer.Map;
            gun.Destroyed = invalid == "destroyedGun";
            Pawn other = new();
            if (invalid == "otherInventory") other.inventory.innerContainer.TryAdd(gun);
            Check(ammo.Wielder == null, $"{invalid}: stale mounts must not impersonate an equipped CE weapon.");
            if (invalid == "otherInventory")
            {
                Check(ammo.Holder == other, "A real inventory owner must take precedence over stale mount ownership.");
                other.inventory.innerContainer.Remove(gun);
            }
        }
        gun.Destroyed = false;
        Pawn nativeOwner = new();
        Pawn result = nativeOwner;
        CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Postfix(ammo, ref result);
        Check(result == nativeOwner, "A native non-null CE owner must never be replaced.");
        gun.Equippable.PrimaryVerb.caster = nativeOwner;
        Check(ammo.Wielder == nativeOwner && ammo.Holder == nativeOwner, "Normal pawn-cast weapons must retain native CE ownership.");
        result = null;
        CombatExtended_AmmoUserOwner_AutoTurretRucksackPatch.Postfix(null, ref result);
        Check(result == null, "Missing ammo components must fail safely.");
    }

    private static void TestShieldPackingOnly()
    {
        foreach (string version in new[] { "1.6", "1.7" })
        {
            XElement shield = XDocument.Parse(Read(version + "/Defs/RucksackDefs.xml")).Root.Elements("ThingDef")
                .Single(def => def.Element("comps")?.Elements("li").Any(comp =>
                    (string)comp.Attribute("Class") == "Rucksacks.CompProperties_DeployedPortableShield") == true);
            Check((string)shield.Element("building")?.Element("deconstructible") == "false",
                version + ": shields must not expose vanilla deconstruction that destroys the stored apparel.");
            XElement props = shield.Element("comps").Elements("li").Single(comp =>
                (string)comp.Attribute("Class") == "Rucksacks.CompProperties_DeployedPortableShield");
            Check((string)props.Element("packedThingDef") == "Rucksack_PortableShield" && (int)props.Element("packTicks") > 0,
                version + ": shields must retain their timed packing/recovery path.");
        }
    }

    private static void TestPassengerInventoryReloadJobs()
    {
        dynamic fixture = Fixture("PassengerInventoryReloadFixture", """
            public static bool Locked = true, Mounted = true;
            private const string VanillaReloadJobDefName = "Reload";
            private const string CombatExtendedReloadWeaponJobDefName = "ReloadWeapon";
            private const string CombatExtendedReloadDriverClassName = "CombatExtended.JobDriver_Reload";
            private static bool IsPassengerMovementLocked(Pawn pawn) => Locked;
            private static bool IsMountedPassenger(Pawn pawn) => Mounted;
            """ + Methods(UtilityFile, "ShouldBlockPassengerJob", "CanMountedPassengerUseWeapons", "IsColonyPrisoner",
                "IsMountedPassengerActiveJob", "IsMountedPassengerCombatJob", "IsMountedPassengerReloadJob",
                "IsMountedPassengerInventoryReloadJob", "IsPassengerMountedSustainJobForCarrier",
                "IsPassengerCarriedJobForCarrier", "PrepareMountedPassengerJob", "IsInPawnInventory"));
        Type type = ((object)fixture).GetType();
        var blocked = type.GetMethod("ShouldBlockPassengerJob").CreateDelegate<Func<Pawn, Job, bool>>();
        var sustain = type.GetMethod("IsPassengerMountedSustainJobForCarrier").CreateDelegate<Func<Pawn, Pawn, bool>>();
        var prepare = type.GetMethod("PrepareMountedPassengerJob").CreateDelegate<Action<Pawn, Job>>();
        Pawn passenger = new(), carrier = new();
        foreach ((string kind, JobDef def) in new[] {
            ("drone", RucksackDefOf.Rucksack_ReloadDroneRucksack),
            ("triage", RucksackDefOf.Rucksack_ReloadTriageRucksack),
            ("mending", RucksackDefOf.Rucksack_ReloadMendingRucksack) })
        foreach (bool transferred in new[] { false, true })
        {
            Thing supply = new() { Spawned = false, Map = null, stackCount = 5 };
            passenger.inventory.innerContainer.TryAdd(supply);
            Job job = new() { def = def, targetA = supply, count = 1 };
            passenger.jobs.curJob = job;
            Check(!blocked(passenger, job) && sustain(passenger, carrier), kind + ": own-inventory reload must start and survive carry maintenance.");
            prepare(passenger, job);
            Check(!job.canUseRangedWeapon, kind + ": allowing a reload must not enable simultaneous ranged combat.");

            RucksackUtility.DroneComp = EquipTestRucksack(passenger, new CompDroneRucksack());
            RucksackUtility.TriageComp = EquipTestRucksack(passenger, new CompTriageRucksack { Charges = 0 });
            RucksackUtility.MendingComp = EquipTestRucksack(passenger, new CompMendingRucksack());
            job.targetB = kind == "drone" ? RucksackUtility.DroneComp.parent :
                kind == "triage" ? RucksackUtility.TriageComp.parent : RucksackUtility.MendingComp.parent;
            JobDriver driver = kind switch {
                "drone" => new JobDriver_ReloadDroneRucksack(),
                "triage" => new JobDriver_ReloadTriageRucksack(),
                _ => new JobDriver_ReloadMendingRucksack()
            };
            driver.pawn = passenger;
            driver.job = job;
            Check(driver.TryMakePreToilReservations(false), kind + ": inventory reload must not require a ground reservation.");
            List<Toil> toils = driver.BuildToils();
            Toil wait = toils.Single(toil => toil.Kind == "wait");
            Check(toils.Count == 2 && !toils.Any(toil => toil.Kind == "goto") && wait.FailConditions.All(condition => !condition()),
                kind + ": a mounted reload must wait in place with its carried supply.");
            int before = supply.stackCount;
            if (transferred)
            {
                carrier.inventory.innerContainer.TryAdd(supply);
                Check(blocked(passenger, job) && !sustain(passenger, carrier) && wait.FailConditions.Any(condition => condition()),
                    kind + ": transferred supplies must revoke job permission and interrupt the wait.");
            }
            toils.Last().initAction();
            int charges = kind == "drone" ? RucksackUtility.DroneComp.DronesRemaining :
                kind == "triage" ? RucksackUtility.TriageComp.Charges : RucksackUtility.MendingComp.Charges;
            Check(transferred ? driver.Failures == 1 && charges == 0 && supply.stackCount == before :
                driver.Failures == 0 && charges > 0 && (supply.Destroyed || supply.stackCount < before),
                kind + ": completion must grant charges only after consuming the passenger's own supply.");

            Thing ground = new() { Map = passenger.Map };
            job.targetA = ground;
            Check(blocked(passenger, job) && !sustain(passenger, carrier), kind + ": even adjacent ground supplies must not allow a moving reload.");
            job.targetA = new LocalTargetInfo();
            Check(blocked(passenger, job), kind + ": a reload with no selected supply must remain blocked.");
        }

        Thing inventorySupply = new() { Spawned = false, Map = null };
        passenger.inventory.innerContainer.TryAdd(inventorySupply);
        Job reload = new() { def = RucksackDefOf.Rucksack_ReloadDroneRucksack, targetA = inventorySupply };
        passenger.IsPrisonerOfColony = true;
        Check(blocked(passenger, reload), "Prisoners must retain the existing mounted-job restrictions.");
        passenger.IsPrisonerOfColony = false;
        type.GetField("Mounted").SetValue(null, false);
        Check(blocked(passenger, reload), "Temporary strap locks must not allow active reload jobs before mounting completes.");
        type.GetField("Mounted").SetValue(null, true);
        foreach (JobDef def in new[] { JobDefOf.AttackStatic, new JobDef { defName = "Reload" }, new JobDef { defName = "ReloadWeapon" } })
            Check(!blocked(passenger, new Job { def = def }), "Existing mounted combat and vanilla/CE weapon reload jobs must stay allowed.");
        Check(blocked(passenger, new Job { def = JobDefOf.Goto }) && blocked(passenger, null),
            "Unrelated movement jobs and missing jobs must stay blocked.");
        passenger.jobs.curJob = new Job { def = RucksackDefOf.Rucksack_PassengerCarried, targetA = carrier };
        Check(!blocked(passenger, passenger.CurJob) && sustain(passenger, carrier), "The normal carried waiting job must remain allowed.");
        type.GetField("Locked").SetValue(null, false);
        Check(!blocked(passenger, new Job { def = JobDefOf.Goto }), "Unmounted pawns must retain normal job behavior.");
        RucksackUtility.DroneComp = null;
        RucksackUtility.TriageComp = null;
        RucksackUtility.MendingComp = null;
    }

    private static void TestPassengerReloadSupplySelection()
    {
        dynamic fixture = Fixture("PassengerReloadSupplyFixture", """
            public static bool Locked = true;
            public static Thing GroundPod;
            private static bool IsPassengerMovementLocked(Pawn pawn) => Locked;
            private static CompTriageRucksack GetTriageRucksackComp(Pawn pawn) => RucksackUtility.TriageComp;
            private static CompMendingRucksack GetMendingRucksackComp(Pawn pawn) => RucksackUtility.MendingComp;
            private static CompDroneRucksack GetDroneRucksackComp(Pawn pawn) => RucksackUtility.DroneComp;
            private static bool CanReloadMendingRucksack(Pawn pawn, CompMendingRucksack comp, out string reason, bool automatic = false)
            { reason = null; return comp?.CanReload == true; }
            private static bool CanReloadDroneRucksack(Pawn pawn, CompDroneRucksack comp, out string reason)
            { reason = null; return comp?.CanReload == true; }
            private static IEnumerable<MendingResourceKind> MendingReloadKinds(CompMendingRucksack comp, bool automatic)
            { yield return MendingResourceKind.Steel; }
            private static Thing FindMapDroneReloadPod(Pawn pawn, ThingDef def, bool forced = false) =>
                CanReloadDroneRucksackFrom(pawn, GroundPod, out _, forced) ? GroundPod : null;
            public static class RucksackReloadPolicyUtility {
            """ + Methods("Source/Utility/RucksackReloadPolicyUtility.cs", "IsPreferred") + "}\n" +
            Methods(UtilityFile, "CanReloadTriageRucksackFrom", "CanReloadMendingRucksackFrom", "CanReloadDroneRucksackFrom",
                "CanReloadTriageRucksack", "IsInPawnInventory", "DroneReloadPodMaxReservations",
                "TryFindTriageReloadMedicine", "TryFindMendingReloadResource", "TryFindDroneReloadPod",
                "FindMapTriageReloadMedicine", "FindMapMendingReloadResource", "FindInventoryDroneReloadPod"));
        Type type = ((object)fixture).GetType();
        var previousDefs = DefDatabase<ThingDef>.AllDefsListForReading;
        foreach (string kind in new[] { "triage", "mending", "drone" })
        {
            Pawn pawn = new();
            ThingDef def = new() { defName = kind == "mending" ? "Steel" : kind, IsMedicine = kind == "triage" };
            DefDatabase<ThingDef>.AllDefsListForReading = new() { def };
            Thing carried = new() { def = def, Spawned = false, Map = null, MarketValue = 20f };
            Thing ground = new() { def = def, Map = pawn.Map, MarketValue = 1f };
            pawn.inventory.innerContainer.TryAdd(carried);
            pawn.Map.listerThings.All.Add(ground);
            type.GetField("GroundPod").SetValue(null, ground);
            RucksackUtility.TriageComp = new() { Charges = 0 };
            RucksackUtility.MendingComp = new();
            RucksackUtility.DroneComp = new();
            RucksackUtility.TriageComp.ReloadFilter.SetAllow(def, true);
            RucksackUtility.MendingComp.ReloadFilter.SetAllow(def, true);
            RucksackUtility.DroneComp.Props.reloadThingDef = def;
            string suffix = kind == "triage" ? "TriageRucksack" : kind == "mending" ? "MendingRucksack" : "DroneRucksack";
            MethodInfo validate = type.GetMethod("CanReload" + suffix + "From");
            bool Allowed(Thing supply, bool forced, out string reason)
            {
                object[] args = kind == "mending" ? new object[] { pawn, supply, null, forced, false } : new object[] { pawn, supply, null, forced };
                bool allowed = (bool)validate.Invoke(null, args);
                reason = (string)args[2];
                return allowed;
            }
            string selectorName = kind == "triage" ? "TryFindTriageReloadMedicine" :
                kind == "mending" ? "TryFindMendingReloadResource" : "TryFindDroneReloadPod";
            object comp = kind == "triage" ? RucksackUtility.TriageComp :
                kind == "mending" ? RucksackUtility.MendingComp : RucksackUtility.DroneComp;
            Thing Select(bool forced)
            {
                object[] args = kind == "mending" ? new object[] { pawn, comp, null, null, forced, false } :
                    new object[] { pawn, comp, null, null, forced };
                bool found = (bool)type.GetMethod(selectorName).Invoke(null, args);
                Check(found == (args[2] != null), kind + ": selection result and selected supply must agree.");
                return (Thing)args[2];
            }
            type.GetField("Locked").SetValue(null, true);
            foreach (bool forced in new[] { false, true })
            {
                Check(Allowed(carried, forced, out _), kind + ": own inventory must remain usable while mounted.");
                Check(!Allowed(ground, forced, out string reason) && reason == "Rucksacks_MountedReloadInventoryOnly",
                    kind + ": even forced reloads must reject ground supplies with a localized reason.");
                Check(Select(forced) == carried, kind + ": cheap ground supplies must not displace the valid carried supply.");
            }
            pawn.inventory.innerContainer.Remove(carried);
            Check(Select(false) == null && Select(true) == null, kind + ": a mounted pawn with only ground supplies must not get a reload job.");
            new Pawn().inventory.innerContainer.TryAdd(carried);
            Check(!Allowed(carried, true, out _), kind + ": a different pawn's inventory must not count as accessible supplies.");
            type.GetField("Locked").SetValue(null, false);
            Check(Allowed(ground, false, out _) && Select(false) == ground, kind + ": normal map reloading must recover after dismounting.");
        }
        DefDatabase<ThingDef>.AllDefsListForReading = previousDefs;
        RucksackUtility.TriageComp = null;
        RucksackUtility.MendingComp = null;
        RucksackUtility.DroneComp = null;
    }
}
