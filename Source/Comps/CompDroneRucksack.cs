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
                    defaultLabel = "Recall drone",
                    defaultDesc = "Walk to the deployed drone and pack it back into this rucksack.",
                    icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/KamikazeDrone", reportFailure: false) ?? TexCommand.Install,
                    action = () => RucksackUtility.TryStartRecallDroneJob(wearer, this, showMessages: true)
                };

                if (deployedDrone == null || deployedDrone.Destroyed || !deployedDrone.Spawned)
                {
                    recallCommand.Disable("Drone is no longer available.");
                }
                else if (deployedDrone.Map != wearer.Map)
                {
                    recallCommand.Disable("Drone is on another map.");
                }
                else if (!CanAcceptPackedDrone)
                {
                    recallCommand.Disable("Rucksack magazine is full.");
                }
                else if (!deployedDrone.CanPackInto(wearer, out string reason))
                {
                    recallCommand.Disable(GenText.CapitalizeFirst(reason ?? "Cannot recall drone."));
                }

                yield return recallCommand;
            }

            if (DronesRemaining <= 0)
            {
                Command_Action reloadCommand = new Command_Action
                {
                    defaultLabel = "Reload drone rucksack (0/" + Props.maxDrones + ")",
                    defaultDesc = "Reload this rucksack from a drone reload pod.",
                    icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/DroneRucksackReloadPod", reportFailure: false) ?? TexCommand.Install,
                    action = () => RucksackUtility.TryStartReloadDroneRucksackJob(wearer, this, forced: true, showMessages: true)
                };

                if (Props.reloadThingDef == null)
                {
                    reloadCommand.Disable("Missing drone reload pod ThingDef.");
                }
                else if (HasActiveDrone)
                {
                    reloadCommand.Disable("A drone from this rucksack is already deployed.");
                }

                yield return reloadCommand;
                yield break;
            }

            Command_Action command = new Command_Action
            {
                defaultLabel = "Deploy drone (" + DronesRemaining + "/" + Props.maxDrones + ")",
                defaultDesc = "Deploy a drone from this rucksack. Only one drone can be active at a time.",
                icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/KamikazeDrone", reportFailure: false) ?? TexCommand.Install,
                action = () => Find.DesignatorManager.Select(new Designator_DeployDroneRucksack(wearer, this))
            };

            if (Props.droneThingDef == null)
            {
                command.Disable("Missing drone ThingDef.");
            }
            else if (DronesRemaining <= 0)
            {
                command.Disable("No drones loaded.");
            }
            else if (HasActiveDrone)
            {
                command.Disable("A drone from this rucksack is already deployed.");
            }

            yield return command;
        }

        public bool CanDeploy(out string reason)
        {
            reason = null;
            if (Props.droneThingDef == null)
            {
                reason = "Missing drone ThingDef.";
                return false;
            }
            if (Wearer?.InMentalState == true)
            {
                reason = "Pawn is having a mental break.";
                return false;
            }
            if (DronesRemaining <= 0)
            {
                reason = "No drones loaded.";
                return false;
            }
            if (HasActiveDrone)
            {
                reason = "A drone from this rucksack is already deployed.";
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
            return "Drones loaded: " + DronesRemaining + "/" + Props.maxDrones;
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
