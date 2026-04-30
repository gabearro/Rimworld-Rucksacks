using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_ArmBreachingCharge : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            this.FailOn(() => pawn.InMentalState || !CanStillArm());

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(GetArmTicks(), TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .FailOn(() => !CanStillArm())
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(ArmCharge);
        }

        private CompBreachingCharge GetChargeComp()
        {
            return (TargetThingA as ThingWithComps)?.GetComp<CompBreachingCharge>();
        }

        private int GetArmTicks()
        {
            return GetChargeComp()?.Props?.armTicks ?? 60;
        }

        private bool CanStillArm()
        {
            return GetChargeComp()?.CanArm(pawn, out _) == true;
        }

        private void ArmCharge()
        {
            CompBreachingCharge comp = GetChargeComp();
            if (comp == null || !comp.Arm(pawn))
            {
                EndJobWith(JobCondition.Incompletable);
            }
        }
    }
}
