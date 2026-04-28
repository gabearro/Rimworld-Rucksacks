using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_PackPortableShield : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(GetPackTicks(), TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(PackShield);
        }

        private int GetPackTicks()
        {
            return (TargetThingA as Building_PortableShield)?.GetComp<CompDeployedPortableShield>()?.Props?.packTicks ?? 180;
        }

        private void PackShield()
        {
            Building_PortableShield shield = TargetThingA as Building_PortableShield;
            CompProperties_DeployedPortableShield props = shield?.GetComp<CompDeployedPortableShield>()?.Props;
            if (shield == null || props?.packedThingDef == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            Apparel rucksack = ThingMaker.MakeThing(props.packedThingDef) as Apparel;
            if (rucksack == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            shield.GetComp<CompDeployedPortableShield>()?.ApplyPackedApparelState(rucksack, shield);
            shield.Destroy(DestroyMode.Vanish);
            pawn.apparel.Wear(rucksack);
            Messages.Message(pawn.LabelShortCap + " packed and equipped the portable shield.", pawn, MessageTypeDefOf.PositiveEvent);
        }
    }
}
