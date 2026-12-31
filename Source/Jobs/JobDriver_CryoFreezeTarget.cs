using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_CryoFreezeTarget : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return SourceComp != null && pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        private CompCryoRucksack SourceComp
        {
            get
            {
                CompCryoRucksack comp = job.targetB.Thing?.TryGetComp<CompCryoRucksack>();
                return RucksackUtility.CanUseWornRucksack(pawn, comp) && RucksackUtility.GetCryoComp(pawn) == comp
                    ? comp : null;
            }
        }

        private bool CanFreezeTarget()
        {
            Pawn target = TargetThingA as Pawn;
            return SourceComp != null && target != null && !target.Dead && !target.Destroyed && target.Spawned &&
                target.Map == pawn.Map && target.RaceProps?.Humanlike == true && target.health?.hediffSet != null &&
                !target.health.hediffSet.HasHediff(RucksackDefOf.Rucksack_CryoStasis);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompCryoRucksack comp = SourceComp;
            RucksackDebug.Trace("CryoFreezeTargetJob start pawn=" + RucksackDebug.PawnSummary(pawn) +
                " target=" + RucksackDebug.TargetSummary(TargetA) +
                " job=" + RucksackDebug.JobSummary(job) +
                " hasComp=" + (comp != null));

            if (comp == null)
            {
                yield break;
            }

            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !CanFreezeTarget());

            Toil gotoTarget = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return gotoTarget;

            int waitTicks = comp.Props?.freezeTicks ?? 240;
            Toil waitToil = Toils_General.Wait(waitTicks, TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return waitToil;

            yield return Toils_General.Do(() =>
            {
                Pawn target = TargetThingA as Pawn;
                CompCryoRucksack live = SourceComp;
                if (!CanFreezeTarget() || !pawn.CanReachImmediate(target, PathEndMode.Touch) ||
                    !live.TryFreezePawn(target, FreezeReason.ManualTarget))
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            });
        }
    }
}
