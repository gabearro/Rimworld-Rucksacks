using RimWorld;
using UnityEngine;
using Verse;

namespace Rucksacks
{
    public class Thing_LaunchedDecoy : Thing
    {
        private Thing sourceRucksack;
        private Pawn launcher;
        private ThingDef decoyThingDef;
        private int decoyLifetimeTicks = 1800;
        private IntVec3 targetCell = IntVec3.Invalid;
        private Vector3 startDrawPos;
        private Vector3 targetDrawPos;
        private int launchStartTick;
        private int launchEndTick;

        public override Vector3 DrawPos
        {
            get
            {
                if (!targetCell.IsValid || launchEndTick <= launchStartTick)
                {
                    return base.DrawPos;
                }

                float progress = Mathf.Clamp01((Find.TickManager.TicksGame - launchStartTick) /
                    (float)(launchEndTick - launchStartTick));
                Vector3 arc = Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.6f);
                return Vector3.Lerp(startDrawPos, targetDrawPos, progress) + arc;
            }
        }

        public void InitializeLaunch(Pawn launcherPawn, CompDecoyRucksack sourceComp, IntVec3 landingCell)
        {
            launcher = launcherPawn;
            sourceRucksack = sourceComp?.parent;
            decoyThingDef = sourceComp?.Props.decoyThingDef;
            decoyLifetimeTicks = sourceComp?.Props.lifetimeTicks ?? 1800;
            targetCell = landingCell;
            startDrawPos = launcherPawn?.DrawPos ?? Position.ToVector3Shifted();
            targetDrawPos = landingCell.ToVector3Shifted();
            launchStartTick = Find.TickManager.TicksGame;
            launchEndTick = launchStartTick + Mathf.Max(5, sourceComp?.Props.launchTicks ?? 35);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref sourceRucksack, "sourceRucksack");
            Scribe_References.Look(ref launcher, "launcher");
            Scribe_Defs.Look(ref decoyThingDef, "decoyThingDef");
            Scribe_Values.Look(ref decoyLifetimeTicks, "decoyLifetimeTicks", 1800);
            Scribe_Values.Look(ref targetCell, "targetCell", IntVec3.Invalid);
            Scribe_Values.Look(ref startDrawPos, "startDrawPos");
            Scribe_Values.Look(ref targetDrawPos, "targetDrawPos");
            Scribe_Values.Look(ref launchStartTick, "launchStartTick");
            Scribe_Values.Look(ref launchEndTick, "launchEndTick");
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (startDrawPos == Vector3.zero)
            {
                startDrawPos = Position.ToVector3Shifted();
            }
            if (targetDrawPos == Vector3.zero && targetCell.IsValid)
            {
                targetDrawPos = targetCell.ToVector3Shifted();
            }
            if (respawningAfterLoad)
            {
                GetSourceComp()?.NotifyDecoyDeployed(this);
            }
        }

        protected override void Tick()
        {
            base.Tick();
            ThrowRocketTrail();
            if (Find.TickManager.TicksGame >= launchEndTick)
            {
                Land();
            }
        }

        public override string GetInspectString()
        {
            return "Rucksacks_DecoyDeploying".Translate();
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            GetSourceComp()?.NotifyDecoyGone(this);
            base.DeSpawn(mode);
        }

        private void ThrowRocketTrail()
        {
            if (!Spawned || Map == null || Find.TickManager.TicksGame % 3 != 0)
            {
                return;
            }

            Vector3 current = DrawPos;
            Vector3 direction = targetDrawPos - startDrawPos;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
            {
                current -= direction.normalized * 0.2f;
            }
            FleckMaker.ThrowDustPuff(current, Map, 0.45f);
        }

        private void Land()
        {
            CompDecoyRucksack comp = GetSourceComp();
            Map landingMap = Map;
            ThingDef landingDef = decoyThingDef ?? comp?.Props.decoyThingDef ?? RucksackDefOf.Rucksack_DeployedDecoy;
            int lifetimeTicks = decoyThingDef != null ? decoyLifetimeTicks : comp?.Props.lifetimeTicks ?? decoyLifetimeTicks;
            if (landingMap == null || landingDef == null)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }

            IntVec3 landingCell = targetCell;
            if (!RucksackUtility.CanDeployDecoyAt(landingCell, landingMap, landingDef, out _) &&
                !TryFindFallbackLandingCell(landingMap, landingDef, out landingCell))
            {
                comp?.NotifyDecoyGone(this);
                Messages.Message("Rucksacks_DecoyCouldNotDeployLanding".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                Destroy(DestroyMode.Vanish);
                return;
            }

            comp?.NotifyDecoyGone(this);
            Thing decoy = ThingMaker.MakeThing(landingDef);
            if (decoy == null)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }

            GenSpawn.Spawn(decoy, landingCell, landingMap, WipeMode.Vanish);
            if (decoy.def.CanHaveFaction)
            {
                decoy.SetFaction(Faction);
            }

            if (decoy is Thing_RucksackDecoy rucksackDecoy)
            {
                rucksackDecoy.InitializeDeployed(launcher, comp, lifetimeTicks);
            }
            else
            {
                comp?.NotifyDecoyDeployed(decoy);
            }

            FleckMaker.ThrowDustPuff(landingCell.ToVector3Shifted(), landingMap, 1.2f);
            Destroy(DestroyMode.Vanish);
        }

        private bool TryFindFallbackLandingCell(Map map, ThingDef decoyThingDef, out IntVec3 landingCell)
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(targetCell, 2f, useCenter: true))
            {
                if (RucksackUtility.CanDeployDecoyAt(cell, map, decoyThingDef, out _))
                {
                    landingCell = cell;
                    return true;
                }
            }

            landingCell = IntVec3.Invalid;
            return false;
        }

        private CompDecoyRucksack GetSourceComp()
        {
            return sourceRucksack?.TryGetComp<CompDecoyRucksack>();
        }
    }
}
