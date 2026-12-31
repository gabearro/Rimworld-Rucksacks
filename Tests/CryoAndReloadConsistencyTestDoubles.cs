using RimWorld;
using Verse;
using Verse.AI;

namespace Verse
{
    public class TargetingParameters
    {
        public bool canTargetPawns, canTargetHumans, canTargetMechs, canTargetAnimals, canTargetBuildings, canTargetItems;
        public Func<LocalTargetInfo, bool> validator;
    }

    public class Targeter
    {
        public TargetingParameters Parameters;
        public Action<LocalTargetInfo> Action;
        public void BeginTargeting(TargetingParameters parameters, Action<LocalTargetInfo> action, Pawn caster)
        { Parameters = parameters; Action = action; }
    }
}

namespace Rucksacks
{
    public enum FreezeReason { AutoSelf, ManualSelf, ManualTarget }

    public class CompCryoRucksack : ThingComp
    {
        public class Properties { public int freezeTicks = 240; }
        public Properties Props = new();
        public Pawn Wearer => (parent as Apparel)?.Wearer;
        public int Freezes;
        public virtual bool TryFreezePawn(Pawn target, FreezeReason reason) { Freezes++; return true; }
    }

    public static partial class RucksackUtility
    {
        public static CompCryoRucksack GetCryoComp(Pawn pawn) => pawn?.apparel?.WornApparel
            .Select(apparel => apparel.TryGetComp<CompCryoRucksack>()).FirstOrDefault(comp => comp != null);

        public static bool CanUseWornRucksack(Pawn pawn, ThingComp comp) =>
            pawn != null && pawn.Spawned && !pawn.Destroyed && !pawn.Dead && !pawn.Downed && !pawn.InMentalState &&
            comp?.parent is Apparel apparel && !apparel.Destroyed && apparel.Wearer == pawn &&
            pawn.apparel?.WornApparel?.Contains(apparel) == true;

        public static bool StabilizeCryoBloodLoss(Pawn pawn) => false;

        public static bool TryStartReloadTriageRucksackJob(Pawn pawn, Thing medicine, bool forced = false, bool showMessages = true)
        {
            Job job = MakeReloadTriageRucksackJob(pawn, TriageComp, medicine, forced);
            job.def = RucksackDefOf.Rucksack_ReloadTriageRucksack;
            return pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }
    }
}
