using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rucksacks
{
    public class Building_PortableShield : Building
    {
        private CompDeployedPortableShield DeployedComp => GetComp<CompDeployedPortableShield>();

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

            CompDeployedPortableShield comp = DeployedComp;
            if (comp == null)
            {
                yield return new FloatMenuOption("Rucksacks_PackPortableShieldMissingRucksackDef".Translate(), null);
                yield break;
            }
            if (!comp.CanPack(selPawn, out string reason))
            {
                yield return new FloatMenuOption(reason, null);
                yield break;
            }

            yield return new FloatMenuOption("Rucksacks_PackAndWearPortableShield".Translate(), () =>
            {
                if (comp.CanPack(selPawn, out _))
                {
                    Job job = JobMaker.MakeJob(RucksackDefOf.Rucksack_PackPortableShield, this);
                    selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                }
            }, MenuOptionPriority.High, revalidateClickTarget: this);
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!text.NullOrEmpty())
            {
                text += "\n";
            }
            return text + "Rucksacks_PortableShieldPackInspect".Translate();
        }
    }
}
