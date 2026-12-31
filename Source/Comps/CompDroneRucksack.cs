using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class CompProperties_DroneRucksack : CompProperties
    {
        public ThingDef droneThingDef;
        public ThingDef reloadThingDef;
        public int maxDrones = 3;
        public int deployTicks = 180;
        public int reloadTicks = 180;

        public CompProperties_DroneRucksack()
        {
            compClass = typeof(CompDroneRucksack);
        }
    }

    public class CompDroneRucksack : ThingComp
    {
        private int dronesRemaining = -1;
        private Thing activeDrone;

        public CompProperties_DroneRucksack Props => (CompProperties_DroneRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public int DronesRemaining
        {
            get
            {
                EnsureInitialized();
                return dronesRemaining;
            }
        }

        public Thing ActiveDrone
        {
            get
            {
                if (activeDrone.DestroyedOrNull() || (!activeDrone.Spawned && activeDrone.MapHeld == null))
                {
                    activeDrone = null;
                }
                return activeDrone;
            }
        }

        public bool HasActiveDrone => ActiveDrone != null;

        public override void PostPostMake()
        {
            base.PostPostMake();
            dronesRemaining = Mathf.Max(0, Props.maxDrones);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref dronesRemaining, "dronesRemaining", -1);
            Scribe_References.Look(ref activeDrone, "activeDrone");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                EnsureInitialized();
            }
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

            if (HasActiveDrone)
            {
                Thing_KamikazeDrone deployedDrone = ActiveDrone as Thing_KamikazeDrone;
                Command_Action recallCommand = new Command_Action
                {
                    defaultLabel = "Rucksacks_RecallDrone".Translate(),
                    defaultDesc = "Rucksacks_RecallDroneDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/KamikazeDrone", reportFailure: false) ?? TexCommand.Install,
                    action = () => RucksackUtility.TryStartRecallDroneJob(wearer, this, showMessages: true)
                };

                if (deployedDrone == null || deployedDrone.Destroyed || !deployedDrone.Spawned)
                {
                    recallCommand.Disable("Rucksacks_DroneNoLongerAvailable".Translate());
                }
                else if (deployedDrone.Map != wearer.Map)
                {
                    recallCommand.Disable("Rucksacks_DroneOtherMap".Translate());
                }
                else if (!CanAcceptPackedDrone)
                {
                    recallCommand.Disable("Rucksacks_RucksackMagazineFull".Translate());
                }
                else if (!deployedDrone.CanPackInto(wearer, out string reason))
                {
                    recallCommand.Disable(GenText.CapitalizeFirst(reason ?? "Rucksacks_CannotStartDroneRecallJob".Translate()));
                }

                yield return recallCommand;
            }

            if (DronesRemaining <= 0)
            {
                Command_Action reloadCommand = new Command_Action
                {
                    defaultLabel = "Rucksacks_ReloadDroneRucksackCount".Translate(0, Props.maxDrones),
                    defaultDesc = "Rucksacks_ReloadDroneRucksackDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/DroneRucksackReloadPod", reportFailure: false) ?? TexCommand.Install,
                    action = () => RucksackUtility.TryStartReloadDroneRucksackJob(wearer, this, forced: true, showMessages: true)
                };

                if (Props.reloadThingDef == null)
                {
                    reloadCommand.Disable("Rucksacks_MissingDroneReloadPodThingDef".Translate());
                }
                else if (HasActiveDrone)
                {
                    reloadCommand.Disable("Rucksacks_AnotherDroneFromRucksackDeployed".Translate());
                }

                yield return reloadCommand;
                yield break;
            }

            Command_Action command = new Command_Action
            {
                defaultLabel = "Rucksacks_DeployDroneCount".Translate(DronesRemaining, Props.maxDrones),
                defaultDesc = "Rucksacks_DeployDroneCountDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/KamikazeDrone", reportFailure: false) ?? TexCommand.Install,
                action = () => Find.DesignatorManager.Select(new Designator_DeployDroneRucksack(wearer, this))
            };

            if (Props.droneThingDef == null)
            {
                command.Disable("Rucksacks_MissingDroneThingDef".Translate());
            }
            else if (DronesRemaining <= 0)
            {
                command.Disable("Rucksacks_NoDronesLoaded".Translate());
            }
            else if (HasActiveDrone)
            {
                command.Disable("Rucksacks_AnotherDroneFromRucksackDeployed".Translate());
            }

            yield return command;
        }

        public bool CanDeploy(out string reason)
        {
            reason = null;
            if (!RucksackUtility.CanUseWornRucksack(Wearer, this))
            {
                reason = "Rucksacks_SelectedPawnCannotDeployDrone".Translate();
                return false;
            }
            if (Props.droneThingDef == null)
            {
                reason = "Rucksacks_MissingDroneThingDef".Translate();
                return false;
            }
            if (Wearer?.InMentalState == true)
            {
                reason = "Rucksacks_PawnMentalBreak".Translate();
                return false;
            }
            if (DronesRemaining <= 0)
            {
                reason = "Rucksacks_NoDronesLoaded".Translate();
                return false;
            }
            if (HasActiveDrone)
            {
                reason = "Rucksacks_AnotherDroneFromRucksackDeployed".Translate();
                return false;
            }
            return true;
        }

        public bool TryConsumeDrone()
        {
            EnsureInitialized();
            if (dronesRemaining <= 0)
            {
                return false;
            }
            dronesRemaining--;
            return true;
        }

        public bool TryAddDrone()
        {
            EnsureInitialized();
            if (dronesRemaining >= Props.maxDrones)
            {
                return false;
            }
            dronesRemaining++;
            return true;
        }

        public bool CanAcceptPackedDrone => DronesRemaining < Props.maxDrones;

        public bool CanReload => DronesRemaining < Props.maxDrones && !HasActiveDrone;

        public void ReloadToFull()
        {
            dronesRemaining = Mathf.Max(0, Props.maxDrones);
        }

        public void NotifyDroneDeployed(Thing drone)
        {
            activeDrone = drone;
        }

        public void NotifyDroneGone(Thing drone)
        {
            if (activeDrone == drone)
            {
                activeDrone = null;
            }
        }

        public override string CompInspectStringExtra()
        {
            return "Rucksacks_DronesLoadedInspect".Translate(DronesRemaining, Props.maxDrones);
        }

        private void EnsureInitialized()
        {
            if (dronesRemaining < 0)
            {
                dronesRemaining = Mathf.Max(0, Props.maxDrones);
            }
        }
    }
}
