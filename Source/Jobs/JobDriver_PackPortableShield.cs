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
            this.FailOn(() => pawn.InMentalState);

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
            if (CanWearWithoutReplacing(rucksack))
            {
                pawn.apparel.Wear(rucksack);
                Messages.Message("Rucksacks_PortableShieldPackedEquipped".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }

            if (pawn.inventory?.innerContainer?.TryAdd(rucksack) == true)
            {
                Messages.Message("Rucksacks_PortableShieldPackedInventory".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }

            GenPlace.TryPlaceThing(rucksack, pawn.Position, pawn.Map, ThingPlaceMode.Near);
            Messages.Message("Rucksacks_PortableShieldPacked".Translate(pawn.LabelShortCap), rucksack, MessageTypeDefOf.PositiveEvent);
        }

        private bool CanWearWithoutReplacing(Apparel apparel)
        {
            if (pawn?.apparel?.WornApparel == null || apparel?.def?.apparel == null)
            {
                return false;
            }

            List<Apparel> wornApparel = pawn.apparel.WornApparel;
            for (int i = 0; i < wornApparel.Count; i++)
            {
                if (ApparelConflicts(wornApparel[i], apparel))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool ApparelConflicts(Apparel worn, Apparel candidate)
        {
            ApparelProperties wornProps = worn?.def?.apparel;
            ApparelProperties candidateProps = candidate?.def?.apparel;
            if (wornProps?.layers == null || wornProps.bodyPartGroups == null ||
                candidateProps?.layers == null || candidateProps.bodyPartGroups == null)
            {
                return false;
            }

            for (int i = 0; i < wornProps.layers.Count; i++)
            {
                if (!candidateProps.layers.Contains(wornProps.layers[i]))
                {
                    continue;
                }

                for (int j = 0; j < wornProps.bodyPartGroups.Count; j++)
                {
                    if (candidateProps.bodyPartGroups.Contains(wornProps.bodyPartGroups[j]))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
