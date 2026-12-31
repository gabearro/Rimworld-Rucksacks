using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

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
        private const int HostileGeneratedAmmoMagazineCount = 4;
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
        private RucksackReloadTimer ceReloadTimer = new RucksackReloadTimer();
        private bool manualCeReload;
        private int lastWearerTick = -1;
        private Thing lastAttackedTarget;
        private int lastAttackTargetTick = -99999;
        private Thing forcedTarget;
        private bool forcedTargetWasHostile;
        private Thing lockOnTarget;
        private int lockOnStartTick = -99999;
        private Thing warmupTarget;
        private int warmupStartTick = -99999;
        private int warmupCompleteTick = -99999;
        private RucksackCeAimMode ceAimMode = RucksackCeAimMode.Aimed;
        private RucksackCeTargetMode ceTargetMode = RucksackCeTargetMode.Anywhere;
        private bool hostileGeneratedWeaponChecked;
        private RucksackWeaponRecoveryContext weaponRecoveryContext;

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
            Scribe_Deep.Look(ref ceReloadTimer, "ceReloadTimer");
            Scribe_Values.Look(ref manualCeReload, "manualCeReload");
            Scribe_References.Look(ref lastAttackedTarget, "lastAttackedTarget");
            Scribe_Values.Look(ref lastAttackTargetTick, "lastAttackTargetTick", -99999);
            Scribe_References.Look(ref forcedTarget, "forcedTarget");
            Scribe_Values.Look(ref forcedTargetWasHostile, "forcedTargetWasHostile");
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
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ceReloadTimer = ceReloadTimer ?? new RucksackReloadTimer();
                if (forcedTarget == null)
                {
                    forcedTargetWasHostile = false;
                }
                else if (!forcedTargetWasHostile && Wearer != null && forcedTarget.HostileTo(Wearer))
                {
                    forcedTargetWasHostile = true;
                }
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
            ceReloadTimer.Reset();
            manualCeReload = false;
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            RecoverMountedGunOnDestroyed(mode, previousMap);
            DestroyTurretMount();
        }

        public void CaptureWeaponRecoveryContext()
        {
            if (mountedGun != null)
            {
                weaponRecoveryContext = RucksackWeaponRecoveryUtility.Capture(parent);
            }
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
                TickMountedGun();
                return;
            }

            CompEquippable gunComp = MountedGunComp();
            if (gunComp == null)
            {
                DestroyTurretMount();
                return;
            }
            if (!IsMountedGunAuthorized(wearer, mountedGun))
            {
                foreach (Verb mountedVerb in gunComp.AllVerbs)
                {
                    ResetVerb(mountedVerb);
                }
                ClearMountedGunTrackingState();
                DestroyTurretMount();
                TickMountedGun();
                return;
            }

            Thing_AutoTurretRucksackMount caster = EnsureTurretMount(wearer);
            if (caster == null)
            {
                TickMountedGun();
                return;
            }

            PrepareVerbs(gunComp, caster);
            ApplyCombatExtendedTurretSettings();

            Verb verb = gunComp.PrimaryVerb;
            bool wasBursting = verb?.Bursting == true;
            if (verb != null)
            {
                float searchRadius = EffectiveAutoSearchRadius(verb);
                ClearInvalidTrackedTargets(wearer, caster, verb, searchRadius * searchRadius);
                if (verb.Bursting && (holdFire ||
                    !CanRetainTrackedTarget(wearer, caster, verb.CurrentTarget.Thing, verb, searchRadius * searchRadius)))
                {
                    ResetVerb(verb);
                }
            }
            TickMountedGun();
            if (wasBursting && !verb.Bursting)
            {
                nextAllowedFireTick = ticksGame + CooldownTicksFor(verb, wearer);
            }
            if (mountedGun.DestroyedOrNull())
            {
                DestroyTurretMount();
                return;
            }

            if (manualCeReload && verb?.Bursting != true)
            {
                TryEnsureCombatExtendedAmmoReady(wearer, gunComp, caster);
            }

            if (holdFire || ticksGame < nextTargetScanTick)
            {
                return;
            }

            nextTargetScanTick = ticksGame + Mathf.Max(5, Props.targetScanIntervalTicks);
            TryShootTarget(wearer, gunComp, caster);
        }

        private void TickMountedGun()
        {
            ThingWithComps gun = mountedGun;
            if (gun.DestroyedOrNull())
            {
                return;
            }

            TickerType ticker = gun.def.tickerType;
            // Normal ticking already advances CompEquippable. Other ticker types
            // need the same per-tick verb update supplied by Pawn_EquipmentTracker.
            if (ticker != TickerType.Normal)
            {
                gun.TryGetComp<CompEquippable>()?.VerbTracker.VerbsTick();
                if (gun.Destroyed)
                {
                    return;
                }
            }

            // The gun has no ThingOwner to schedule rare/long ticks for it.
            if ((ticker == TickerType.Rare && !gun.IsHashIntervalTick(GenTicks.TickRareInterval)) ||
                (ticker == TickerType.Long && !gun.IsHashIntervalTick(GenTicks.TickLongInterval)))
            {
                return;
            }
            gun.DoTick();
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }

            if (Wearer != null || mountedGun == null || parent == null || !parent.Spawned)
            {
                yield break;
            }

            yield return new Command_Action
            {
                defaultLabel = "Rucksacks_DismountTurretWeapon".Translate(),
                defaultDesc = "Rucksacks_DismountTurretWeaponDesc".Translate(),
                icon = mountedGun.def.uiIcon ?? TexCommand.Install,
                action = () => TryDetachMountedGunToMap(parent.Position, parent.Map, showMessages: true)
            };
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
                    defaultLabel = "Rucksacks_MountTurretWeapon".Translate(),
                    defaultDesc = "Rucksacks_MountTurretWeaponDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/AutoTurretRucksack", reportFailure: false) ?? TexCommand.Attack,
                    action = OpenMountMenu
                };
            }
            else
            {
                yield return new Command_Action
                {
                    defaultLabel = "Rucksacks_MountedTurretWeapon".Translate(mountedGun.LabelCap),
                    defaultDesc = "Rucksacks_MountedTurretWeaponDesc".Translate(),
                    icon = mountedGun.def.uiIcon ?? TexCommand.Attack,
                    action = OpenMountedGunMenu
                };

                Command_Action targetCommand = new Command_Action
                {
                    defaultLabel = forcedTarget == null ? "Rucksacks_SetTurretTarget".Translate() : "Rucksacks_RetargetTurret".Translate(),
                    defaultDesc = "Rucksacks_SetTurretTargetDesc".Translate(),
                    icon = TexCommand.Attack,
                    action = BeginTargetingForcedTarget
                };
                if (holdFire)
                {
                    targetCommand.Disable("Rucksacks_TurretHoldingFireDisabled".Translate());
                }
                else if (!IsMountedGunAuthorized(wearer, mountedGun))
                {
                    targetCommand.Disable("BiocodedCodedForSomeoneElse".Translate());
                }
                yield return targetCommand;

                if (forcedTarget != null)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = "Rucksacks_ClearTurretTarget".Translate(),
                        defaultDesc = "Rucksacks_ClearTurretTargetDesc".Translate(),
                        icon = TexCommand.DesirePower,
                        action = ClearForcedTarget
                    };
                }

                if (TryGetCombatExtendedFireModes(mountedGun, out ThingComp fireModesComp, out CombatExtendedFireModeAccessors fireModeAccessors))
                {
                    yield return CreateCombatExtendedAimModeCommand(fireModesComp, fireModeAccessors);
                    yield return CreateCombatExtendedTargetModeCommand(fireModesComp, fireModeAccessors);
                    if (RucksackCombatExtendedWeaponUtility.FireModes(fireModesComp).Count > 1)
                    {
                        yield return CreateCombatExtendedFireModeCommand(fireModesComp);
                    }
                }
                ThingComp ammoComp = TryGetCombatExtendedAmmoUser(mountedGun);
                if (ammoComp != null)
                {
                    foreach (Gizmo gizmo in CombatExtendedAmmoCommands(ammoComp)) yield return gizmo;
                }
            }

            Command_Toggle holdFireCommand = new Command_Toggle
            {
                defaultLabel = "Rucksacks_AutoTurretHoldFire".Translate(),
                defaultDesc = "Rucksacks_AutoTurretHoldFireDesc".Translate(),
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
                holdFireCommand.Disable("Rucksacks_NoWeaponMounted".Translate());
            }

            yield return holdFireCommand;
        }

        public override string CompInspectStringExtra()
        {
            string weapon = mountedGun == null ? "Rucksacks_TurretInspectNoWeapon".Translate().ToString() : mountedGun.LabelCap.ToString();
            string status = holdFire ? "Rucksacks_TurretInspectHoldFire".Translate() : "Rucksacks_TurretInspectActive".Translate();
            string target = forcedTarget == null ? "Rucksacks_TurretInspectAutoTarget".Translate().ToString() : forcedTarget.LabelShortCap;
            string text = "Rucksacks_MountedTurretWeaponInspect".Translate(weapon) +
                "\n" + "Rucksacks_AutoTurretInspect".Translate(status) +
                "\n" + "Rucksacks_TurretTargetModeInspect".Translate(target) +
                "\n" + "Rucksacks_TurretFiringStateInspect".Translate(FiringStateLabel());
            if (TryGetCombatExtendedFireModes(mountedGun, out _, out _))
            {
                text += "\n" + "Rucksacks_CeTurretAccuracyInspect".Translate(CeAimModeLabel(ceAimMode)) +
                    "\n" + "Rucksacks_CeTurretAimingAreaInspect".Translate(CeTargetModeLabel(ceTargetMode));
            }
            if (mountedGun != null)
            {
                text += "\n" + "Rucksacks_MountedWeaponMassInspect".Translate(MountedGunMass().ToStringMass()) +
                    "\n" + "Rucksacks_MountedWeaponValueInspect".Translate(MountedGunMarketValue().ToString("0.##"));
            }
            return text;
        }

        public override float GetStatOffset(StatDef stat)
        {
            float offset = base.GetStatOffset(stat);
            if (mountedGun.DestroyedOrNull() || stat == null)
            {
                return offset;
            }
            if (stat == StatDefOf.Mass)
            {
                return offset + MountedGunMass();
            }
            if (stat.defName == "Bulk" || stat.defName == "WornBulk")
            {
                return offset + MountedGunBulk();
            }
            return offset;
        }

        public override void GetStatsExplanation(StatDef stat, StringBuilder sb, string whitespace = "")
        {
            base.GetStatsExplanation(stat, sb, whitespace);
            if (mountedGun.DestroyedOrNull() || stat == null || sb == null)
            {
                return;
            }
            if (stat == StatDefOf.Mass)
            {
                sb.AppendLine(whitespace + "Rucksacks_MountedWeaponStatOffset".Translate(mountedGun.LabelCap, MountedGunMass().ToStringMass()));
            }
            else if (stat.defName == "Bulk" || stat.defName == "WornBulk")
            {
                sb.AppendLine(whitespace + "Rucksacks_MountedWeaponStatOffset".Translate(mountedGun.LabelCap, MountedGunBulk().ToString("0.##")));
            }
        }

        private float MountedGunMass()
        {
            return mountedGun.DestroyedOrNull() ? 0f : Mathf.Max(0f, mountedGun.GetStatValue(StatDefOf.Mass));
        }

        private float MountedGunMarketValue()
        {
            return mountedGun.DestroyedOrNull() ? 0f : Mathf.Max(0f, mountedGun.MarketValue);
        }

        private float MountedGunBulk()
        {
            StatDef bulk = DefDatabase<StatDef>.GetNamedSilentFail("Bulk");
            return mountedGun.DestroyedOrNull() || bulk == null ? 0f : Mathf.Max(0f, mountedGun.GetStatValue(bulk));
        }

        private void OpenMountMenu()
        {
            Pawn wearer = Wearer;
            List<FloatMenuOption> options = new List<FloatMenuOption>();

            if (wearer == null || mountedGun != null)
            {
                options.Add(new FloatMenuOption("Rucksacks_CannotMountWeaponNow".Translate(), null));
                Find.WindowStack.Add(new FloatMenu(options));
                return;
            }

            HashSet<ThingWithComps> seen = new HashSet<ThingWithComps>();
            if (wearer.equipment?.AllEquipmentListForReading != null)
            {
                List<ThingWithComps> equipment = wearer.equipment.AllEquipmentListForReading;
                for (int i = 0; i < equipment.Count; i++)
                {
                    AddMountOption(options, wearer, equipment[i], "Rucksacks_WeaponSourceEquipped".Translate(), seen);
                }
            }

            if (wearer.inventory?.innerContainer != null)
            {
                foreach (Thing thing in wearer.inventory.innerContainer)
                {
                    AddMountOption(options, wearer, thing as ThingWithComps, "Rucksacks_WeaponSourceInventory".Translate(), seen);
                }
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("Rucksacks_NoCarriedOrEquippedRangedWeapon".Translate(), null));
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
            string label = "Rucksacks_MountWeaponOption".Translate(localGun.LabelCap, sourceLabel);
            if (!IsMountedGunAuthorized(wearer, localGun))
            {
                options.Add(new FloatMenuOption(label + " (" + "BiocodedCodedForSomeoneElse".Translate() + ")", null));
                return;
            }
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
                options.Add(new FloatMenuOption("Rucksacks_DismountWeaponOption".Translate(localGun.LabelCap), TryDismountGun, localGun.def.uiIcon, Color.white));
            }
            options.Add(new FloatMenuOption(holdFire ? "Rucksacks_DisableHoldFire".Translate() : "Rucksacks_EnableHoldFire".Translate(), delegate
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
                Messages.Message("Rucksacks_WeaponAlreadyMounted".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            if (!RucksackUtility.CanUseWornRucksack(wearer, this) || !IsOperational(wearer) || !IsValidMountedGun(gun))
            {
                Messages.Message("Rucksacks_CannotMountThatWeapon".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            if (!IsMountedGunAuthorized(wearer, gun))
            {
                Messages.Message("BiocodedCodedForSomeoneElse".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            if (!TryRemoveGunFromPawn(wearer, gun, out string reason))
            {
                Messages.Message(reason ?? "Rucksacks_WeaponMustBeEquippedOrCarried".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            SetMountedGun(wearer, gun);

            Messages.Message("Rucksacks_MountedWeapon".Translate(mountedGun.LabelCap), wearer, MessageTypeDefOf.PositiveEvent, historical: false);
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
            TryGiveHostileGeneratedWeaponAmmo(wearer, gun);
            SetMountedGun(wearer, gun);
            return true;
        }

        private void SetMountedGun(Pawn wearer, ThingWithComps gun)
        {
            mountedGun = gun;
            holdFire = false;
            forcedTarget = null;
            forcedTargetWasHostile = false;
            lockOnTarget = null;
            ResetWarmup();
            lastAttackedTarget = null;
            nextTargetScanTick = 0;
            nextAllowedFireTick = 0;
            nextAmmoReloadTick = 0;
            ceReloadTimer.Reset();
            manualCeReload = false;

            CompEquippable gunComp = MountedGunComp();
            if (gunComp != null)
            {
                PrepareVerbs(gunComp, wearer);
            }
            SyncCombatExtendedSettingsFromMountedGun();
            ApplyCombatExtendedTurretSettings();
            RefreshCombatExtendedInventory(wearer);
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

        private static void TryGiveHostileGeneratedWeaponAmmo(Pawn wearer, ThingWithComps gun)
        {
            if (wearer?.inventory?.innerContainer == null)
            {
                return;
            }

            ThingComp ammoComp = TryGetCombatExtendedAmmoUser(gun);
            if (ammoComp == null ||
                !TryGetPreferredCombatExtendedAmmo(ammoComp, out ThingDef ammoDef, out int magazineSize, out int ammoConsumedPerShot))
            {
                return;
            }

            int stackCount = HostileGeneratedAmmoCount(wearer, magazineSize, ammoConsumedPerShot);
            while (stackCount > 0)
            {
                int count = Mathf.Min(stackCount, Mathf.Max(1, ammoDef.stackLimit));
                Thing ammo = ThingMaker.MakeThing(ammoDef);
                ammo.stackCount = count;
                if (!wearer.inventory.innerContainer.TryAdd(ammo))
                {
                    ammo.Destroy(DestroyMode.Vanish);
                    break;
                }

                stackCount -= count;
            }

            TrySelectCombatExtendedAmmo(ammoComp, ammoDef);
        }

        private static int HostileGeneratedAmmoCount(Pawn wearer, int magazineSize, int ammoConsumedPerShot)
        {
            int effectiveMagazineSize = Mathf.Max(1, magazineSize);
            int effectiveAmmoPerShot = Mathf.Max(1, ammoConsumedPerShot);
            int factionAttackers = RucksackUtility.CountHostileFactionAttackersForRucksackAI(wearer);
            int extraMagazines = Mathf.Clamp(factionAttackers / 8, 0, 2);
            return effectiveMagazineSize * effectiveAmmoPerShot * (HostileGeneratedAmmoMagazineCount + extraMagazines);
        }

        private static bool TryGetPreferredCombatExtendedAmmo(
            ThingComp ammoComp,
            out ThingDef ammoDef,
            out int magazineSize,
            out int ammoConsumedPerShot)
        {
            ammoDef = null;
            magazineSize = 1;
            ammoConsumedPerShot = 1;
            object props = ammoComp?.props;
            if (props == null)
            {
                return false;
            }

            FieldInfo magazineSizeField = props.GetType().GetField("magazineSize", InstancePublic);
            if (magazineSizeField?.GetValue(props) is int reflectedMagazineSize && reflectedMagazineSize > 0)
            {
                magazineSize = reflectedMagazineSize;
            }

            FieldInfo ammoSetField = props.GetType().GetField("ammoSet", InstancePublic);
            object ammoSet = ammoSetField?.GetValue(props);
            if (ammoSet == null)
            {
                return false;
            }

            FieldInfo ammoConsumedField = ammoSet.GetType().GetField("ammoConsumedPerShot", InstancePublic);
            if (ammoConsumedField?.GetValue(ammoSet) is int reflectedAmmoConsumed && reflectedAmmoConsumed > 0)
            {
                ammoConsumedPerShot = reflectedAmmoConsumed;
            }

            FieldInfo ammoTypesField = ammoSet.GetType().GetField("ammoTypes", InstancePublic);
            IEnumerable ammoTypes = ammoTypesField?.GetValue(ammoSet) as IEnumerable;
            if (ammoTypes == null)
            {
                return false;
            }

            foreach (object ammoLink in ammoTypes)
            {
                FieldInfo ammoField = ammoLink?.GetType().GetField("ammo", InstancePublic);
                ThingDef candidate = ammoField?.GetValue(ammoLink) as ThingDef;
                if (candidate != null && !candidate.destroyOnDrop)
                {
                    ammoDef = candidate;
                    return true;
                }
            }

            return false;
        }

        private static void TrySelectCombatExtendedAmmo(ThingComp ammoComp, ThingDef ammoDef)
        {
            if (ammoComp == null || ammoDef == null)
            {
                return;
            }

            Type ammoUserType = ammoComp.GetType();
            PropertyInfo selectedAmmo = ammoUserType.GetProperty("SelectedAmmo", InstancePublic);
            if (selectedAmmo?.CanWrite == true && selectedAmmo.PropertyType.IsAssignableFrom(ammoDef.GetType()))
            {
                selectedAmmo.SetValue(ammoComp, ammoDef, null);
            }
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
                Messages.Message("Rucksacks_CannotDismountWeaponNow".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            TryDetachMountedGunToMap(wearer.Position, wearer.Map, showMessages: true);
        }

        private bool TryDetachMountedGunToMap(IntVec3 cell, Map map, bool showMessages)
        {
            if (mountedGun == null)
            {
                return false;
            }
            if (map == null || !cell.IsValid || !cell.InBounds(map))
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_CouldNotDropMountedWeapon".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            ThingWithComps gun = mountedGun;
            ClearVerbCasters(gun.TryGetComp<CompEquippable>());

            if (!gun.Destroyed && !GenPlace.TryPlaceThing(gun, cell, map, ThingPlaceMode.Near))
            {
                if (showMessages)
                {
                    Messages.Message("Rucksacks_CouldNotDropMountedWeapon".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }

            mountedGun = null;
            ClearMountedGunTrackingState();
            DestroyTurretMount();
            RefreshCombatExtendedInventory(Wearer);

            if (showMessages && !gun.Destroyed)
            {
                Messages.Message("Rucksacks_DismountedMountedWeapon".Translate(gun.LabelCap), gun, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            return true;
        }

        private void RecoverMountedGunOnDestroyed(DestroyMode mode, Map previousMap)
        {
            if (mountedGun == null)
            {
                return;
            }
            ThingWithComps gun = mountedGun;
            mountedGun = null;
            ClearMountedGunTrackingState();
            ClearVerbCasters(gun.TryGetComp<CompEquippable>());
            RucksackWeaponRecoveryUtility.Recover(gun, weaponRecoveryContext, mode);
            RefreshCombatExtendedInventory(weaponRecoveryContext?.Wearer);
            weaponRecoveryContext = null;
        }

        private void ClearMountedGunTrackingState()
        {
            ceReloadTimer.Reset();
            manualCeReload = false;
            lastAttackedTarget = null;
            forcedTarget = null;
            forcedTargetWasHostile = false;
            lockOnTarget = null;
            lockOnStartTick = -99999;
            ResetWarmup();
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

            reason = "Rucksacks_WeaponMustBeEquippedOrCarried".Translate();
            return false;
        }

        private CompEquippable MountedGunComp()
        {
            if (!IsValidMountedGun(mountedGun))
            {
                bool hadMountedGun = mountedGun != null;
                mountedGun = null;
                if (hadMountedGun)
                {
                    RefreshCombatExtendedInventory(Wearer);
                }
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

        private static bool IsMountedGunAuthorized(Pawn wearer, ThingWithComps gun)
        {
            return wearer != null && !gun.DestroyedOrNull() &&
                (!CompBiocodable.IsBiocoded(gun) || CompBiocodable.IsBiocodedFor(gun, wearer));
        }

        private static void RefreshCombatExtendedInventory(Pawn wearer)
        {
            if (wearer?.AllComps == null)
            {
                return;
            }
            foreach (ThingComp comp in wearer.AllComps)
            {
                if (comp?.GetType().FullName != "CombatExtended.CompInventory")
                {
                    continue;
                }
                try
                {
                    comp.GetType().GetMethod("UpdateInventory", InstancePublic, null, Type.EmptyTypes, null)?.Invoke(comp, null);
                }
                catch (Exception ex)
                {
                    RucksackDebug.TraceThrottled("auto-turret-ce-inventory." + wearer.ThingID,
                        "Could not refresh CE inventory after changing mounted weapon: " + ex.Message, 1800);
                }
                return;
            }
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
                ResetVerb(verbs[i]);
                if (verbs[i] != null)
                {
                    verbs[i].caster = null;
                }
            }
        }

        private static void ResetVerb(Verb verb)
        {
            if (verb == null)
            {
                return;
            }
            if (verb.Bursting)
            {
                // Disposable weapons inspect their partial burst before Reset clears it.
                verb.Notify_EquipmentLost();
            }
            verb.Reset();
        }

        private void BeginTargetingForcedTarget()
        {
            Pawn wearer = Wearer;
            CompEquippable gunComp = MountedGunComp();
            Verb verb = gunComp?.PrimaryVerb;
            Thing_AutoTurretRucksackMount caster = EnsureTurretMount(wearer);
            if (!IsOperational(wearer) || mountedGun == null || verb == null || caster == null)
            {
                Messages.Message("Rucksacks_NoMountedWeaponReady".Translate(), MessageTypeDefOf.RejectInput, historical: false);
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
                Messages.Message(reason ?? "Rucksacks_InvalidTarget".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            forcedTarget = target;
            forcedTargetWasHostile = target.HostileTo(wearer);
            lockOnTarget = null;
            lockOnStartTick = -99999;
            ResetWarmup();
            nextTargetScanTick = 0;
            Messages.Message("Rucksacks_TurretTargetSet".Translate(target.LabelShortCap), target, MessageTypeDefOf.NeutralEvent, historical: false);
        }

        private void ClearForcedTarget()
        {
            forcedTarget = null;
            forcedTargetWasHostile = false;
            lockOnTarget = null;
            lockOnStartTick = -99999;
            ResetWarmup();
            nextTargetScanTick = 0;
        }

        private static bool CanForceTarget(Pawn wearer, Thing_AutoTurretRucksackMount caster, Verb verb, Thing target, out string reason)
        {
            reason = null;
            if (wearer == null || verb == null || target == null || target.Destroyed || !target.Spawned)
            {
                reason = "Rucksacks_InvalidTarget".Translate();
                return false;
            }
            if (target == wearer)
            {
                reason = "Rucksacks_CannotTargetWearer".Translate();
                return false;
            }
            if (target.Map != wearer.Map)
            {
                reason = "Rucksacks_TargetOtherMap".Translate();
                return false;
            }
            if (target.Position.Fogged(target.Map))
            {
                reason = "Rucksacks_TargetNotVisible".Translate();
                return false;
            }
            if (!CanForceTargetState(wearer, target, out reason))
            {
                return false;
            }
            if (!IsInVerbRange(wearer, target, verb))
            {
                reason = "Rucksacks_TargetOutsideMountedWeaponRange".Translate();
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
                if (!verb.Bursting)
                {
                    nextAllowedFireTick = ticksGame + CooldownTicksFor(verb, wearer);
                }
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

                if (!CanShootTarget(
                        wearer,
                        caster,
                        forcedTarget,
                        verb,
                        searchRadiusSq,
                        forced: true,
                        requireThreat: ForcedTargetRequiresThreat(forcedTarget)))
                {
                    ClearForcedTarget();
                    return null;
                }

                return forcedTarget;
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

            List<Thing> things = map.listerThings.AllThings;
            for (int i = 0; i < things.Count; i++)
            {
                Thing candidate = things[i];
                if (!IsAutomaticNonPawnTarget(candidate) ||
                    !CanShootTarget(wearer, caster, candidate, verb, searchRadiusSq, forced: false))
                {
                    continue;
                }

                float distanceSq = wearer.Position.DistanceToSquared(candidate.Position);
                float score = -distanceSq - 250f;
                if (candidate is IAttackTarget)
                {
                    score += 500f;
                }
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

        private void ClearInvalidTrackedTargets(Pawn wearer, Thing_AutoTurretRucksackMount caster, Verb verb, float searchRadiusSq)
        {
            if (forcedTarget != null && wearer != null)
            {
                forcedTargetWasHostile |= forcedTarget.HostileTo(wearer);
            }
            if (forcedTarget != null &&
                !CanShootTarget(
                    wearer,
                    caster,
                    forcedTarget,
                    verb,
                    searchRadiusSq,
                    forced: true,
                    requireThreat: ForcedTargetRequiresThreat(forcedTarget)))
            {
                ClearForcedTarget();
            }
            if (lockOnTarget != null && !CanRetainTrackedTarget(wearer, caster, lockOnTarget, verb, searchRadiusSq))
            {
                lockOnTarget = null;
                lockOnStartTick = -99999;
            }
            if (warmupTarget != null && !CanRetainTrackedTarget(wearer, caster, warmupTarget, verb, searchRadiusSq))
            {
                ResetWarmup();
            }
            if (lastAttackedTarget != null &&
                (Find.TickManager.TicksGame - lastAttackTargetTick >= 360 ||
                    !CanRetainTrackedTarget(wearer, caster, lastAttackedTarget, verb, searchRadiusSq)))
            {
                lastAttackedTarget = null;
                lastAttackTargetTick = -99999;
            }
        }

        private bool CanRetainTrackedTarget(Pawn wearer, Thing_AutoTurretRucksackMount caster, Thing target, Verb verb, float searchRadiusSq)
        {
            bool forced = target == forcedTarget;
            return CanShootTarget(wearer, caster, target, verb, searchRadiusSq, forced,
                requireThreat: !forced || ForcedTargetRequiresThreat(target));
        }

        private bool ForcedTargetRequiresThreat(Thing target)
        {
            return forcedTargetWasHostile || target is Pawn;
        }

        private static bool CanShootTarget(
            Pawn wearer,
            Thing_AutoTurretRucksackMount caster,
            Thing target,
            Verb verb,
            float searchRadiusSq,
            bool forced,
            bool requireThreat = true)
        {
            if (wearer == null ||
                target == null ||
                target == wearer ||
                target.Destroyed ||
                !target.Spawned ||
                target.Map != wearer.Map ||
                target.Position.Fogged(target.Map))
            {
                return false;
            }

            if (requireThreat && !IsThreatTarget(wearer, target, out _))
            {
                return false;
            }
            if (!forced && target is IAttackTarget attackTarget && !AttackTargetFinder.IsAutoTargetable(attackTarget))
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

        private static bool IsAutomaticNonPawnTarget(Thing target)
        {
            if (target == null || target is Pawn || target.Destroyed || !target.Spawned)
            {
                return false;
            }
            if (target is IAttackTarget)
            {
                return true;
            }
            return target.def.category == ThingCategory.Building && target.def.useHitPoints;
        }

        private static bool CanForceTargetState(Pawn wearer, Thing target, out string reason)
        {
            if (target is Pawn || target.HostileTo(wearer))
            {
                return IsThreatTarget(wearer, target, out reason);
            }

            reason = null;
            return true;
        }

        private static bool IsThreatTarget(Pawn wearer, Thing target, out string reason)
        {
            reason = null;
            if (wearer == null || target == null || target.Destroyed || !target.Spawned)
            {
                reason = "Rucksacks_InvalidTarget".Translate();
                return false;
            }
            if (target == wearer)
            {
                reason = "Rucksacks_CannotTargetWearer".Translate();
                return false;
            }
            if (target.Map != wearer.Map)
            {
                reason = "Rucksacks_TargetOtherMap".Translate();
                return false;
            }

            Pawn pawnTarget = target as Pawn;
            if (pawnTarget != null)
            {
                if (pawnTarget.Dead)
                {
                    reason = "Rucksacks_TargetDead".Translate();
                    return false;
                }
                if (pawnTarget.Downed)
                {
                    reason = "Rucksacks_TargetDowned".Translate();
                    return false;
                }
            }

            if (!target.HostileTo(wearer))
            {
                reason = "Rucksacks_TargetNotHostile".Translate();
                return false;
            }

            return true;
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
                reason = "Rucksacks_InvalidTarget".Translate();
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
                    reason = ceReport.NullOrEmpty() ? "Rucksacks_MountedWeaponNoLineOfFire".Translate().ToString() : ceReport;
                }
                return ceCanHit;
            }

            if (!verb.CanHitTargetFrom(root, targetInfo))
            {
                reason = "Rucksacks_MountedWeaponNoLineOfFire".Translate();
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
                return "Rucksacks_TurretStateNoMountedWeapon".Translate();
            }
            if (Wearer != null && !IsMountedGunAuthorized(Wearer, mountedGun))
            {
                return "BiocodedCodedForSomeoneElse".Translate();
            }
            if (ceReloadTimer.Active)
            {
                return "Rucksacks_TurretStateReloading".Translate(
                    (ceReloadTimer.TicksRemaining(Find.TickManager.TicksGame) / 60f).ToString("0.0"));
            }
            if (holdFire)
            {
                return "Rucksacks_TurretStateHoldingFire".Translate();
            }

            Thing target = CurrentDrawTarget();
            if (target == null || target.DestroyedOrNull() || !target.Spawned)
            {
                return "Rucksacks_TurretStateScanning".Translate();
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
                        return "Rucksacks_TurretStateLocking".Translate(target.LabelShortCap, percent);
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
                        return "Rucksacks_TurretStateAiming".Translate(target.LabelShortCap, percent);
                    }
                }
            }

            return "Rucksacks_TurretStateTracking".Translate(target.LabelShortCap);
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
            if (!IsTurretOperational(wearer) || !IsMountedGunAuthorized(wearer, mountedGun))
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
            if (turretMount.Faction != wearer.Faction)
            {
                turretMount.SetFaction(wearer.Faction);
            }
            if (turretMount.Position != wearer.Position)
            {
                MoveTurretMountTo(wearer.Position, wearer.Map);
            }
            if (turretMount.Rotation != wearer.Rotation)
            {
                turretMount.Rotation = wearer.Rotation;
            }

            return turretMount;
        }

        private void MoveTurretMountTo(IntVec3 cell, Map map)
        {
            if (turretMount == null || map == null || !cell.InBounds(map) || !turretMount.Spawned || turretMount.Map != map)
            {
                return;
            }

            turretMount.Position = cell;
        }

        private void DestroyTurretMount()
        {
            ceReloadTimer.Reset();
            manualCeReload = false;
            ClearVerbCasters(mountedGun?.TryGetComp<CompEquippable>());
            if (mountedGun?.Destroyed == true)
            {
                mountedGun = null;
                ClearMountedGunTrackingState();
                RefreshCombatExtendedInventory(Wearer);
            }
            if (turretMount != null && !turretMount.Destroyed)
            {
                turretMount.Destroy(DestroyMode.Vanish);
            }

            turretMount = null;
            forceTargetingActive = false;
            ResetWarmup();
        }

        private bool CanChangeMountedWeapon(ThingWithComps gun)
        {
            return mountedGun == gun && IsOperational(Wearer) && IsMountedGunAuthorized(Wearer, gun) &&
                gun.TryGetComp<CompEquippable>()?.PrimaryVerb?.Bursting != true;
        }

        private Command_Action CreateCombatExtendedFireModeCommand(ThingComp fireModesComp)
        {
            ThingWithComps gun = mountedGun;
            object current = RucksackCombatExtendedWeaponUtility.FireMode(fireModesComp);
            Command_Action command = new Command_Action
            {
                defaultLabel = "Rucksacks_CeTurretFireMode".Translate(("CE_" + current + "Label").Translate()),
                defaultDesc = "Rucksacks_CeTurretFireModeDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Buttons/" + current, reportFailure: false) ?? TexCommand.Attack,
                action = () =>
                {
                    List<FloatMenuOption> options = new List<FloatMenuOption>();
                    foreach (object mode in RucksackCombatExtendedWeaponUtility.FireModes(fireModesComp))
                    {
                        object selectedMode = mode;
                        options.Add(new FloatMenuOption(("CE_" + mode + "Label").Translate(), () =>
                        {
                            if (CanChangeMountedWeapon(gun))
                            {
                                RucksackCombatExtendedWeaponUtility.SetFireMode(fireModesComp, selectedMode);
                                ResetWarmup();
                            }
                        }));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };
            if (!CanChangeMountedWeapon(gun)) command.Disable("Rucksacks_CannotChangeMountedWeapon".Translate());
            return command;
        }

        private IEnumerable<Gizmo> CombatExtendedAmmoCommands(ThingComp ammoComp)
        {
            ThingWithComps gun = mountedGun;
            if (RucksackCombatExtendedWeaponUtility.UsesAmmo(ammoComp))
            {
                ThingDef selected = RucksackCombatExtendedWeaponUtility.SelectedAmmo(ammoComp);
                Command_Action ammoCommand = new Command_Action
                {
                    defaultLabel = "Rucksacks_CeTurretAmmoCount".Translate(
                        RucksackCombatExtendedWeaponUtility.MagazineCount(ammoComp), RucksackCombatExtendedWeaponUtility.MagazineSize(ammoComp)),
                    defaultDesc = "Rucksacks_CeTurretAmmoDesc".Translate(
                        RucksackCombatExtendedWeaponUtility.CurrentAmmo(ammoComp)?.LabelCap ?? "Rucksacks_TurretInspectNoWeapon".Translate().ToString(),
                        selected?.LabelCap ?? "Rucksacks_TurretInspectNoWeapon".Translate().ToString()),
                    icon = selected?.uiIcon ?? TexCommand.Attack,
                    action = () =>
                    {
                        List<FloatMenuOption> options = new List<FloatMenuOption>();
                        foreach (ThingDef def in RucksackCombatExtendedWeaponUtility.AmmoDefinitions(ammoComp))
                        {
                            ThingDef ammo = def;
                            int count = RucksackCombatExtendedWeaponUtility.CarriedAmmoCount(Wearer, ammo);
                            options.Add(new FloatMenuOption("Rucksacks_CeTurretAmmoOption".Translate(ammo.LabelCap, count),
                                count > 0 ? (Action)(() =>
                                {
                                    if (CanChangeMountedWeapon(gun) && RucksackCombatExtendedWeaponUtility.SelectAmmo(ammoComp, ammo))
                                    {
                                        manualCeReload = false;
                                        ceReloadTimer.Reset();
                                        TryStartManualCombatExtendedReload(gun);
                                    }
                                }) : null));
                        }
                        Find.WindowStack.Add(new FloatMenu(options));
                    }
                };
                if (!CanChangeMountedWeapon(gun)) ammoCommand.Disable("Rucksacks_CannotChangeMountedWeapon".Translate());
                yield return ammoCommand;
            }

            if (RucksackCombatExtendedWeaponUtility.MagazineSize(ammoComp) <= 0) yield break;
            Command_Action reload = new Command_Action
            {
                defaultLabel = "Rucksacks_CeReloadTurret".Translate(
                    RucksackCombatExtendedWeaponUtility.MagazineCount(ammoComp), RucksackCombatExtendedWeaponUtility.MagazineSize(ammoComp)),
                defaultDesc = "Rucksacks_CeReloadTurretDesc".Translate(),
                icon = TexCommand.Install,
                action = () => TryStartManualCombatExtendedReload(gun)
            };
            if (manualCeReload || !CanChangeMountedWeapon(gun) || !RucksackCombatExtendedWeaponUtility.CanManualReload(ammoComp, Wearer))
                reload.Disable("Rucksacks_CeTurretCannotReload".Translate());
            yield return reload;
        }

        private void TryStartManualCombatExtendedReload(ThingWithComps gun)
        {
            ThingComp ammoComp = TryGetCombatExtendedAmmoUser(gun);
            if (!CanChangeMountedWeapon(gun) || ammoComp == null || !RucksackCombatExtendedWeaponUtility.CanManualReload(ammoComp, Wearer)) return;
            manualCeReload = true;
            ceReloadTimer.Reset();
            nextAmmoReloadTick = 0;
            ResetWarmup();
        }

        private Command_Action CreateCombatExtendedAimModeCommand(ThingComp fireModesComp, CombatExtendedFireModeAccessors accessors)
        {
            return new Command_Action
            {
                defaultLabel = "Rucksacks_CeTurretAccuracy".Translate(CeAimModeLabel(ceAimMode)),
                defaultDesc = "Rucksacks_CeTurretAccuracyDesc".Translate(),
                icon = CeAimModeIcon(ceAimMode),
                action = () => OpenCombatExtendedAimModeMenu(fireModesComp, accessors)
            };
        }

        private Command_Action CreateCombatExtendedTargetModeCommand(ThingComp fireModesComp, CombatExtendedFireModeAccessors accessors)
        {
            return new Command_Action
            {
                defaultLabel = "Rucksacks_CeTurretAimingArea".Translate(CeTargetModeLabel(ceTargetMode)),
                defaultDesc = "Rucksacks_CeTurretAimingAreaDesc".Translate(),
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
                    label += " (" + "Rucksacks_CurrentSuffix".Translate() + ")";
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
                    label += " (" + "Rucksacks_CurrentSuffix".Translate() + ")";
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
                    return "Rucksacks_CeAimModeSnapshot".Translate();
                case RucksackCeAimMode.Suppression:
                    return "Rucksacks_CeAimModeSuppression".Translate();
                default:
                    return "Rucksacks_CeAimModeAimed".Translate();
            }
        }

        private static string CeTargetModeLabel(RucksackCeTargetMode mode)
        {
            switch (mode)
            {
                case RucksackCeTargetMode.Torso:
                    return "Rucksacks_CeTargetModeTorso".Translate();
                case RucksackCeTargetMode.Head:
                    return "Rucksacks_CeTargetModeHead".Translate();
                case RucksackCeTargetMode.Legs:
                    return "Rucksacks_CeTargetModeLegs".Translate();
                default:
                    return "Rucksacks_CeTargetModeAnywhere".Translate();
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

            if (wearer == null)
            {
                ceReloadTimer.Reset();
                manualCeReload = false;
                return false;
            }

            try
            {
                PrepareVerbs(gunComp, wearer);
                if (wearer.Downed || (manualCeReload && wearer.InMentalState))
                {
                    ceReloadTimer.Reset();
                    manualCeReload = false;
                    return accessors.CanBeFiredNow(ammoComp);
                }
                if (!manualCeReload && accessors.CanBeFiredNow(ammoComp))
                {
                    ceReloadTimer.Reset();
                    return true;
                }

                int ticksGame = Find.TickManager.TicksGame;
                if (ticksGame < nextAmmoReloadTick)
                {
                    return false;
                }

                if (manualCeReload ? !RucksackCombatExtendedWeaponUtility.CanManualReload(ammoComp, wearer) : !accessors.CanReload(ammoComp))
                {
                    ceReloadTimer.Reset();
                    manualCeReload = false;
                    nextAmmoReloadTick = ticksGame + Mathf.Max(15, Props.ammoReloadIntervalTicks);
                    return false;
                }

                if (!ceReloadTimer.TryFinish(ticksGame, accessors.ReloadTicks(ammoComp, mountedGun, wearer)))
                {
                    ResetWarmup();
                    return false;
                }

                if (manualCeReload)
                {
                    bool loaded = RucksackCombatExtendedWeaponUtility.LoadManually(ammoComp, wearer);
                    manualCeReload = loaded && RucksackCombatExtendedWeaponUtility.ReloadsOneAtATime(ammoComp) &&
                        RucksackCombatExtendedWeaponUtility.CanManualReload(ammoComp, wearer);
                    nextAmmoReloadTick = 0;
                    RefreshCombatExtendedInventory(wearer);
                    return loaded && !manualCeReload && accessors.CanBeFiredNow(ammoComp);
                }
                accessors.LoadAmmo(ammoComp);
                nextAmmoReloadTick = ticksGame + Mathf.Max(15, Props.ammoReloadIntervalTicks);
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

            PropertyInfo useAmmo = ammoUserType.GetProperty("UseAmmo", InstancePublic);
            PropertyInfo reloadTime = ammoUserType.GetProperty("ReloadTime", InstancePublic);
            accessors = new CombatExtendedAmmoAccessors(canBeFiredNow, hasAmmo, loadAmmo, useAmmo, reloadTime);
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
            private readonly PropertyInfo useAmmo;
            private readonly PropertyInfo reloadTime;

            public CombatExtendedAmmoAccessors(PropertyInfo canBeFiredNow, PropertyInfo hasAmmo, MethodInfo loadAmmo,
                PropertyInfo useAmmo, PropertyInfo reloadTime)
            {
                this.canBeFiredNow = canBeFiredNow;
                this.hasAmmo = hasAmmo;
                this.loadAmmo = loadAmmo;
                this.useAmmo = useAmmo;
                this.reloadTime = reloadTime;
            }

            public bool CanBeFiredNow(ThingComp ammoComp)
            {
                object value = canBeFiredNow.GetValue(ammoComp, null);
                return value is bool ready && ready;
            }

            public bool CanReload(ThingComp ammoComp)
            {
                if (useAmmo?.GetValue(ammoComp, null) is bool required && !required)
                {
                    return loadAmmo != null;
                }
                object value = hasAmmo?.GetValue(ammoComp, null);
                return loadAmmo != null && value is bool ready && ready;
            }

            public int ReloadTicks(ThingComp ammoComp, ThingWithComps weapon, Pawn wearer)
            {
                float seconds = reloadTime?.GetValue(ammoComp, null) is float duration ? duration : 1f;
                VerbProperties verbProps = weapon.TryGetComp<CompEquippable>()?.PrimaryVerb?.verbProps;
                bool useEquipmentStats = verbProps?.GetType().GetField("useEquipmentStatValues", InstancePublic)?.GetValue(verbProps)
                    is bool enabled && enabled;
                StatDef timeStat = DefDatabase<StatDef>.GetNamedSilentFail("ReloadTime");
                if (useEquipmentStats && timeStat != null)
                {
                    seconds = weapon.GetStatValue(timeStat);
                }

                StatDef factorStat = DefDatabase<StatDef>.GetNamedSilentFail("CE_RangedWeapon_ReloadFactor");
                StatDef speedStat = DefDatabase<StatDef>.GetNamedSilentFail("ReloadSpeed");
                float factor = factorStat != null ? weapon.GetStatValue(factorStat) : 1f;
                float speed = speedStat != null ? wearer.GetStatValue(speedStat) : 1f;
                float ticks = seconds * 60f * factor / Mathf.Max(0.01f, speed);
                return float.IsNaN(ticks) || float.IsInfinity(ticks) ? 60 : Mathf.Max(1, Mathf.CeilToInt(ticks));
            }

            public void LoadAmmo(ThingComp ammoComp)
            {
                loadAmmo?.Invoke(ammoComp, new object[] { null, false });
            }
        }
    }
}
