using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class CompProperties_RelayRucksack : CompProperties
    {
        public HediffDef linkedHediffDef;
        public int pulseIntervalTicks = 60;
        public int linkDurationTicks = 180;
        public float radius = 12f;

        public CompProperties_RelayRucksack()
        {
            compClass = typeof(CompRelayRucksack);
        }
    }

    public class CompRelayRucksack : ThingComp
    {
        private bool active = true;
        private int nextPulseTick;

        public CompProperties_RelayRucksack Props => (CompProperties_RelayRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref active, "relayActive", defaultValue: true);
            Scribe_Values.Look(ref nextPulseTick, "nextRelayPulseTick");
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Faction != Faction.OfPlayer || wearer.Dead || wearer.InMentalState)
            {
                yield break;
            }

            Command_Toggle command = new Command_Toggle
            {
                defaultLabel = "Rucksacks_RelayLink".Translate(),
                defaultDesc = "Rucksacks_RelayLinkDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/Rucksacks/RelayRucksack", reportFailure: false) ?? TexCommand.DesirePower,
                isActive = () => active,
                toggleAction = () => active = !active
            };

            if (Props.linkedHediffDef == null)
            {
                command.Disable("Rucksacks_MissingRelayHediff".Translate());
            }

            yield return command;
        }

        public void MaintainRelay()
        {
            Pawn wearer = Wearer;
            if (!active || Props.linkedHediffDef == null || !IsOperational(wearer))
            {
                return;
            }

            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame < nextPulseTick)
            {
                return;
            }
            nextPulseTick = ticksGame + Mathf.Max(15, Props.pulseIntervalTicks);

            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(wearer.Position, wearer.Map, Props.radius, useCenter: true))
            {
                Pawn target = thing as Pawn;
                if (CanLinkPawn(wearer, target))
                {
                    ApplyOrRefreshRelayHediff(target);
                }
            }
        }

        public override string CompInspectStringExtra()
        {
            string state = active ? "Rucksacks_RelayStateActive".Translate() : "Rucksacks_RelayStateOff".Translate();
            return "Rucksacks_RelayLinkInspect".Translate(state, Props.radius.ToString("0.#"));
        }

        private void ApplyOrRefreshRelayHediff(Pawn target)
        {
            Hediff hediff = target.health.hediffSet.GetFirstHediffOfDef(Props.linkedHediffDef);
            if (hediff == null)
            {
                hediff = target.health.AddHediff(Props.linkedHediffDef);
            }
            hediff.Severity = Mathf.Max(hediff.Severity, 1f);

            HediffComp_Disappears disappears = HediffUtility.TryGetComp<HediffComp_Disappears>(hediff);
            if (disappears != null)
            {
                disappears.SetDuration(Mathf.Max(30, Props.linkDurationTicks));
                disappears.ResetElapsedTicks();
            }
        }

        private static bool CanLinkPawn(Pawn wearer, Pawn target)
        {
            return target != null &&
                target.Spawned &&
                !target.Dead &&
                target.Map == wearer.Map &&
                target.Faction == wearer.Faction &&
                target.RaceProps != null &&
                target.RaceProps.Humanlike &&
                target.health?.hediffSet != null;
        }

        private static bool IsOperational(Pawn pawn)
        {
            return pawn != null && pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.InMentalState && pawn.Map != null;
        }
    }
}
