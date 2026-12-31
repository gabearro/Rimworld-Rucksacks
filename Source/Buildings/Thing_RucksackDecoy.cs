using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Thing_RucksackDecoy : Building, IAttackTarget, IAttackTargetSearcher
    {
        private Thing sourceRucksack;
        private Pawn deployer;
        private int expireTick = -1;
        private bool ending;

        Thing IAttackTarget.Thing => this;

        // Threat-only scans require a searcher even though the lure never fires.
        Thing IAttackTargetSearcher.Thing => this;

        Verb IAttackTargetSearcher.CurrentEffectiveVerb => null;

        LocalTargetInfo IAttackTargetSearcher.LastAttackedTarget => LocalTargetInfo.Invalid;

        int IAttackTargetSearcher.LastAttackTargetTick => -1;

        public LocalTargetInfo TargetCurrentlyAimingAt => LocalTargetInfo.Invalid;

        public float TargetPriorityFactor => 2.5f;

        public bool ThreatDisabled(IAttackTargetSearcher disabledFor)
        {
            return Destroyed || !Spawned || ending;
        }

        public void InitializeDeployed(Pawn deployerPawn, CompDecoyRucksack sourceComp, int? lifetimeTicks = null)
        {
            deployer = deployerPawn;
            sourceRucksack = sourceComp?.parent;
            expireTick = Find.TickManager.TicksGame + Mathf.Max(60, lifetimeTicks ?? sourceComp?.Props.lifetimeTicks ?? 1800);
            sourceComp?.NotifyDecoyDeployed(this);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref sourceRucksack, "sourceRucksack");
            Scribe_References.Look(ref deployer, "deployer");
            Scribe_Values.Look(ref expireTick, "expireTick", -1);
            Scribe_Values.Look(ref ending, "ending");
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (respawningAfterLoad)
            {
                GetSourceComp()?.NotifyDecoyDeployed(this);
            }
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            GetSourceComp()?.NotifyDecoyGone(this);
            base.DeSpawn(mode);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            ending = true;
            GetSourceComp()?.NotifyDecoyGone(this);
            base.Destroy(mode);
        }

        protected override void Tick()
        {
            base.Tick();
            if (expireTick > 0 && Find.TickManager.TicksGame >= expireTick)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                yield return gizmo;
            }

            if (Faction == Faction.OfPlayer && Spawned && !Destroyed)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Rucksacks_DismissDecoy".Translate(),
                    defaultDesc = "Rucksacks_DismissThisDecoyDesc".Translate(),
                    icon = TexCommand.DesirePower,
                    action = () => Destroy(DestroyMode.Vanish)
                };
            }
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!text.NullOrEmpty())
            {
                text += "\n";
            }
            if (expireTick > 0)
            {
                text += "Rucksacks_DecoyLifetimeInspect".Translate(Mathf.Max(0, expireTick - Find.TickManager.TicksGame).ToStringTicksToPeriod());
            }
            else
            {
                text += "Rucksacks_TargetDecoyActive".Translate();
            }
            return text;
        }

        private CompDecoyRucksack GetSourceComp()
        {
            return sourceRucksack?.TryGetComp<CompDecoyRucksack>();
        }
    }
}
