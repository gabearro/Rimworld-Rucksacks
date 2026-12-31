using Verse;
using Verse.AI;

namespace Rucksacks
{
    public static class RucksackDeploymentUtility
    {
        public static Job MakeJob(JobDef def, ThingComp comp, LocalTargetInfo targetA, LocalTargetInfo targetB = default)
        {
            Job job = JobMaker.MakeJob(def, targetA, targetB);
            job.targetC = comp.parent;
            return job;
        }

        public static T GetSourceComp<T>(Pawn pawn, Job job) where T : ThingComp
        {
            T comp = job?.targetC.Thing?.TryGetComp<T>();
            return RucksackUtility.CanUseWornRucksack(pawn, comp) ? comp : null;
        }
    }
}
