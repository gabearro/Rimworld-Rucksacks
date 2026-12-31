using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using CombatExtended;
using RimWorld;
using Rucksacks;
using Verse;

internal static partial class RegressionTests
{
    private static void TestTurretRecoveryAndControlFixes()
    {
        TestDestroyedTurretRecovery();
        TestDormantTurretTargets();
        TestMountedCeControls();
    }

    private static void TestDestroyedTurretRecovery()
    {
        foreach (bool validOldCell in new[] { true, false })
        {
            Pawn wearer = new() { Position = new IntVec3(80) };
            Apparel pack = new() { Spawned = false, Position = validOldCell ? new IntVec3(2) : IntVec3.Invalid };
            wearer.apparel.Wear(pack);
            dynamic fixture = Fixture("DestroyedTurretFixture", """
                public ThingWithComps parent, mountedGun;
                public RucksackWeaponRecoveryContext weaponRecoveryContext;
                private void ClearMountedGunTrackingState() { }
                private static void RefreshCombatExtendedInventory(Pawn pawn) { }
                """ + Methods(TurretFile, "CaptureWeaponRecoveryContext", "RecoverMountedGunOnDestroyed", "ClearVerbCasters", "ResetVerb"));
            fixture.parent = pack;
            ThingWithComps gun = new() { Spawned = false, Map = null };
            gun.Equippable.PrimaryVerb.caster = new Thing_AutoTurretRucksackMount();
            fixture.mountedGun = gun;
            fixture.CaptureWeaponRecoveryContext();
            wearer.apparel.contents.Remove(pack);
            Check(pack.Wearer == null, "The destruction fixture must remove native-style ownership before PostDestroy.");
            fixture.RecoverMountedGunOnDestroyed(DestroyMode.KillFinalize, wearer.Map);
            Check(gun.Spawned && gun.Map == wearer.Map && gun.Position == wearer.Position && fixture.mountedGun == null,
                "Destroyed worn packs must recover the gun at the captured wearer cell, not stale or invalid apparel coordinates.");
            Check(gun.Equippable.PrimaryVerb.caster == null, "Recovered guns must have no stale hidden caster.");
        }

        Pawn pawn = new();
        Apparel apparel = new() { Spawned = false };
        pawn.apparel.Wear(apparel);
        RucksackWeaponRecoveryContext context = RucksackWeaponRecoveryUtility.Capture(apparel);
        ThingWithComps inventoryGun = new() { Spawned = false };
        GenPlace.Reject = true;
        RucksackWeaponRecoveryUtility.Recover(inventoryGun, context, DestroyMode.KillFinalize);
        Check(pawn.inventory.innerContainer.Contains(inventoryGun) && !inventoryGun.Destroyed,
            "Failed ground recovery must fall back to the wearer's inventory.");
        pawn.inventory.innerContainer.RejectAdds = true;
        ThingWithComps queuedGun = new() { Spawned = false };
        RucksackWeaponRecoveryUtility.Recover(queuedGun, context, DestroyMode.KillFinalize);
        RucksackWeaponRecoveryMapComponent queue = pawn.Map.GetComponent<RucksackWeaponRecoveryMapComponent>();
        Check(queue.GetDirectlyHeldThings().Contains(queuedGun) && queuedGun.holdingOwner != null && !queuedGun.Destroyed,
            "When placement and inventory both fail, a persistent map holder must retain the actual weapon.");
        Find.TickManager.TicksGame = 60;
        queue.MapComponentTick();
        Check(queue.GetDirectlyHeldThings().Contains(queuedGun), "A failed retry must preserve queue ownership.");
        queue.ExposeData();
        Check(Read("Source/Map/RucksackWeaponRecoveryMapComponent.cs").Contains("Scribe_Deep.Look(ref pendingWeapons"),
            "Queued weapons must be deep-saved, not kept in an unsaved static list.");
        GenPlace.Reject = false;
        Find.TickManager.TicksGame = 120;
        queue.MapComponentTick();
        Check(queuedGun.Spawned && queuedGun.Map == pawn.Map && queuedGun.holdingOwner == null && queue.GetDirectlyHeldThings().Count == 0,
            "A later successful retry must spawn the retained weapon exactly once.");
        pawn.Spawned = false;
        pawn.Map = null;
        pawn.inventory.innerContainer.RejectAdds = false;
        ThingWithComps offMapGun = new() { Spawned = false };
        RucksackWeaponRecoveryUtility.Recover(offMapGun, RucksackWeaponRecoveryUtility.Capture(apparel), DestroyMode.KillFinalize);
        Check(pawn.inventory.innerContainer.Contains(offMapGun), "Off-map worn-pack destruction must retain the gun in inventory.");
        ThingWithComps vanished = new() { Spawned = false };
        RucksackWeaponRecoveryUtility.Recover(vanished, context, DestroyMode.Vanish);
        Check(vanished.Destroyed, "Explicit Vanish destruction must retain its existing cleanup semantics.");
        CompAutoTurretRucksack comp = new();
        apparel.Components[typeof(CompAutoTurretRucksack)] = comp;
        ThingWithComps_Destroy_AutoTurretRucksackPatch.Prefix(apparel);
        Check(comp.RecoveryCaptures == 1, "The native destruction prefix must capture context before ownership removal.");
        apparel.Destroyed = true;
        ThingWithComps_Destroy_AutoTurretRucksackPatch.Prefix(apparel);
        Check(comp.RecoveryCaptures == 1, "Repeated destruction must not overwrite the captured context.");
    }

    private static void TestDormantTurretTargets()
    {
        object fixture = Fixture("DormantTurretFixture", """
            private static bool CanMountedTurretHitTarget(Pawn pawn, Thing_AutoTurretRucksackMount caster, Verb verb, Thing target, out string reason)
            { reason = null; return true; }
            """ + Methods(TurretFile, "CanShootTarget", "IsThreatTarget", "IsInVerbRange"));
        MethodInfo canShoot = fixture.GetType().GetMethod("CanShootTarget");
        Pawn wearer = new();
        foreach (Thing target in new Thing[] { new TargetablePawn(), new TargetableStructure() })
        {
            target.Map = wearer.Map;
            target.IsHostile = true;
            target.Dormant = true;
            bool Allowed(bool forced) => (bool)canShoot.Invoke(null, new object[] { wearer, null, target, new Verb(), 900f, forced, true });
            Check(!Allowed(false), "Dormant structures and sleeping mechs must not be automatically acquired.");
            Check(Allowed(true), "A deliberate forced attack must still allow a dormant hostile target.");
            target.Dormant = false;
            Check(Allowed(false), "An awakened target must become eligible for automatic fire.");
            target.IsHostile = false;
            Check(!Allowed(false) && !Allowed(true), "Captured or otherwise nonhostile pawn/threat targets must remain rejected.");
        }
    }

    private static dynamic MountedCeControlFixture()
    {
        string accessors = Parse(TurretFile).DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(node => node.Identifier.Text == "CombatExtendedAmmoAccessors")
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword))).NormalizeWhitespace().ToFullString();
        return Fixture("MountedCeControlsFixture", """
            public Pawn Wearer = new();
            public ThingWithComps parent = new(), mountedGun = new() { def = new ThingDef() };
            public Thing_AutoTurretRucksackMount turretMount = new();
            public CompProperties_AutoTurretRucksack Props = new();
            public RucksackReloadTimer ceReloadTimer = new();
            public bool manualCeReload, holdFire = true;
            public int nextAmmoReloadTick, lastWearerTick = -1, nextTargetScanTick, nextAllowedFireTick, Shots, Refreshes;
            private static readonly BindingFlags InstancePublic = BindingFlags.Instance | BindingFlags.Public;
            private static readonly Dictionary<Type, CombatExtendedAmmoAccessors> ceAmmoAccessorsByType = new();
            private ThingComp TryGetCombatExtendedAmmoUser(ThingWithComps gun) => gun?.GetComp<CombatExtended.CompAmmoUser>();
            private static void PrepareVerbs(CompEquippable comp, Thing caster) => comp.PrimaryVerb.caster = caster;
            private void RefreshCombatExtendedInventory(Pawn pawn) { Refreshes++; }
            private void ResetWarmup() { }
            private static bool IsOperational(Pawn pawn) => pawn != null && pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.InMentalState;
            private static bool IsTurretOperational(Pawn pawn) => pawn != null && pawn.Spawned;
            private static bool IsMountedGunAuthorized(Pawn pawn, ThingWithComps gun) => gun != null && !gun.Destroyed;
            private CompEquippable MountedGunComp() => mountedGun.Equippable;
            private Thing_AutoTurretRucksackMount EnsureTurretMount(Pawn pawn) => turretMount;
            private void ApplyCombatExtendedTurretSettings() { }
            private float EffectiveAutoSearchRadius(Verb verb) => 45f;
            private void ClearInvalidTrackedTargets(Pawn pawn, Thing_AutoTurretRucksackMount mount, Verb verb, float radius) { }
            private bool CanRetainTrackedTarget(Pawn pawn, Thing_AutoTurretRucksackMount mount, Thing target, Verb verb, float radius) => true;
            private static int CooldownTicksFor(Verb verb, Pawn pawn) => 1;
            private void ClearMountedGunTrackingState() { manualCeReload = false; }
            private void DestroyTurretMount() { manualCeReload = false; ceReloadTimer.Reset(); }
            private void TryShootTarget(Pawn pawn, CompEquippable comp, Thing_AutoTurretRucksackMount caster) { Shots++; }
            """ + accessors + Methods(TurretFile, "CanChangeMountedWeapon", "CreateCombatExtendedFireModeCommand", "CombatExtendedAmmoCommands",
                "TryStartManualCombatExtendedReload", "TryEnsureCombatExtendedAmmoReady", "GetCombatExtendedAmmoAccessors", "NotifyWearerTick", "TickMountedGun", "ResetVerb"));
    }

    private static void TestMountedCeControls()
    {
        dynamic fixture = MountedCeControlFixture();
        ThingWithComps gun = fixture.mountedGun;
        Pawn wearer = fixture.Wearer;
        CompFireModes modes = new() { parent = gun };
        Command_Action modeCommand = fixture.CreateCombatExtendedFireModeCommand(modes);
        modeCommand.action();
        ((FloatMenu)Find.WindowStack.Last).Options[2].action();
        Check(modes.CurrentFireMode == FireMode.FullAuto, "The fire-mode menu must change the mounted weapon's native CE mode.");
        Check(!RucksackCombatExtendedWeaponUtility.SetFireMode(modes, "BurstFire"), "Wrong-type fire modes must be rejected.");
        modeCommand.action();
        FloatMenu staleMenu = (FloatMenu)Find.WindowStack.Last;
        fixture.mountedGun = new ThingWithComps();
        staleMenu.Options[0].action();
        Check(modes.CurrentFireMode == FireMode.FullAuto, "Stale weapon menus must not change a dismounted or replaced weapon.");
        fixture.mountedGun = gun;
        gun.Equippable.PrimaryVerb.Bursting = true;
        Check(((Command_Action)fixture.CreateCombatExtendedFireModeCommand(modes)).DisabledReason != null,
            "A fire-mode change must not alter an in-progress burst.");
        gun.Equippable.PrimaryVerb.Bursting = false;

        ThingDef ap = new() { defName = "AP" }, hp = new() { defName = "HP" };
        CompAmmoUser ammo = new() { parent = gun, CurrentAmmo = ap, SelectedAmmo = ap };
        ammo.CurAmmoSet.ammoTypes.AddRange(new[] { new AmmoLink { ammo = ap }, new AmmoLink { ammo = hp } });
        gun.Components[typeof(CompAmmoUser)] = ammo;
        wearer.inventory.innerContainer.TryAdd(new Thing { def = ap, stackCount = 20, Spawned = false });
        wearer.inventory.innerContainer.TryAdd(new Thing { def = hp, stackCount = 5, Spawned = false });
        Command_Action[] Commands() => ((IEnumerable<Gizmo>)fixture.CombatExtendedAmmoCommands(ammo)).Cast<Command_Action>().ToArray();
        Command_Action[] commands = Commands();
        Check(commands.Length == 2 && commands[0].defaultLabel == "Rucksacks_CeTurretAmmoCount" && commands[1].DisabledReason == null,
            "Mounted CE controls must expose magazine status, ammunition selection, and a usable partial-magazine reload command.");
        commands[0].action();
        ((FloatMenu)Find.WindowStack.Last).Options[1].action();
        Check(ammo.SelectedAmmo == hp && fixture.manualCeReload && ammo.Unloads == 0 && ammo.CurMagCount == 4,
            "Selecting a carried ammunition type must start a timed switch without instantly unloading or converting remaining rounds.");
        void Tick(int tick) { Find.TickManager.TicksGame = tick; fixture.NotifyWearerTick(); }
        Tick(1000);
        Scribe_Values.Loading = false;
        ((RucksackReloadTimer)fixture.ceReloadTimer).ExposeData();
        bool pending = fixture.manualCeReload;
        Scribe_Values.Look(ref pending, "manualCeReload");
        Scribe_Values.Loading = true;
        RucksackReloadTimer restoredTimer = new();
        restoredTimer.ExposeData();
        pending = false;
        Scribe_Values.Look(ref pending, "manualCeReload");
        Scribe_Values.Loading = false;
        fixture.ceReloadTimer = restoredTimer;
        fixture.manualCeReload = pending;
        Check(pending && restoredTimer.TicksRemaining(1000) == 120, "A saved manual reload must retain its intent and original deadline.");
        Tick(1119);
        Check(ammo.Loads == 0 && ammo.Unloads == 0, "Manual reloads must wait their complete duration, even with a loaded magazine.");
        Tick(1120);
        Check(ammo.Loads == 1 && ammo.Unloads == 1 && ammo.CurrentAmmo == hp && ammo.CurMagCount == 5 &&
            RucksackCombatExtendedWeaponUtility.CarriedAmmoCount(wearer, ap) == 24,
            "Ammunition switching must refund old rounds through native unloading and consume only the selected carried ammunition.");
        Check(gun.Equippable.PrimaryVerb.caster == fixture.turretMount && fixture.Shots == 0 && fixture.Refreshes == 1,
            "Hold Fire must allow manual reload progress without firing or leaving the gun's caster changed.");
        wearer.inventory.innerContainer.TryAdd(new Thing { def = hp, stackCount = 10, Spawned = false });
        Commands()[1].action();
        Tick(1200);
        Tick(1320);
        Check(ammo.CurMagCount == 10 && ammo.Unloads == 1 && RucksackCombatExtendedWeaponUtility.CarriedAmmoCount(wearer, hp) == 5,
            "A normal top-off must keep loaded rounds and consume only the missing capacity.");
        Check(Commands()[1].DisabledReason != null, "A full selected magazine must disable redundant reloads.");
        Check(!RucksackCombatExtendedWeaponUtility.SelectAmmo(ammo, new ThingDef()), "Incompatible ammunition must not be selectable.");
        ammo.CurMagCount = 0;
        Commands()[1].action();
        Tick(1400);
        wearer.inventory.innerContainer.ClearAndDestroyContents();
        Tick(1520);
        Check(ammo.Loads == 2 && !fixture.manualCeReload && ammo.CurMagCount == 0,
            "Losing selected supplies during a reload must not create rounds or silently switch ammunition types.");

        ammo.UseAmmo = false;
        ammo.MagSize = 3;
        ((AmmoProps)ammo.props).reloadOneAtATime = true;
        ((IEnumerable<Gizmo>)fixture.CombatExtendedAmmoCommands(ammo)).Cast<Command_Action>().Single().action();
        foreach (int tick in new[] { 2000, 2120, 2121, 2241, 2242, 2362 }) Tick(tick);
        Check(ammo.CurMagCount == 3 && ammo.Loads == 5 && !fixture.manualCeReload,
            "Manual one-round reloads must keep their per-round timing and fill ammo-disabled magazines without consuming supplies.");
        foreach (string interruption in new[] { "downed", "mental" })
        {
            ammo.CurMagCount = 0;
            ((AmmoProps)ammo.props).reloadOneAtATime = false;
            ((IEnumerable<Gizmo>)fixture.CombatExtendedAmmoCommands(ammo)).Cast<Command_Action>().Single().action();
            int start = interruption == "downed" ? 3000 : 4000;
            Tick(start);
            wearer.Downed = interruption == "downed";
            wearer.InMentalState = interruption == "mental";
            Tick(start + 10);
            Check(!fixture.manualCeReload && !fixture.ceReloadTimer.Active && ammo.CurMagCount == 0,
                $"{interruption}: an incapacitated wearer must cancel manual reloads without granting rounds.");
            wearer.Downed = false;
            wearer.InMentalState = false;
        }
        Check(Read(TurretFile).Contains("Scribe_Values.Look(ref manualCeReload"), "Manual reload intent must be saved alongside the reload timer.");
    }
}
