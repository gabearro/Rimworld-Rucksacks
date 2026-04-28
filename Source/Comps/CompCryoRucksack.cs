using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class CompProperties_CryoRucksack : CompProperties
    {
        public int freezeTicks = 240;
        public int autoTriggerLethalThreshold = 6000;
        public int autoTriggerGraceTicks = 600;
        public float autoTriggerNearbyAllyRadius = 12f;

        public CompProperties_CryoRucksack()
        {
            compClass = typeof(CompCryoRucksack);
        }
    }

    public enum FreezeReason
    {
        AutoSelf,
        ManualSelf,
        ManualTarget
    }

    public class CompCryoRucksack : ThingComp
    {
        private int pendingAutoTriggerStartTick = -1;

        public CompProperties_CryoRucksack Props => (CompProperties_CryoRucksack)props;

        public Pawn Wearer => parent is Apparel apparel ? apparel.Wearer : null;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref pendingAutoTriggerStartTick, "pendingAutoTriggerStartTick", -1);
        }

        public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetWornGizmosExtra())
            {
                yield return gizmo;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Faction != Faction.OfPlayer || wearer.Dead || wearer.Downed)
            {
                yield break;
            }

            Command_Action selfFreezeCommand = new Command_Action
            {
                defaultLabel = "Cryo-freeze self",
                defaultDesc = "Activate the cryo-stasis rucksack on yourself immediately. Consumes the rucksack.",
                icon = TexCommand.HoldOpen,
                action = () =>
                {
                    if (!TryFreezePawn(wearer, FreezeReason.ManualSelf))
                    {
                        Messages.Message("Cannot cryo-freeze self right now.",
                            MessageTypeDefOf.RejectInput, historical: false);
                    }
                }
            };
            yield return selfFreezeCommand;

            Command_Action targetFreezeCommand = new Command_Action
            {
                defaultLabel = "Cryo-freeze target…",
                defaultDesc = "Walk to a humanlike pawn and place them in cryo-stasis. Consumes the rucksack.",
                icon = TexCommand.Attack,
                action = () => new Designator_CryoFreezeTarget(wearer, this).BeginTargeting()
            };
            yield return targetFreezeCommand;
        }

        public bool TryFreezePawn(Pawn target, FreezeReason reason)
        {
            if (target == null || target.Dead || target.Destroyed)
            {
                RucksackDebug.Trace("CryoTryFreezePawn invalid target reason=" + reason +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            HediffDef cryoDef = DefDatabase<HediffDef>.GetNamedSilentFail("Rucksack_CryoStasis");
            if (cryoDef == null)
            {
                RucksackDebug.Trace("CryoTryFreezePawn missing HediffDef Rucksack_CryoStasis");
                return false;
            }

            if (target.health == null || target.health.hediffSet == null)
            {
                RucksackDebug.Trace("CryoTryFreezePawn target health unavailable reason=" + reason +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            if (target.health.hediffSet.HasHediff(cryoDef))
            {
                if (reason != FreezeReason.AutoSelf)
                {
                    Messages.Message(target.LabelShortCap + " is already in cryo-stasis.",
                        target, MessageTypeDefOf.RejectInput, historical: false);
                }
                RucksackDebug.Trace("CryoTryFreezePawn already frozen reason=" + reason +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            Pawn wearer = Wearer;
            if (wearer == null || wearer.Map == null || target.Map != wearer.Map)
            {
                RucksackDebug.Trace("CryoTryFreezePawn map mismatch reason=" + reason +
                    " wearer=" + RucksackDebug.PawnSummary(wearer) +
                    " target=" + RucksackDebug.PawnSummary(target));
                return false;
            }

            RucksackDebug.Trace("CryoTryFreezePawn firing reason=" + reason +
                " wearer=" + RucksackDebug.PawnSummary(wearer) +
                " target=" + RucksackDebug.PawnSummary(target));

            target.jobs?.StopAll(ifLayingKeepLaying: false);
            target.pather?.StopDead();

            Hediff cryo = HediffMaker.MakeHediff(cryoDef, target);
            cryo.Severity = 1f;
            target.health.AddHediff(cryo);

            if (target.Map != null && target.Position.IsValid)
            {
                FleckMaker.ThrowDustPuff(target.DrawPos, target.Map, 1.5f);
            }

            Apparel apparel = parent as Apparel;
            if (apparel != null)
            {
                if (wearer.apparel?.WornApparel?.Contains(apparel) == true)
                {
                    wearer.apparel.Remove(apparel);
                }
                if (!apparel.Destroyed)
                {
                    apparel.Destroy(DestroyMode.Vanish);
                }
            }

            Messages.Message(target.LabelShortCap + " has been placed in cryo-stasis.",
                target, MessageTypeDefOf.NeutralEvent);
            return true;
        }
    }
}
