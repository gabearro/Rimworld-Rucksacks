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
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompCryoRucksack comp = TempGetCryoComp(pawn);
            RucksackDebug.Trace("CryoFreezeTargetJob start pawn=" + RucksackDebug.PawnSummary(pawn) +
                " target=" + RucksackDebug.TargetSummary(TargetA) +
                " job=" + RucksackDebug.JobSummary(job) +
                " hasComp=" + (comp != null));

            if (comp == null)
            {
                yield break;
            }

            HediffDef cryoDef = DefDatabase<HediffDef>.GetNamedSilentFail("Rucksack_CryoStasis");

            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() =>
            {
                Pawn target = TargetThingA as Pawn;
                if (target == null || target.Dead) return true;
                if (cryoDef != null && target.health.hediffSet.HasHediff(cryoDef)) return true;
                if (TempGetCryoComp(pawn) == null) return true;
                return false;
            });

            yield return Toils_Reserve.Reserve(TargetIndex.A);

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
                CompCryoRucksack live = TempGetCryoComp(pawn);
                if (target == null || live == null || !live.TryFreezePawn(target, FreezeReason.ManualTarget))
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            });
        }

        private static CompCryoRucksack TempGetCryoComp(Pawn p)
        {
            if (p?.apparel == null) return null;
            for (int i = 0; i < p.apparel.WornApparel.Count; i++)
            {
                CompCryoRucksack c = p.apparel.WornApparel[i].GetComp<CompCryoRucksack>();
                if (c != null) return c;
            }
            return null;
        }
    }
}
