using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Thing_BreachingCharge : ThingWithComps
    {
        private CompBreachingCharge BreachingComp => GetComp<CompBreachingCharge>();

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn))
            {
                yield return option;
            }

            if (selPawn == null || selPawn.Faction != Faction.OfPlayer)
            {
                yield break;
            }

            CompBreachingCharge comp = BreachingComp;
            if (comp == null)
            {
                yield break;
            }

            if (!comp.CanArm(selPawn, out string reason))
            {
                yield return new FloatMenuOption("Rucksacks_BreachingChargeCannotArm".Translate(reason), null);
            }
            else
            {
                yield return new FloatMenuOption("Rucksacks_BreachingChargeArm".Translate(), () =>
                {
                    Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_ArmBreachingCharge, this);
                    selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                }, MenuOptionPriority.High, revalidateClickTarget: this);
            }

            if (!comp.CanPack(selPawn, out reason))
            {
                yield return new FloatMenuOption("Rucksacks_BreachingChargeCannotPack".Translate(reason), null);
                yield break;
            }

            yield return new FloatMenuOption("Rucksacks_BreachingChargePack".Translate(), () =>
            {
                Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_PackBreachingCharge, this);
                selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }, MenuOptionPriority.High, revalidateClickTarget: this);
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (BreachingComp?.IsArmed == true)
            {
                return text;
            }
            if (!text.NullOrEmpty())
            {
                text += "\n";
            }
            return text + "Rucksacks_BreachingChargeInspectUnarmed".Translate();
        }
    }
}
