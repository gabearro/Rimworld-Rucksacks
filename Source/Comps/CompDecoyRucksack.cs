using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class CompProperties_DecoyRucksack : CompProperties
    {
        public ThingDef decoyThingDef;
        public int deployTicks = 120;
        public int launchTicks = 35;
        public int launchDistance = 5;
        public int cooldownTicks = 900;
        public int lifetimeTicks = 1800;

        public CompProperties_DecoyRucksack()
        {
            compClass = typeof(CompDecoyRucksack);
        }
    }

    public class CompDecoyRucksack : ThingComp
    {
        private Thing activeDecoy;
        private int nextDeployTick;

        public CompProperties_DecoyRucksack Props => (CompProperties_DecoyRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public Thing ActiveDecoy
        {
            get
            {
                if (activeDecoy.DestroyedOrNull() || (!activeDecoy.Spawned && activeDecoy.MapHeld == null))
                {
                    activeDecoy = null;
                }
                return activeDecoy;
            }
        }

        public bool HasActiveDecoy => ActiveDecoy != null;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref activeDecoy, "activeDecoy");
            Scribe_Values.Look(ref nextDeployTick, "nextDeployTick");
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

            Command_Action command = new Command_Action
            {
                defaultLabel = "Launch decoy",
                defaultDesc = "Launch a target decoy forward from the rucksack.",
                icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/DeployedDecoy", reportFailure: false) ?? TexCommand.Install,
                action = () => RucksackUtility.TryStartLaunchDecoyJob(wearer, this, showMessages: true)
            };

            if (!CanDeploy(out string reason))
            {
                command.Disable(reason);
            }
            else if (!RucksackUtility.TryFindDecoyLaunchCell(wearer, this, out _, out reason))
            {
                command.Disable(reason);
            }

            yield return command;

            if (HasActiveDecoy)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Dismiss decoy",
                    defaultDesc = "Deactivate the currently deployed decoy.",
                    icon = TexCommand.DesirePower,
                    action = DismissActiveDecoy
                };
            }
        }

        public bool CanDeploy(out string reason)
        {
            reason = null;
            if (Props.decoyThingDef == null)
            {
                reason = "Missing decoy ThingDef.";
                return false;
            }
            if (Wearer?.InMentalState == true)
            {
                reason = "Pawn is having a mental break.";
                return false;
            }
            if (HasActiveDecoy)
            {
                reason = "A decoy from this rucksack is already deployed.";
                return false;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame < nextDeployTick)
            {
                reason = "Decoy recharging: " + ((nextDeployTick - ticksGame) / 60f).ToString("0.0") + " seconds.";
                return false;
            }
            return true;
        }

        public void NotifyDecoyDeployed(Thing decoy)
        {
            bool newDecoy = activeDecoy != decoy;
            activeDecoy = decoy;
            if (newDecoy)
            {
                nextDeployTick = Find.TickManager.TicksGame + Mathf.Max(0, Props.cooldownTicks);
            }
        }

        public void NotifyDecoyGone(Thing decoy)
        {
            if (activeDecoy == decoy)
            {
                activeDecoy = null;
            }
        }

        public override string CompInspectStringExtra()
        {
            string state = HasActiveDecoy ? "deployed" : "ready";
            if (!HasActiveDecoy && Find.TickManager.TicksGame < nextDeployTick)
            {
                state = "recharging " + ((nextDeployTick - Find.TickManager.TicksGame) / 60f).ToString("0.0") + "s";
            }
            return "Decoy rucksack: " + state;
        }

        private void DismissActiveDecoy()
        {
            Thing decoy = ActiveDecoy;
            if (decoy == null || decoy.Destroyed)
            {
                activeDecoy = null;
                return;
            }
            decoy.Destroy(DestroyMode.Vanish);
        }
    }
}
