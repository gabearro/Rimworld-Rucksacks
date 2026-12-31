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
            return CanStillPack() && pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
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

            Apparel rucksack = comp.TakePackedApparel(packedThingDef);
            if (rucksack == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            if (CanWearWithoutReplacing(rucksack))
            {
                pawn.apparel.Wear(rucksack);
                if (rucksack.Wearer == pawn)
                {
                    charge.Destroy(DestroyMode.Vanish);
                    pawn.outfits?.forcedHandler?.SetForced(rucksack, true);
                    Messages.Message("Rucksacks_BreachingChargePackedEquipped".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                    return;
                }
            }

            if (pawn.inventory?.innerContainer?.TryAdd(rucksack) == true)
            {
                charge.Destroy(DestroyMode.Vanish);
                Messages.Message("Rucksacks_BreachingChargePackedInventory".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }

            if (GenPlace.TryPlaceThing(rucksack, pawn.Position, pawn.Map, ThingPlaceMode.Near))
            {
                charge.Destroy(DestroyMode.Vanish);
                Messages.Message("Rucksacks_BreachingChargePacked".Translate(pawn.LabelShortCap), rucksack, MessageTypeDefOf.PositiveEvent);
                return;
            }

            comp.TryStorePackedApparel(rucksack);
            EndJobWith(JobCondition.Incompletable);
        }

        private bool CanWearWithoutReplacing(Apparel apparel)
        {
            return pawn?.apparel != null && apparel?.def?.apparel != null &&
                ApparelUtility.HasPartsToWear(pawn, apparel.def) &&
                pawn.apparel.CanWearWithoutDroppingAnything(apparel.def);
        }
    }
}
