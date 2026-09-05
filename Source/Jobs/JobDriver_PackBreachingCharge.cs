using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class JobDriver_PackBreachingCharge : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            this.FailOn(() => pawn.InMentalState || !CanStillPack());

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(GetPackTicks(), TargetIndex.A)
                .FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch)
                .FailOn(() => !CanStillPack())
                .WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(PackCharge);
        }

        private CompBreachingCharge GetChargeComp()
        {
            return (TargetThingA as ThingWithComps)?.GetComp<CompBreachingCharge>();
        }

        private int GetPackTicks()
        {
            return GetChargeComp()?.Props?.packTicks ?? 180;
        }

        private bool CanStillPack()
        {
            return GetChargeComp()?.CanPack(pawn, out _) == true;
        }

        private void PackCharge()
        {
            ThingWithComps charge = TargetThingA as ThingWithComps;
            CompBreachingCharge comp = GetChargeComp();
            ThingDef packedThingDef = comp?.Props?.packedThingDef;
            if (charge == null || comp == null || packedThingDef == null || !comp.CanPack(pawn, out _))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            Apparel rucksack = ThingMaker.MakeThing(packedThingDef) as Apparel;
            if (rucksack == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            comp.ApplyPackedApparelState(rucksack, charge);
            charge.Destroy(DestroyMode.Vanish);
            if (CanWearWithoutReplacing(rucksack))
            {
                pawn.apparel.Wear(rucksack);
                Messages.Message("Rucksacks_BreachingChargePackedEquipped".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }

            if (pawn.inventory?.innerContainer?.TryAdd(rucksack) == true)
            {
                Messages.Message("Rucksacks_BreachingChargePackedInventory".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }

            GenPlace.TryPlaceThing(rucksack, pawn.Position, pawn.Map, ThingPlaceMode.Near);
            Messages.Message("Rucksacks_BreachingChargePacked".Translate(pawn.LabelShortCap), rucksack, MessageTypeDefOf.PositiveEvent);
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
