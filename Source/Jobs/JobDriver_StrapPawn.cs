using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_StrapPawn : JobDriver
    {
        private bool IsUnstrapJob => TargetA.HasThing && TargetA.Thing == pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            bool reserved = IsUnstrapJob || pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
            RucksackDebug.Trace("StrapJob reservations reserved=" + reserved +
                " isUnstrap=" + IsUnstrapJob +
                " carrier=" + RucksackDebug.PawnSummary(pawn) +
                " targetA=" + RucksackDebug.TargetSummary(TargetA) +
                " job=" + RucksackDebug.JobSummary(job));
            return reserved;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompMedicalCarryRucksack comp = RucksackUtility.GetMedicalCarryComp(pawn);
            if (comp == null)
            {
                RucksackDebug.Trace("StrapJob MakeNewToils aborted; no comp carrier=" + RucksackDebug.PawnSummary(pawn) +
                    " job=" + RucksackDebug.JobSummary(job));
                yield break;
            }

            if (IsUnstrapJob)
            {
                RucksackDebug.Trace("StrapJob unstrap path carrier=" + RucksackDebug.PawnSummary(pawn) +
                    " passenger=" + RucksackDebug.PawnSummary(comp.CarriedPawn));
                yield return Toils_General.Wait(comp.Props.unstrapTicks, TargetIndex.None)
                    .WithProgressBarToilDelay(TargetIndex.A);
                yield return Toils_General.Do(() => comp.ReleasePassenger(pawn));
                yield break;
            }

            RucksackDebug.Trace("StrapJob strap path started carrier=" + RucksackDebug.PawnSummary(pawn) +
                " passenger=" + RucksackDebug.PawnSummary(TargetPawnA) +
                " job=" + RucksackDebug.JobSummary(job));
            AddFinishAction(condition =>
            {
                RucksackDebug.Trace("StrapJob finish action condition=" + condition +
                    " carrier=" + RucksackDebug.PawnSummary(pawn) +
                    " passenger=" + RucksackDebug.PawnSummary(TargetPawnA));
                RucksackUtility.EndStrapLock(pawn, TargetPawnA);
            });
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !RucksackUtility.CanStrapPawn(pawn, TargetPawnA, out _));

            yield return Toils_General.Do(() =>
            {
                RucksackDebug.Trace("StrapJob initial lock toil carrier=" + RucksackDebug.PawnSummary(pawn) +
                    " passenger=" + RucksackDebug.PawnSummary(TargetPawnA));
                RucksackUtility.BeginStrapLock(pawn, TargetPawnA);
            });

            Toil gotoPassenger = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            gotoPassenger.AddPreTickAction(() => RucksackUtility.BeginStrapLock(pawn, TargetPawnA));
            yield return gotoPassenger;

            Toil strapWait = Toils_General.Wait(comp.Props.strapTicks, TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.B);
            strapWait.AddPreTickAction(() => RucksackUtility.BeginStrapLock(pawn, TargetPawnA));
            yield return strapWait;
            yield return Toils_General.Do(() =>
            {
                RucksackDebug.Trace("StrapJob final TryStrap toil carrier=" + RucksackDebug.PawnSummary(pawn) +
                    " passenger=" + RucksackDebug.PawnSummary(TargetPawnA));
                if (!comp.TryStrap(TargetPawnA, out string reason))
                {
                    RucksackDebug.Trace("StrapJob final TryStrap failed reason=" + reason +
                        " carrier=" + RucksackDebug.PawnSummary(pawn) +
                        " passenger=" + RucksackDebug.PawnSummary(TargetPawnA));
                    Messages.Message(reason ?? "Rucksacks_CouldNotStrapPawn".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
            });
        }
    }
}
