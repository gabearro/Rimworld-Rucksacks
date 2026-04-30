using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class CompProperties_AutoTurretRucksack : CompProperties
    {
        public int targetScanIntervalTicks = 30;
        public int ammoReloadIntervalTicks = 60;
        public int lockOnTicks = 60;
        public float targetSearchRadius = 45f;

        public CompProperties_AutoTurretRucksack()
        {
            compClass = typeof(CompAutoTurretRucksack);
        }
    }

    public class CompAutoTurretRucksack : ThingComp
    {
        private enum RucksackCeAimMode
        {
            Aimed,
            Suppression,
            Snapshot
        }

        private enum RucksackCeTargetMode
        {
            Anywhere,
            Torso,
            Head,
            Legs
        }

        private const string CombatExtendedAmmoUserClassName = "CombatExtended.CompAmmoUser";
        private const string CombatExtendedFireModesClassName = "CombatExtended.CompFireModes";
        private const string CombatExtendedAimModeClassName = "CombatExtended.AimMode";
        private const string CombatExtendedTargettingModeClassName = "CombatExtended.TargettingMode";
        private const string AutoTurretMountDefName = "Rucksack_AutoTurretMount";
        private const float MountedGunDrawScale = 0.66f;
        private const float AimingConeAltitudeOffset = 0.2f;

        private ThingWithComps mountedGun;
        private Thing_AutoTurretRucksackMount turretMount;
        private ThingDef legacyConfiguredGunDef;
        private bool holdFire;
        private bool forceTargetingActive;
        private int nextTargetScanTick;
        private int nextAllowedFireTick;
        private int nextAmmoReloadTick;
        private int lastWearerTick = -1;
        private Thing lastAttackedTarget;
        private int lastAttackTargetTick = -99999;
        private Thing forcedTarget;
        private Thing lockOnTarget;
        private int lockOnStartTick = -99999;
        private Thing warmupTarget;
        private int warmupStartTick = -99999;
        private int warmupCompleteTick = -99999;
        private RucksackCeAimMode ceAimMode = RucksackCeAimMode.Aimed;
        private RucksackCeTargetMode ceTargetMode = RucksackCeTargetMode.Anywhere;
        private bool hostileGeneratedWeaponChecked;

        private static readonly BindingFlags InstancePublic = BindingFlags.Instance | BindingFlags.Public;
        private static readonly BindingFlags InstanceAll = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Dictionary<Type, CombatExtendedAmmoAccessors> ceAmmoAccessorsByType =
            new Dictionary<Type, CombatExtendedAmmoAccessors>();
        private static readonly Dictionary<Type, CombatExtendedFireModeAccessors> ceFireModeAccessorsByType =
            new Dictionary<Type, CombatExtendedFireModeAccessors>();

        public CompProperties_AutoTurretRucksack Props => (CompProperties_AutoTurretRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public ThingWithComps MountedGun => mountedGun;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref mountedGun, "mountedGun");
            Scribe_References.Look(ref turretMount, "turretMount");
            Scribe_Defs.Look(ref legacyConfiguredGunDef, "configuredGunDef");
            Scribe_Values.Look(ref holdFire, "holdFire");
            Scribe_Values.Look(ref nextTargetScanTick, "nextTargetScanTick");
            Scribe_Values.Look(ref nextAllowedFireTick, "nextAllowedFireTick");
            Scribe_Values.Look(ref nextAmmoReloadTick, "nextAmmoReloadTick");
            Scribe_References.Look(ref lastAttackedTarget, "lastAttackedTarget");
            Scribe_Values.Look(ref lastAttackTargetTick, "lastAttackTargetTick", -99999);
            Scribe_References.Look(ref forcedTarget, "forcedTarget");
            Scribe_References.Look(ref lockOnTarget, "lockOnTarget");
            Scribe_Values.Look(ref lockOnStartTick, "lockOnStartTick", -99999);
            Scribe_References.Look(ref warmupTarget, "warmupTarget");
            Scribe_Values.Look(ref warmupStartTick, "warmupStartTick", -99999);
            Scribe_Values.Look(ref warmupCompleteTick, "warmupCompleteTick", -99999);
            Scribe_Values.Look(ref ceAimMode, "ceAimMode", RucksackCeAimMode.Aimed);
            Scribe_Values.Look(ref ceTargetMode, "ceTargetMode", RucksackCeTargetMode.Anywhere);
            Scribe_Values.Look(ref hostileGeneratedWeaponChecked, "hostileGeneratedWeaponChecked");

            if (Scribe.mode == LoadSaveMode.PostLoadInit && !IsValidMountedGun(mountedGun))
            {
                mountedGun = null;
                turretMount = null;
            }
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            DestroyTurretMount();
        }

        public override void Notify_WearerDied()
        {
            base.Notify_WearerDied();
            DestroyTurretMount();
        }

        public override void Notify_Downed()
        {
            base.Notify_Downed();
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            DestroyTurretMount();
        }

        public override void CompTick()
        {
            base.CompTick();
            NotifyWearerTick();
        }

        public void NotifyWearerTick()
        {
            int ticksGame = Find.TickManager.TicksGame;
            if (lastWearerTick == ticksGame)
            {
                return;
            }
            lastWearerTick = ticksGame;

            Pawn wearer = Wearer;
            if (!IsTurretOperational(wearer))
            {
                DestroyTurretMount();
                return;
            }

            CompEquippable gunComp = MountedGunComp();
            if (gunComp == null)
            {
                DestroyTurretMount();
                return;
            }

            Thing_AutoTurretRucksackMount caster = EnsureTurretMount(wearer);
            if (caster == null)
            {
                return;
            }

            PrepareVerbs(gunComp, caster);
            ApplyCombatExtendedTurretSettings();
            gunComp.VerbTracker.VerbsTick();

            if (holdFire || ticksGame < nextTargetScanTick)
            {
                return;
            }

            nextTargetScanTick = ticksGame + Mathf.Max(5, Props.targetScanIntervalTicks);
            TryShootTarget(wearer, gunComp, caster);
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Faction != Faction.OfPlayer || wearer.Dead || wearer.Downed || wearer.InMentalState)
            {
                yield break;
            }

            if (mountedGun == null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Mount turret weapon",
                    defaultDesc = "Attach a carried or equipped ranged weapon to this rucksack's auto turret mount.",
                    icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/AutoTurretRucksack", reportFailure: false) ?? TexCommand.Attack,
                    action = OpenMountMenu
                };
            }
            else
            {
                yield return new Command_Action
                {
                    defaultLabel = "Mounted turret: " + mountedGun.LabelCap,
                    defaultDesc = "The rucksack auto turret is using this mounted weapon. Click for weapon options.",
                    icon = mountedGun.def.uiIcon ?? TexCommand.Attack,
                    action = OpenMountedGunMenu
                };

                Command_Action targetCommand = new Command_Action
                {
                    defaultLabel = forcedTarget == null ? "Set turret target" : "Retarget turret",
                    defaultDesc = "Select a target for the mounted weapon. The targeting range will be shown while selecting.",
                    icon = TexCommand.Attack,
                    action = BeginTargetingForcedTarget
                };
                if (holdFire)
                {
                    targetCommand.Disable("The turret is holding fire.");
                }
                yield return targetCommand;

                if (forcedTarget != null)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = "Clear turret target",
                        defaultDesc = "Clear the forced target and let the rucksack turret automatically acquire hostiles.",
                        icon = TexCommand.DesirePower,
                        action = ClearForcedTarget
                    };
                }

                if (TryGetCombatExtendedFireModes(mountedGun, out ThingComp fireModesComp, out CombatExtendedFireModeAccessors fireModeAccessors))
                {
                    yield return CreateCombatExtendedAimModeCommand(fireModesComp, fireModeAccessors);
                    yield return CreateCombatExtendedTargetModeCommand(fireModesComp, fireModeAccessors);
                }
            }

            Command_Toggle holdFireCommand = new Command_Toggle
            {
                defaultLabel = "Auto turret hold fire",
                defaultDesc = "Prevent this rucksack turret from automatically engaging targets.",
                icon = TexCommand.DesirePower,
                isActive = () => holdFire,
                toggleAction = () =>
                {
                    holdFire = !holdFire;
                    if (holdFire)
                    {
                        ResetWarmup();
                    }
                }
            };

            if (mountedGun == null)
            {
                holdFireCommand.Disable("No weapon is mounted.");
            }

            yield return holdFireCommand;
        }

        public override string CompInspectStringExtra()
        {
            string weapon = mountedGun == null ? "none" : mountedGun.LabelCap.ToString();
            string status = holdFire ? "hold fire" : "active";
            string target = forcedTarget == null ? "auto" : forcedTarget.LabelShortCap;
            string text = "Mounted turret weapon: " + weapon +
                "\nAuto turret: " + status +
                "\nTurret target mode: " + target +
                "\nTurret firing state: " + FiringStateLabel();
            if (TryGetCombatExtendedFireModes(mountedGun, out _, out _))
            {
                text += "\nCE turret accuracy: " + CeAimModeLabel(ceAimMode) +
                    "\nCE turret aiming area: " + CeTargetModeLabel(ceTargetMode);
            }
            return text;
        }

        private void OpenMountMenu()
        {
            Pawn wearer = Wearer;
            List<FloatMenuOption> options = new List<FloatMenuOption>();

            if (wearer == null || mountedGun != null)
            {
                options.Add(new FloatMenuOption("Cannot mount a weapon right now", null));
                Find.WindowStack.Add(new FloatMenu(options));
                return;
            }

            HashSet<ThingWithComps> seen = new HashSet<ThingWithComps>();
            if (wearer.equipment?.AllEquipmentListForReading != null)
            {
                List<ThingWithComps> equipment = wearer.equipment.AllEquipmentListForReading;
                for (int i = 0; i < equipment.Count; i++)
                {
                    AddMountOption(options, wearer, equipment[i], "equipped", seen);
                }
            }

            if (wearer.inventory?.innerContainer != null)
            {
                foreach (Thing thing in wearer.inventory.innerContainer)
                {
                    AddMountOption(options, wearer, thing as ThingWithComps, "inventory", seen);
                }
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("No carried or equipped ranged weapon available", null));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void AddMountOption(List<FloatMenuOption> options, Pawn wearer, ThingWithComps gun, string sourceLabel, HashSet<ThingWithComps> seen)
        {
            if (!IsValidMountedGun(gun) || !seen.Add(gun))
            {
                return;
            }

            ThingWithComps localGun = gun;
            string label = "Mount " + localGun.LabelCap + " (" + sourceLabel + ")";
            options.Add(new FloatMenuOption(label, delegate
            {
                TryMountGun(wearer, localGun);
            }, localGun.def.uiIcon, Color.white));
        }

        private void OpenMountedGunMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            ThingWithComps localGun = mountedGun;
            if (localGun != null)
            {
                options.Add(new FloatMenuOption("Dismount " + localGun.LabelCap, TryDismountGun, localGun.def.uiIcon, Color.white));
            }
            options.Add(new FloatMenuOption(holdFire ? "Disable hold fire" : "Enable hold fire", delegate
            {
                holdFire = !holdFire;
                if (holdFire)
                {
                    ResetWarmup();
                }
            }));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void TryMountGun(Pawn wearer, ThingWithComps gun)
        {
            if (mountedGun != null)
            {
                Messages.Message("A weapon is already mounted.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            if (!IsOperational(wearer) || !IsValidMountedGun(gun))
            {
                Messages.Message("Cannot mount that weapon.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            if (!TryRemoveGunFromPawn(wearer, gun, out string reason))
            {
                Messages.Message(reason ?? "Weapon must be equipped or carried.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            SetMountedGun(wearer, gun);

            Messages.Message("Mounted " + mountedGun.LabelCap + " on the auto turret rucksack.", wearer, MessageTypeDefOf.PositiveEvent, historical: false);
        }

        public bool TryEnsureHostileGeneratedWeapon(Pawn wearer)
        {
            if (hostileGeneratedWeaponChecked)
            {
                return mountedGun != null;
            }

            hostileGeneratedWeaponChecked = true;
            if (mountedGun != null)
            {
                return true;
            }
            if (!IsTurretOperational(wearer) || wearer.Faction == Faction.OfPlayer)
            {
                return false;
            }
            if (!RucksackUtility.TryFindAutoTurretWeaponDefFor(wearer, out ThingDef weaponDef))
            {
                return false;
            }

            ThingWithComps gun = ThingMaker.MakeThing(weaponDef) as ThingWithComps;
            if (!IsValidMountedGun(gun))
            {
                gun?.Destroy(DestroyMode.Vanish);
                return false;
            }

            TrySetGeneratedWeaponQuality(wearer, gun);
            SetMountedGun(wearer, gun);
            return true;
        }

        private void SetMountedGun(Pawn wearer, ThingWithComps gun)
        {
            mountedGun = gun;
            holdFire = false;
            forcedTarget = null;
            lockOnTarget = null;
            ResetWarmup();
            lastAttackedTarget = null;
            nextTargetScanTick = 0;
            nextAllowedFireTick = 0;
            nextAmmoReloadTick = 0;

            CompEquippable gunComp = MountedGunComp();
            if (gunComp != null)
            {
                PrepareVerbs(gunComp, wearer);
            }
            SyncCombatExtendedSettingsFromMountedGun();
            ApplyCombatExtendedTurretSettings();
        }

        private static void TrySetGeneratedWeaponQuality(Pawn wearer, ThingWithComps gun)
        {
            CompQuality quality = gun?.TryGetComp<CompQuality>();
            if (quality == null)
            {
                return;
            }

            QualityCategory category = QualityCategory.Normal;
            float combatPower = wearer?.kindDef?.combatPower ?? 100f;
            if (combatPower >= 180f)
            {
                category = Rand.Chance(0.35f) ? QualityCategory.Excellent : QualityCategory.Good;
            }
            else if (combatPower >= 110f)
            {
                category = Rand.Chance(0.5f) ? QualityCategory.Good : QualityCategory.Normal;
            }
            else if (Rand.Chance(0.25f))
            {
                category = QualityCategory.Poor;
            }

            quality.SetQuality(category, ArtGenerationContext.Outsider);
        }

        private void TryDismountGun()
        {
            Pawn wearer = Wearer;
            if (mountedGun == null)
            {
                return;
            }
            if (!IsOperational(wearer))
            {
                Messages.Message("Cannot dismount the weapon right now.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            ThingWithComps gun = mountedGun;
            mountedGun = null;
            lastAttackedTarget = null;
            forcedTarget = null;
            lockOnTarget = null;
            ResetWarmup();
            ClearVerbCasters(gun.TryGetComp<CompEquippable>());
            DestroyTurretMount();

            if (!GenPlace.TryPlaceThing(gun, wearer.Position, wearer.Map, ThingPlaceMode.Near))
            {
                mountedGun = gun;
                Messages.Message("Could not drop the mounted weapon.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            Messages.Message("Dismounted " + gun.LabelCap + " from the auto turret rucksack.", gun, MessageTypeDefOf.NeutralEvent, historical: false);
        }

        private static bool TryRemoveGunFromPawn(Pawn pawn, ThingWithComps gun, out string reason)
        {
            if (pawn?.equipment?.AllEquipmentListForReading != null && pawn.equipment.AllEquipmentListForReading.Contains(gun))
            {
                pawn.equipment.Remove(gun);
                reason = null;
                return true;
            }

            if (pawn?.inventory?.innerContainer != null && pawn.inventory.innerContainer.Contains(gun))
            {
                pawn.inventory.innerContainer.Remove(gun);
                reason = null;
                return true;
            }

            reason = "Weapon must be equipped or carried by the wearer.";
            return false;
        }

        private CompEquippable MountedGunComp()
        {
            if (!IsValidMountedGun(mountedGun))
            {
                mountedGun = null;
                return null;
            }

            return mountedGun.TryGetComp<CompEquippable>();
        }

        private static bool IsValidMountedGun(ThingWithComps gun)
        {
            return gun != null &&
                !gun.Destroyed &&
                gun.def != null &&
                gun.def.category == ThingCategory.Item &&
                gun.def.IsRangedWeapon &&
                gun.def.Verbs != null &&
                gun.def.Verbs.Count > 0 &&
                !gun.def.destroyOnDrop &&
                gun.TryGetComp<CompEquippable>() != null;
        }

        private static bool IsOperational(Pawn wearer)
        {
            return wearer != null &&
                wearer.Spawned &&
                !wearer.Dead &&
                !wearer.Downed &&
                !wearer.InMentalState &&
                wearer.MapHeld != null &&
                wearer.Faction != null;
        }

        private static bool IsTurretOperational(Pawn wearer)
        {
            return wearer != null &&
                wearer.Spawned &&
                !wearer.Dead &&
                wearer.MapHeld != null &&
                wearer.Faction != null;
        }

        private static void PrepareVerbs(CompEquippable gunComp, Thing caster)
        {
            List<Verb> verbs = gunComp.AllVerbs;
            for (int i = 0; i < verbs.Count; i++)
            {
                Verb verb = verbs[i];
                if (verb == null)
                {
                    continue;
                }

                verb.caster = caster;
                verb.verbTracker = gunComp.VerbTracker;
            }
        }

        private static void ClearVerbCasters(CompEquippable gunComp)
        {
            if (gunComp == null)
            {
                return;
            }

            List<Verb> verbs = gunComp.AllVerbs;
            for (int i = 0; i < verbs.Count; i++)
            {
                if (verbs[i] != null)
                {
                    verbs[i].caster = null;
                }
            }
        }

        private void BeginTargetingForcedTarget()
        {
            Pawn wearer = Wearer;
            CompEquippable gunComp = MountedGunComp();
            Verb verb = gunComp?.PrimaryVerb;
            Thing_AutoTurretRucksackMount caster = EnsureTurretMount(wearer);
            if (!IsOperational(wearer) || mountedGun == null || verb == null || caster == null)
            {
                Messages.Message("No mounted weapon is ready.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            PrepareVerbs(gunComp, caster);
            forceTargetingActive = true;
            TargetingParameters parameters = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetBuildings = true,
                canTargetItems = true,
                canTargetFires = false,
                canTargetLocations = false,
                canTargetSelf = false,
                canTargetAnimals = true,
                canTargetHumans = true,
                canTargetMechs = true,
                canTargetSubhumans = true,
                canTargetEntities = true,
                validator = target => CanForceTarget(wearer, caster, verb, target.Thing, out _)
            };

            Find.Targeter.BeginTargeting(
                parameters,
                target =>
                {
                    forceTargetingActive = false;
                    SetForcedTarget(wearer, caster, verb, target.Thing);
                },
                highlightAction: target => DrawTargetingOverlay(wearer, verb, target),
                targetValidator: target => CanForceTarget(wearer, caster, verb, target.Thing, out _),
                caster: wearer,
                mouseAttachment: TexCommand.Attack,
                onUpdateAction: target => DrawTargetingOverlay(wearer, verb, target));
        }

        private void SetForcedTarget(Pawn wearer, Thing_AutoTurretRucksackMount caster, Verb verb, Thing target)
        {
            if (!CanForceTarget(wearer, caster, verb, target, out string reason))
            {
                Messages.Message(reason ?? "The mounted weapon cannot target that.", MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            forcedTarget = target;
            lockOnTarget = null;
            lockOnStartTick = -99999;
            ResetWarmup();
            nextTargetScanTick = 0;
            Messages.Message("Auto turret target set: " + target.LabelShortCap, target, MessageTypeDefOf.NeutralEvent, historical: false);
        }

        private void ClearForcedTarget()
        {
            forcedTarget = null;
            lockOnTarget = null;
            lockOnStartTick = -99999;
            ResetWarmup();
        }

        private static bool CanForceTarget(Pawn wearer, Thing_AutoTurretRucksackMount caster, Verb verb, Thing target, out string reason)
        {
            reason = null;
            if (wearer == null || verb == null || target == null || target.Destroyed || !target.Spawned)
            {
                reason = "Invalid target.";
                return false;
            }
            if (target == wearer)
            {
                reason = "Cannot target the wearer.";
                return false;
            }
            if (target.Map != wearer.Map)
            {
                reason = "Target is on another map.";
                return false;
            }
            if (target.Position.Fogged(target.Map))
            {
                reason = "Target is not visible.";
                return false;
            }
            if (!IsInVerbRange(wearer, target, verb))
            {
                reason = "Target is outside the mounted weapon's range.";
                return false;
            }
            if (!CanMountedTurretHitTarget(wearer, caster, verb, target, out reason))
            {
                return false;
            }

            return true;
        }

        private static void DrawTargetingOverlay(Pawn wearer, Verb verb, LocalTargetInfo target)
        {
            DrawRangeOverlay(wearer, verb);
            if (target.IsValid)
            {
                verb?.DrawHighlight(target);
                GenDraw.DrawTargetHighlight(target);
            }
        }

        public void DrawSelectionOverlays()
        {
            Pawn wearer = Wearer;
            CompEquippable gunComp = MountedGunComp();
            Verb verb = gunComp?.PrimaryVerb;
            if (!IsOperational(wearer) || verb == null)
            {
                return;
            }

            Thing_AutoTurretRucksackMount caster = EnsureTurretMount(wearer);
            if (caster == null)
            {
                return;
            }

            PrepareVerbs(gunComp, caster);
            DrawRangeOverlay(wearer, verb);
            DrawCurrentTargetOverlay(verb);

            if (forceTargetingActive && Find.Targeter != null && !Find.Targeter.IsTargeting)
            {
                forceTargetingActive = false;
            }
        }

        private static void DrawRangeOverlay(Pawn wearer, Verb verb)
        {
            if (wearer == null || verb?.verbProps == null)
            {
                return;
            }

            verb.verbProps.DrawRadiusRing(wearer.Position, verb);
        }

        private void TryShootTarget(Pawn wearer, CompEquippable gunComp, Thing_AutoTurretRucksackMount caster)
        {
            Verb verb = gunComp?.PrimaryVerb;
            if (verb == null)
            {
                return;
            }

            PrepareVerbs(gunComp, caster);
            int ticksGame = Find.TickManager.TicksGame;
            if (verb.Bursting || ticksGame < nextAllowedFireTick)
            {
                return;
            }

            if (!TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster))
            {
                RucksackDebug.TraceThrottled("auto-turret.ammo." + (parent?.ThingID ?? "null"),
                    "Auto turret mounted weapon is waiting for CE ammo: " + (mountedGun?.LabelCap ?? "null"), 300);
                return;
            }

            if (!verb.Available())
            {
                RucksackDebug.TraceThrottled("auto-turret.verb-unavailable." + (parent?.ThingID ?? "null"),
                    "Auto turret mounted weapon verb is unavailable: " + (mountedGun?.LabelCap ?? "null"), 300);
                return;
            }

            Thing target = FindBestTarget(wearer, caster, verb);
            if (target == null)
            {
                ResetWarmup();
                return;
            }

            if (!IsLockedOnTo(target))
            {
                return;
            }

            if (!CanMountedTurretHitTarget(wearer, caster, verb, target, out _))
            {
                ResetWarmup();
                return;
            }

            LocalTargetInfo targetInfo = new LocalTargetInfo(target);
            if (!IsWarmupComplete(target, verb, wearer))
            {
                return;
            }

            if (verb.TryStartCastOn(targetInfo, targetInfo, surpriseAttack: false, canHitNonTargetPawns: true, preventFriendlyFire: true, nonInterruptingSelfCast: true))
            {
                lastAttackedTarget = target;
                lastAttackTargetTick = ticksGame;
                nextAllowedFireTick = ticksGame + CooldownTicksFor(verb, wearer);
                ResetWarmup();
            }
            else
            {
                RucksackDebug.TraceThrottled("auto-turret.cast-failed." + (parent?.ThingID ?? "null"),
                    "Auto turret mounted weapon could not start firing at " + target.LabelShortCap + ".", 300);
                ResetWarmup();
            }
        }

        private Thing FindBestTarget(Pawn wearer, Thing_AutoTurretRucksackMount caster, Verb verb)
        {
            Map map = wearer.Map;
            if (map == null)
            {
                return null;
            }

            float searchRadius = EffectiveAutoSearchRadius(verb);
            float searchRadiusSq = searchRadius * searchRadius;
            if (forcedTarget != null)
            {
                if (forcedTarget.DestroyedOrNull() || !forcedTarget.Spawned || forcedTarget.Map != wearer.Map)
                {
                    ClearForcedTarget();
                    return null;
                }

                return CanShootTarget(wearer, caster, forcedTarget, verb, searchRadiusSq, forced: true) ? forcedTarget : null;
            }

            Thing bestTarget = null;
            float bestScore = float.MinValue;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn candidate = pawns[i];
                if (!CanShootTarget(wearer, caster, candidate, verb, searchRadiusSq, forced: false))
                {
                    continue;
                }

                float distanceSq = wearer.Position.DistanceToSquared(candidate.Position);
                float score = -distanceSq;
                if (candidate == lastAttackedTarget && Find.TickManager.TicksGame - lastAttackTargetTick < 300)
                {
                    score += 10000f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }

            return bestTarget;
        }

        private bool IsLockedOnTo(Thing target)
        {
            if (target == null)
            {
                return false;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (lockOnTarget != target)
            {
                lockOnTarget = target;
                lockOnStartTick = ticksGame;
                ResetWarmup();
            }

            return ticksGame - lockOnStartTick >= Mathf.Max(0, Props.lockOnTicks);
        }

        private bool IsWarmupComplete(Thing target, Verb verb, Pawn wearer)
        {
            int warmupTicks = WarmupTicksFor(verb, wearer);
            if (warmupTicks <= 0)
            {
                ResetWarmup();
                return true;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (warmupTarget != target || warmupStartTick < 0 || warmupCompleteTick <= warmupStartTick)
            {
                warmupTarget = target;
                warmupStartTick = ticksGame;
                warmupCompleteTick = ticksGame + warmupTicks;
                nextTargetScanTick = warmupCompleteTick;
                return false;
            }

            if (ticksGame < warmupCompleteTick)
            {
                nextTargetScanTick = warmupCompleteTick;
                return false;
            }

            return true;
        }

        private void ResetWarmup()
        {
            warmupTarget = null;
            warmupStartTick = -99999;
            warmupCompleteTick = -99999;
        }

        private static bool CanShootTarget(Pawn wearer, Thing_AutoTurretRucksackMount caster, Thing target, Verb verb, float searchRadiusSq, bool forced)
        {
            if (target == null ||
                target == wearer ||
                !target.Spawned ||
                target.Map != wearer.Map ||
                target.Position.Fogged(target.Map))
            {
                return false;
            }

            Pawn pawnTarget = target as Pawn;
            if (pawnTarget != null && (pawnTarget.Dead || (!forced && pawnTarget.Downed)))
            {
                return false;
            }
            if (!forced && !target.HostileTo(wearer))
            {
                return false;
            }

            float distanceSq = wearer.Position.DistanceToSquared(target.Position);
            if (!forced && distanceSq > searchRadiusSq)
            {
                return false;
            }

            if (!IsInVerbRange(wearer, target, verb))
            {
                return false;
            }

            return CanMountedTurretHitTarget(wearer, caster, verb, target, out _);
        }

        private static bool CanMountedTurretHitTarget(
            Pawn wearer,
            Thing_AutoTurretRucksackMount caster,
            Verb verb,
            Thing target,
            out string reason)
        {
            reason = null;
            if (wearer == null || verb == null || target == null)
            {
                reason = "Invalid target.";
                return false;
            }

            LocalTargetInfo targetInfo = new LocalTargetInfo(target);
            IntVec3 root = caster != null && !caster.Destroyed && caster.Spawned ? caster.Position : wearer.Position;
            if (RucksackCombatExtendedLineOfFireUtility.TryCanHitTarget(
                    verb,
                    root,
                    targetInfo,
                    out bool ceCanHit,
                    out string ceReport))
            {
                if (!ceCanHit)
                {
                    reason = ceReport.NullOrEmpty() ? "Mounted weapon has no CE line of fire." : ceReport;
                }
                return ceCanHit;
            }

            if (!verb.CanHitTargetFrom(root, targetInfo))
            {
                reason = "Mounted weapon has no line of fire.";
                return false;
            }

            return true;
        }

        private static bool IsInVerbRange(Pawn wearer, Thing target, Verb verb)
        {
            if (verb?.verbProps == null)
            {
                return false;
            }

            float distance = wearer.Position.DistanceTo(target.Position);
            return distance <= verb.verbProps.range && distance >= verb.verbProps.minRange;
        }

        private float EffectiveAutoSearchRadius(Verb verb)
        {
            float configuredRadius = Mathf.Max(1f, Props?.targetSearchRadius ?? 1f);
            float weaponRange = Mathf.Max(1f, verb?.verbProps?.range ?? 1f);
            return Mathf.Max(configuredRadius, weaponRange);
        }

        private static int CooldownTicksFor(Verb verb, Pawn wearer)
        {
            if (verb?.verbProps == null)
            {
                return 60;
            }

            return Mathf.Max(1, verb.verbProps.AdjustedCooldownTicks(verb, wearer));
        }

        private static int WarmupTicksFor(Verb verb, Pawn wearer)
        {
            if (verb == null || verb.WarmupTime <= 0f)
            {
                return 0;
            }

            float warmupSeconds = verb.WarmupTime;
            if (wearer != null && !wearer.Downed)
            {
                warmupSeconds *= Mathf.Max(0f, wearer.GetStatValue(StatDefOf.AimingDelayFactor));
            }

            return Mathf.Max(1, GenTicks.SecondsToTicks(warmupSeconds));
        }

        public void DrawMountedGun(Vector3 pawnDrawPos, Rot4 facing)
        {
            if (mountedGun == null || Wearer == null || !IsValidMountedGun(mountedGun))
            {
                return;
            }

            DrawMountedGunAt(TurretDrawLoc(pawnDrawPos, facing), AimAngleFor(facing));
        }

        public Vector3 TurretCasterDrawPos
        {
            get
            {
                Pawn wearer = Wearer;
                if (wearer == null)
                {
                    if (turretMount != null && !turretMount.Destroyed)
                    {
                        Vector3 fallback = turretMount.Position.ToVector3Shifted();
                        fallback.y = Altitudes.AltitudeFor(AltitudeLayer.Item) + 0.11f;
                        return fallback;
                    }

                    return Vector3.zero;
                }

                return TurretDrawLoc(wearer.DrawPos, wearer.Rotation);
            }
        }

        private void DrawMountedGunAt(Vector3 drawLoc, float aimAngle)
        {
            Graphic graphic = mountedGun.Graphic;
            if (graphic == null)
            {
                return;
            }

            float angle = aimAngle - 90f;
            Mesh mesh = MeshPool.plane10;
            if (aimAngle > 200f && aimAngle < 340f)
            {
                mesh = MeshPool.plane10Flip;
                angle -= 180f;
                angle -= mountedGun.def.equippedAngleOffset;
            }
            else
            {
                angle += mountedGun.def.equippedAngleOffset;
            }

            Material material = graphic.MatSingleFor(mountedGun);
            if (material == null)
            {
                return;
            }

            Vector3 scale = new Vector3(
                Mathf.Max(0.1f, graphic.drawSize.x * MountedGunDrawScale),
                1f,
                Mathf.Max(0.1f, graphic.drawSize.y * MountedGunDrawScale));
            Matrix4x4 matrix = Matrix4x4.TRS(drawLoc, Quaternion.AngleAxis(angle % 360f, Vector3.up), scale);
            Graphics.DrawMesh(mesh, matrix, material, 0);
        }

        private Vector3 TurretDrawLoc(Vector3 pawnDrawPos, Rot4 facing)
        {
            Vector3 drawLoc = pawnDrawPos + MountedGunDrawOffset(facing);
            drawLoc.y += 0.11f;
            return drawLoc;
        }

        private float AimAngleFor(Rot4 facing)
        {
            Pawn wearer = Wearer;
            Thing target = CurrentDrawTarget();
            if (wearer != null && target != null && !target.DestroyedOrNull() && target.Spawned && target.Map == wearer.Map)
            {
                Vector3 delta = target.DrawPos - wearer.DrawPos;
                if (delta.MagnitudeHorizontalSquared() > 0.001f)
                {
                    return delta.AngleFlat();
                }
            }

            return FacingAngle(facing);
        }

        private Thing CurrentDrawTarget()
        {
            if (forcedTarget != null)
            {
                return forcedTarget;
            }
            if (warmupTarget != null)
            {
                return warmupTarget;
            }
            if (lockOnTarget != null)
            {
                return lockOnTarget;
            }
            if (lastAttackedTarget != null && Find.TickManager.TicksGame - lastAttackTargetTick < 360)
            {
                return lastAttackedTarget;
            }
            return null;
        }

        private string FiringStateLabel()
        {
            if (mountedGun == null)
            {
                return "no mounted weapon";
            }
            if (holdFire)
            {
                return "holding fire";
            }

            Thing target = CurrentDrawTarget();
            if (target == null || target.DestroyedOrNull() || !target.Spawned)
            {
                return "scanning";
            }

            if (lockOnTarget == target)
            {
                int requiredTicks = Mathf.Max(0, Props?.lockOnTicks ?? 0);
                if (requiredTicks > 0)
                {
                    int elapsedTicks = Mathf.Max(0, Find.TickManager.TicksGame - lockOnStartTick);
                    if (elapsedTicks < requiredTicks)
                    {
                        int percent = Mathf.Clamp(Mathf.FloorToInt(elapsedTicks * 100f / requiredTicks), 0, 99);
                        return "locking " + target.LabelShortCap + " (" + percent + "%)";
                    }
                }
            }

            if (warmupTarget == target)
            {
                int requiredTicks = warmupCompleteTick - warmupStartTick;
                if (requiredTicks > 0)
                {
                    int elapsedTicks = Mathf.Max(0, Find.TickManager.TicksGame - warmupStartTick);
                    if (elapsedTicks < requiredTicks)
                    {
                        int percent = Mathf.Clamp(Mathf.FloorToInt(elapsedTicks * 100f / requiredTicks), 0, 99);
                        return "aiming " + target.LabelShortCap + " (" + percent + "%)";
                    }
                }
            }

            return "tracking " + target.LabelShortCap;
        }

        private void DrawCurrentTargetOverlay(Verb verb)
        {
            Pawn wearer = Wearer;
            Thing target = CurrentDrawTarget();
            if (wearer == null || target == null || target.DestroyedOrNull() || !target.Spawned || target.Map != wearer.Map)
            {
                return;
            }

            LocalTargetInfo targetInfo = new LocalTargetInfo(target);
            verb?.DrawHighlight(targetInfo);
            GenDraw.DrawTargetHighlight(targetInfo);
            DrawAimingCone(wearer, target, verb);
            GenDraw.DrawLineBetween(TurretCasterDrawPos, target.TrueCenter(), SimpleColor.Yellow, 0.2f);
        }

        private void DrawAimingCone(Pawn wearer, Thing target, Verb verb)
        {
            if (wearer == null || target == null || verb?.verbProps == null || !verb.verbProps.drawAimPie ||
                !TryGetAimingConeDegrees(target, out int degreesWide))
            {
                return;
            }

            Vector3 origin = TurretCasterDrawPos;
            if (origin == Vector3.zero)
            {
                origin = wearer.DrawPos;
            }

            Vector3 delta = target.TrueCenter() - origin;
            if (delta.MagnitudeHorizontalSquared() <= 0.001f)
            {
                return;
            }

            origin.y += AimingConeAltitudeOffset;
            GenDraw.DrawAimPieRaw(origin, delta.AngleFlat(), degreesWide);
        }

        private bool TryGetAimingConeDegrees(Thing target, out int degreesWide)
        {
            degreesWide = 0;
            int ticksGame = Find.TickManager.TicksGame;

            if (warmupTarget == target && warmupCompleteTick > warmupStartTick && ticksGame < warmupCompleteTick)
            {
                degreesWide = AimingConeDegrees(warmupCompleteTick - ticksGame, warmupCompleteTick - warmupStartTick);
                return degreesWide > 0;
            }

            int lockOnTicks = Mathf.Max(0, Props?.lockOnTicks ?? 0);
            if (lockOnTarget == target && lockOnTicks > 0)
            {
                int elapsedTicks = Mathf.Max(0, ticksGame - lockOnStartTick);
                if (elapsedTicks < lockOnTicks)
                {
                    degreesWide = AimingConeDegrees(lockOnTicks - elapsedTicks, lockOnTicks);
                    return degreesWide > 0;
                }
            }

            return false;
        }

        private static int AimingConeDegrees(int ticksRemaining, int initialTicks)
        {
            if (ticksRemaining <= 0 || initialTicks <= 0)
            {
                return 0;
            }

            return Mathf.Clamp(Mathf.CeilToInt(ticksRemaining * AimingConePieSizeFactor(initialTicks)), 1, 360);
        }

        private static float AimingConePieSizeFactor(int initialTicks)
        {
            if (initialTicks < 300)
            {
                return 1f;
            }
            if (initialTicks < 450)
            {
                return 0.75f;
            }
            return 0.5f;
        }

        private static float FacingAngle(Rot4 facing)
        {
            if (facing == Rot4.East)
            {
                return 90f;
            }
            if (facing == Rot4.South)
            {
                return 180f;
            }
            if (facing == Rot4.West)
            {
                return 270f;
            }
            return 0f;
        }

        private Vector3 MountedGunDrawOffset(Rot4 facing)
        {
            if (facing == Rot4.East)
            {
                return new Vector3(-0.3f + SideBodyTypeOffset(facing), 0f, 0.16f);
            }
            if (facing == Rot4.West)
            {
                return new Vector3(0.3f + SideBodyTypeOffset(facing), 0f, 0.16f);
            }
            if (facing == Rot4.South)
            {
                return new Vector3(0f, 0f, -0.05f);
            }
            return new Vector3(0f, 0f, 0.16f);
        }

        private float SideBodyTypeOffset(Rot4 facing)
        {
            Pawn wearer = Wearer;
            if (wearer?.story?.bodyType == null)
            {
                return 0f;
            }

            float eastOffset = 0f;
            if (wearer.story.bodyType == BodyTypeDefOf.Thin)
            {
                eastOffset = 0.05f;
            }
            else if (wearer.story.bodyType == BodyTypeDefOf.Hulk)
            {
                eastOffset = -0.1f;
            }
            else if (wearer.story.bodyType == BodyTypeDefOf.Fat)
            {
                eastOffset = -0.15f;
            }

            return facing == Rot4.West ? -eastOffset : eastOffset;
        }

        private Thing_AutoTurretRucksackMount EnsureTurretMount(Pawn wearer)
        {
            if (!IsTurretOperational(wearer) || mountedGun == null)
            {
                DestroyTurretMount();
                return null;
            }

            if (turretMount != null && (turretMount.Destroyed || !turretMount.Spawned || turretMount.Map != wearer.Map))
            {
                DestroyTurretMount();
            }

            if (turretMount == null)
            {
                ThingDef mountDef = DefDatabase<ThingDef>.GetNamedSilentFail(AutoTurretMountDefName);
                if (mountDef == null)
                {
                    RucksackDebug.TraceThrottled("auto-turret.mount-def-missing",
                        "Missing auto turret rucksack mount ThingDef: " + AutoTurretMountDefName, 1800);
                    return null;
                }

                turretMount = ThingMaker.MakeThing(mountDef) as Thing_AutoTurretRucksackMount;
                if (turretMount == null)
                {
                    RucksackDebug.TraceThrottled("auto-turret.mount-def-invalid",
                        "Auto turret rucksack mount ThingDef has the wrong thingClass: " + AutoTurretMountDefName, 1800);
                    return null;
                }

                turretMount.OwnerComp = this;
                turretMount.SetFaction(wearer.Faction);
                GenSpawn.Spawn(turretMount, wearer.Position, wearer.Map, WipeMode.Vanish);
            }

            turretMount.OwnerComp = this;
            if (turretMount.Position != wearer.Position)
            {
                turretMount.Position = wearer.Position;
            }
            if (turretMount.Rotation != wearer.Rotation)
            {
                turretMount.Rotation = wearer.Rotation;
            }

            return turretMount;
        }

        private void DestroyTurretMount()
        {
            if (turretMount != null && !turretMount.Destroyed)
            {
                turretMount.Destroy(DestroyMode.Vanish);
            }

            turretMount = null;
            forceTargetingActive = false;
            ResetWarmup();
        }

        private Command_Action CreateCombatExtendedAimModeCommand(ThingComp fireModesComp, CombatExtendedFireModeAccessors accessors)
        {
            return new Command_Action
            {
                defaultLabel = "Turret accuracy: " + CeAimModeLabel(ceAimMode),
                defaultDesc = "Set the Combat Extended aim mode used by the mounted turret weapon.",
                icon = CeAimModeIcon(ceAimMode),
                action = () => OpenCombatExtendedAimModeMenu(fireModesComp, accessors)
            };
        }

        private Command_Action CreateCombatExtendedTargetModeCommand(ThingComp fireModesComp, CombatExtendedFireModeAccessors accessors)
        {
            return new Command_Action
            {
                defaultLabel = "Turret aiming area: " + CeTargetModeLabel(ceTargetMode),
                defaultDesc = "Set the Combat Extended body area used by the mounted turret weapon.",
                icon = CeTargetModeIcon(ceTargetMode),
                action = () => OpenCombatExtendedTargetModeMenu(fireModesComp, accessors)
            };
        }

        private void OpenCombatExtendedAimModeMenu(ThingComp fireModesComp, CombatExtendedFireModeAccessors accessors)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            RucksackCeAimMode[] modes =
            {
                RucksackCeAimMode.Snapshot,
                RucksackCeAimMode.Suppression,
                RucksackCeAimMode.Aimed
            };

            for (int i = 0; i < modes.Length; i++)
            {
                RucksackCeAimMode mode = modes[i];
                string label = CeAimModeLabel(mode);
                if (mode == ceAimMode)
                {
                    label += " (current)";
                }

                Action action = null;
                if (accessors != null && accessors.IsAimModeAvailable(fireModesComp, mode))
                {
                    action = delegate
                    {
                        ceAimMode = mode;
                        ApplyCombatExtendedTurretSettings();
                    };
                }
                options.Add(new FloatMenuOption(label, action, CeAimModeIcon(mode), Color.white));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void OpenCombatExtendedTargetModeMenu(ThingComp fireModesComp, CombatExtendedFireModeAccessors accessors)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            RucksackCeTargetMode[] modes =
            {
                RucksackCeTargetMode.Anywhere,
                RucksackCeTargetMode.Torso,
                RucksackCeTargetMode.Head,
                RucksackCeTargetMode.Legs
            };

            for (int i = 0; i < modes.Length; i++)
            {
                RucksackCeTargetMode mode = modes[i];
                string label = CeTargetModeLabel(mode);
                if (mode == ceTargetMode)
                {
                    label += " (current)";
                }

                options.Add(new FloatMenuOption(label, delegate
                {
                    ceTargetMode = mode;
                    ApplyCombatExtendedTurretSettings();
                }, CeTargetModeIcon(mode), Color.white));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SyncCombatExtendedSettingsFromMountedGun()
        {
            if (!TryGetCombatExtendedFireModes(mountedGun, out ThingComp fireModesComp, out CombatExtendedFireModeAccessors accessors))
            {
                return;
            }

            if (accessors.TryGetAimMode(fireModesComp, out RucksackCeAimMode currentAimMode))
            {
                ceAimMode = currentAimMode;
            }
            if (accessors.TryGetTargetMode(fireModesComp, out RucksackCeTargetMode currentTargetMode))
            {
                ceTargetMode = currentTargetMode;
            }
        }

        private void ApplyCombatExtendedTurretSettings()
        {
            if (!TryGetCombatExtendedFireModes(mountedGun, out ThingComp fireModesComp, out CombatExtendedFireModeAccessors accessors))
            {
                return;
            }

            if (!accessors.TrySetAimMode(fireModesComp, ceAimMode) &&
                accessors.TryGetFirstAvailableAimMode(fireModesComp, out RucksackCeAimMode fallbackAimMode))
            {
                ceAimMode = fallbackAimMode;
                accessors.TrySetAimMode(fireModesComp, ceAimMode);
            }
            accessors.TrySetTargetMode(fireModesComp, ceTargetMode);
        }

        private static bool TryGetCombatExtendedFireModes(
            ThingWithComps gun,
            out ThingComp fireModesComp,
            out CombatExtendedFireModeAccessors accessors)
        {
            fireModesComp = null;
            accessors = null;
            if (gun?.AllComps == null)
            {
                return false;
            }

            for (int i = 0; i < gun.AllComps.Count; i++)
            {
                ThingComp comp = gun.AllComps[i];
                if (comp?.GetType().FullName != CombatExtendedFireModesClassName)
                {
                    continue;
                }

                CombatExtendedFireModeAccessors resolvedAccessors = GetCombatExtendedFireModeAccessors(comp.GetType());
                if (resolvedAccessors == null)
                {
                    continue;
                }

                resolvedAccessors.EnsureAvailableAimModesInitialized(comp);
                fireModesComp = comp;
                accessors = resolvedAccessors;
                return true;
            }

            return false;
        }

        private static CombatExtendedFireModeAccessors GetCombatExtendedFireModeAccessors(Type fireModesType)
        {
            if (fireModesType == null)
            {
                return null;
            }

            if (ceFireModeAccessorsByType.TryGetValue(fireModesType, out CombatExtendedFireModeAccessors accessors))
            {
                return accessors;
            }

            PropertyInfo currentAimMode = fireModesType.GetProperty("CurrentAimMode", InstancePublic);
            PropertyInfo availableAimModes = fireModesType.GetProperty("AvailableAimModes", InstancePublic);
            FieldInfo targetMode = fireModesType.GetField("targetMode", InstanceAll);
            MethodInfo initAvailableFireModes = fireModesType.GetMethod("InitAvailableFireModes", InstancePublic);
            if (currentAimMode == null ||
                currentAimMode.PropertyType.FullName != CombatExtendedAimModeClassName ||
                availableAimModes == null ||
                targetMode == null ||
                targetMode.FieldType.FullName != CombatExtendedTargettingModeClassName)
            {
                ceFireModeAccessorsByType[fireModesType] = null;
                return null;
            }

            accessors = new CombatExtendedFireModeAccessors(currentAimMode, availableAimModes, targetMode, initAvailableFireModes);
            ceFireModeAccessorsByType[fireModesType] = accessors;
            return accessors;
        }

        private static string CeAimModeLabel(RucksackCeAimMode mode)
        {
            switch (mode)
            {
                case RucksackCeAimMode.Snapshot:
                    return "Snapshot";
                case RucksackCeAimMode.Suppression:
                    return "Suppression";
                default:
                    return "Aimed";
            }
        }

        private static string CeTargetModeLabel(RucksackCeTargetMode mode)
        {
            switch (mode)
            {
                case RucksackCeTargetMode.Torso:
                    return "Torso";
                case RucksackCeTargetMode.Head:
                    return "Head";
                case RucksackCeTargetMode.Legs:
                    return "Legs";
                default:
                    return "Anywhere";
            }
        }

        private static string CeAimModeValueName(RucksackCeAimMode mode)
        {
            switch (mode)
            {
                case RucksackCeAimMode.Snapshot:
                    return "Snapshot";
                case RucksackCeAimMode.Suppression:
                    return "SuppressFire";
                default:
                    return "AimedShot";
            }
        }

        private static string CeTargetModeValueName(RucksackCeTargetMode mode)
        {
            switch (mode)
            {
                case RucksackCeTargetMode.Torso:
                    return "torso";
                case RucksackCeTargetMode.Head:
                    return "head";
                case RucksackCeTargetMode.Legs:
                    return "legs";
                default:
                    return "automatic";
            }
        }

        private static bool TryParseCeAimModeName(string name, out RucksackCeAimMode mode)
        {
            switch (name)
            {
                case "Snapshot":
                    mode = RucksackCeAimMode.Snapshot;
                    return true;
                case "SuppressFire":
                    mode = RucksackCeAimMode.Suppression;
                    return true;
                case "AimedShot":
                    mode = RucksackCeAimMode.Aimed;
                    return true;
                default:
                    mode = RucksackCeAimMode.Aimed;
                    return false;
            }
        }

        private static bool TryParseCeTargetModeName(string name, out RucksackCeTargetMode mode)
        {
            switch (name)
            {
                case "torso":
                    mode = RucksackCeTargetMode.Torso;
                    return true;
                case "head":
                    mode = RucksackCeTargetMode.Head;
                    return true;
                case "legs":
                    mode = RucksackCeTargetMode.Legs;
                    return true;
                case "automatic":
                    mode = RucksackCeTargetMode.Anywhere;
                    return true;
                default:
                    mode = RucksackCeTargetMode.Anywhere;
                    return false;
            }
        }

        private static Texture2D CeAimModeIcon(RucksackCeAimMode mode)
        {
            return ContentFinder<Texture2D>.Get("UI/Buttons/" + CeAimModeValueName(mode), reportFailure: false) ?? TexCommand.Attack;
        }

        private static Texture2D CeTargetModeIcon(RucksackCeTargetMode mode)
        {
            string modeName;
            switch (mode)
            {
                case RucksackCeTargetMode.Torso:
                    modeName = "center";
                    break;
                case RucksackCeTargetMode.Head:
                    modeName = "head";
                    break;
                case RucksackCeTargetMode.Legs:
                    modeName = "legs";
                    break;
                default:
                    modeName = "auto";
                    break;
            }
            return ContentFinder<Texture2D>.Get("UI/Buttons/Targetting/" + modeName, reportFailure: false) ?? TexCommand.Attack;
        }

        private bool TryEnsureCombatExtendedAmmoReady(Pawn wearer, CompEquippable gunComp, Thing_AutoTurretRucksackMount caster)
        {
            ThingComp ammoComp = TryGetCombatExtendedAmmoUser(mountedGun);
            if (ammoComp == null)
            {
                return true;
            }

            CombatExtendedAmmoAccessors accessors = GetCombatExtendedAmmoAccessors(ammoComp.GetType());
            if (accessors == null)
            {
                return true;
            }

            if (wearer == null || wearer.Downed)
            {
                return false;
            }

            try
            {
                PrepareVerbs(gunComp, wearer);
                if (accessors.CanBeFiredNow(ammoComp))
                {
                    return true;
                }

                int ticksGame = Find.TickManager.TicksGame;
                if (ticksGame < nextAmmoReloadTick)
                {
                    return false;
                }

                nextAmmoReloadTick = ticksGame + Mathf.Max(15, Props.ammoReloadIntervalTicks);
                if (!accessors.HasAmmo(ammoComp))
                {
                    return false;
                }

                accessors.LoadAmmo(ammoComp);
                return accessors.CanBeFiredNow(ammoComp);
            }
            catch (Exception ex)
            {
                RucksackDebug.TraceThrottled("auto-turret-ce-reload." + (parent?.ThingID ?? "null"),
                    "Auto turret CE ammo reload failed: " + ex.GetType().Name + " " + ex.Message, 1800);
            }
            finally
            {
                PrepareVerbs(gunComp, caster);
            }

            return false;
        }

        private static ThingComp TryGetCombatExtendedAmmoUser(ThingWithComps gun)
        {
            if (gun?.AllComps == null)
            {
                return null;
            }

            for (int i = 0; i < gun.AllComps.Count; i++)
            {
                ThingComp comp = gun.AllComps[i];
                if (comp?.GetType().FullName == CombatExtendedAmmoUserClassName)
                {
                    return comp;
                }
            }
            return null;
        }

        private static CombatExtendedAmmoAccessors GetCombatExtendedAmmoAccessors(Type ammoUserType)
        {
            if (ammoUserType == null)
            {
                return null;
            }

            if (ceAmmoAccessorsByType.TryGetValue(ammoUserType, out CombatExtendedAmmoAccessors accessors))
            {
                return accessors;
            }

            PropertyInfo canBeFiredNow = ammoUserType.GetProperty("CanBeFiredNow", InstancePublic);
            PropertyInfo hasAmmo = ammoUserType.GetProperty("HasAmmo", InstancePublic);
            MethodInfo loadAmmo = ammoUserType.GetMethod("LoadAmmo", InstancePublic, null, new[] { typeof(Thing), typeof(bool) }, null);

            if (canBeFiredNow == null)
            {
                ceAmmoAccessorsByType[ammoUserType] = null;
                return null;
            }

            accessors = new CombatExtendedAmmoAccessors(canBeFiredNow, hasAmmo, loadAmmo);
            ceAmmoAccessorsByType[ammoUserType] = accessors;
            return accessors;
        }

        private sealed class CombatExtendedFireModeAccessors
        {
            private readonly PropertyInfo currentAimMode;
            private readonly PropertyInfo availableAimModes;
            private readonly FieldInfo targetMode;
            private readonly MethodInfo initAvailableFireModes;

            public CombatExtendedFireModeAccessors(
                PropertyInfo currentAimMode,
                PropertyInfo availableAimModes,
                FieldInfo targetMode,
                MethodInfo initAvailableFireModes)
            {
                this.currentAimMode = currentAimMode;
                this.availableAimModes = availableAimModes;
                this.targetMode = targetMode;
                this.initAvailableFireModes = initAvailableFireModes;
            }

            public void EnsureAvailableAimModesInitialized(ThingComp comp)
            {
                if (AvailableAimModeCount(comp) == 0)
                {
                    initAvailableFireModes?.Invoke(comp, null);
                }
            }

            public bool TryGetAimMode(ThingComp comp, out RucksackCeAimMode mode)
            {
                mode = RucksackCeAimMode.Aimed;
                object value = currentAimMode.GetValue(comp, null);
                return TryParseCeAimModeName(value?.ToString(), out mode);
            }

            public bool TrySetAimMode(ThingComp comp, RucksackCeAimMode mode)
            {
                if (!IsAimModeAvailable(comp, mode))
                {
                    return false;
                }

                object value = Enum.Parse(currentAimMode.PropertyType, CeAimModeValueName(mode));
                currentAimMode.SetValue(comp, value, null);
                return true;
            }

            public bool IsAimModeAvailable(ThingComp comp, RucksackCeAimMode mode)
            {
                object desired = Enum.Parse(currentAimMode.PropertyType, CeAimModeValueName(mode));
                IEnumerable available = availableAimModes.GetValue(comp, null) as IEnumerable;
                if (available == null)
                {
                    return false;
                }

                foreach (object value in available)
                {
                    if (Equals(value, desired) || value?.ToString() == desired.ToString())
                    {
                        return true;
                    }
                }

                return false;
            }

            public bool TryGetFirstAvailableAimMode(ThingComp comp, out RucksackCeAimMode mode)
            {
                mode = RucksackCeAimMode.Aimed;
                IEnumerable available = availableAimModes.GetValue(comp, null) as IEnumerable;
                if (available == null)
                {
                    return false;
                }

                foreach (object value in available)
                {
                    if (TryParseCeAimModeName(value?.ToString(), out mode))
                    {
                        return true;
                    }
                }

                return false;
            }

            public bool TryGetTargetMode(ThingComp comp, out RucksackCeTargetMode mode)
            {
                mode = RucksackCeTargetMode.Anywhere;
                object value = targetMode.GetValue(comp);
                return TryParseCeTargetModeName(value?.ToString(), out mode);
            }

            public bool TrySetTargetMode(ThingComp comp, RucksackCeTargetMode mode)
            {
                object value = Enum.Parse(targetMode.FieldType, CeTargetModeValueName(mode));
                targetMode.SetValue(comp, value);
                return true;
            }

            private int AvailableAimModeCount(ThingComp comp)
            {
                IEnumerable available = availableAimModes.GetValue(comp, null) as IEnumerable;
                if (available == null)
                {
                    return 0;
                }

                int count = 0;
                foreach (object _ in available)
                {
                    count++;
                }
                return count;
            }
        }

        private sealed class CombatExtendedAmmoAccessors
        {
            private readonly PropertyInfo canBeFiredNow;
            private readonly PropertyInfo hasAmmo;
            private readonly MethodInfo loadAmmo;

            public CombatExtendedAmmoAccessors(PropertyInfo canBeFiredNow, PropertyInfo hasAmmo, MethodInfo loadAmmo)
            {
                this.canBeFiredNow = canBeFiredNow;
                this.hasAmmo = hasAmmo;
                this.loadAmmo = loadAmmo;
            }

            public bool CanBeFiredNow(ThingComp ammoComp)
            {
                object value = canBeFiredNow.GetValue(ammoComp, null);
                return value is bool ready && ready;
            }

            public bool HasAmmo(ThingComp ammoComp)
            {
                object value = hasAmmo?.GetValue(ammoComp, null);
                return value is bool ready && ready;
            }

            public void LoadAmmo(ThingComp ammoComp)
            {
                loadAmmo?.Invoke(ammoComp, new object[] { null, false });
            }
        }
    }
}
