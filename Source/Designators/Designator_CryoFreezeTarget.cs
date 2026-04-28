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
                    Messages.Message("Invalid cryo-freeze target.", MessageTypeDefOf.RejectInput, historical: false);
                    return;
                }

                JobDef jobDef = DefDatabase<JobDef>.GetNamedSilentFail("Rucksack_CryoFreezeTarget");
                if (jobDef == null)
                {
                    Messages.Message("Missing JobDef Rucksack_CryoFreezeTarget.", MessageTypeDefOf.RejectInput, historical: false);
                    return;
                }

                Job job = JobMaker.MakeJob(jobDef, target);
                job.playerForced = true;
                bool accepted = wearer.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                RucksackDebug.Trace("CryoDesignator dispatched accepted=" + accepted +
                    " wearer=" + RucksackDebug.PawnSummary(wearer) +
                    " target=" + RucksackDebug.PawnSummary(target));
                if (!accepted)
                {
                    Messages.Message(wearer.LabelShortCap + " cannot start cryo-freeze right now.",
                        MessageTypeDefOf.RejectInput, historical: false);
                }
            }, wearer);
        }

        private bool IsValidTarget(Pawn target)
        {
            if (target == null || target.DestroyedOrNull() || target.Dead) return false;
            if (!target.RaceProps.Humanlike) return false;
            if (target.Map != wearer.Map) return false;
            HediffDef cryoDef = DefDatabase<HediffDef>.GetNamedSilentFail("Rucksack_CryoStasis");
            if (cryoDef != null && target.health.hediffSet.HasHediff(cryoDef)) return false;
            if (!wearer.CanReach(target, PathEndMode.Touch, Danger.Deadly)) return false;
            return true;
        }
    }
}
