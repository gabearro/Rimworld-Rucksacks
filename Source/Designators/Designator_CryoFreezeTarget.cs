using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Designator_CryoFreezeTarget
    {
        private readonly Pawn wearer;
        private readonly CompCryoRucksack comp;

        public Designator_CryoFreezeTarget(Pawn wearer, CompCryoRucksack comp)
        {
            this.wearer = wearer;
            this.comp = comp;
        }

        public void BeginTargeting()
        {
            TargetingParameters parameters = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetHumans = true,
                canTargetMechs = false,
                canTargetAnimals = false,
                canTargetBuildings = false,
                canTargetItems = false,
                validator = target => IsValidTarget(target.Thing as Pawn)
            };

            Find.Targeter.BeginTargeting(parameters, info =>
            {
                Pawn target = info.Pawn;
                if (!IsValidTarget(target))
                {
                    Messages.Message("Rucksacks_InvalidCryoFreezeTarget".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                    return;
                }

                JobDef jobDef = RucksackDefOf.Rucksack_CryoFreezeTarget;

                Job job = JobMaker.MakeJob(jobDef, target, comp.parent);
                job.playerForced = true;
                bool accepted = wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                RucksackDebug.Trace("CryoDesignator dispatched accepted=" + accepted +
                    " wearer=" + RucksackDebug.PawnSummary(wearer) +
                    " target=" + RucksackDebug.PawnSummary(target));
                if (!accepted)
                {
                    Messages.Message("Rucksacks_CannotStartCryoFreeze".Translate(wearer.LabelShortCap),
                        MessageTypeDefOf.RejectInput, historical: false);
                }
            }, wearer);
        }

        private bool IsValidTarget(Pawn target)
        {
            if (!RucksackUtility.CanUseWornRucksack(wearer, comp) || RucksackUtility.GetCryoComp(wearer) != comp) return false;
            if (target == null || target.DestroyedOrNull() || target.Dead) return false;
            if (target.RaceProps?.Humanlike != true) return false;
            if (!target.Spawned || target.Map != wearer.Map || target.health?.hediffSet == null) return false;
            if (target.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CryoStasis)) return false;
            if (!wearer.CanReach(target, PathEndMode.Touch, Danger.Deadly)) return false;
            return true;
        }
    }
}
