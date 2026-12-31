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
            return CanStillPack() && pawn.Reserve(TargetA, job, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !CanStillPack());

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

        private bool CanStillPack()
        {
            return (TargetThingA as Building_PortableShield)?.GetComp<CompDeployedPortableShield>()?.CanPack(pawn, out _) == true;
        }

        private void PackShield()
        {
            Building_PortableShield shield = TargetThingA as Building_PortableShield;
            CompDeployedPortableShield comp = shield?.GetComp<CompDeployedPortableShield>();
            CompProperties_DeployedPortableShield props = comp?.Props;
            if (shield == null || props?.packedThingDef == null || !comp.CanPack(pawn, out _))
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            Apparel rucksack = comp.TakePackedApparel(props.packedThingDef);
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
                    shield.Destroy(DestroyMode.Vanish);
                    pawn.outfits?.forcedHandler?.SetForced(rucksack, true);
                    Messages.Message("Rucksacks_PortableShieldPackedEquipped".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                    return;
                }
            }

            if (pawn.inventory?.innerContainer?.TryAdd(rucksack) == true)
            {
                shield.Destroy(DestroyMode.Vanish);
                Messages.Message("Rucksacks_PortableShieldPackedInventory".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
                return;
            }

            if (GenPlace.TryPlaceThing(rucksack, pawn.Position, pawn.Map, ThingPlaceMode.Near))
            {
                shield.Destroy(DestroyMode.Vanish);
                Messages.Message("Rucksacks_PortableShieldPacked".Translate(pawn.LabelShortCap), rucksack, MessageTypeDefOf.PositiveEvent);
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
