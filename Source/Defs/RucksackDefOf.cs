using RimWorld;
using Verse;

namespace Rucksacks
{
    [DefOf]
    public static class RucksackDefOf
    {
        public static JobDef Rucksack_StrapPawn;
        public static JobDef Rucksack_PassengerCarried;
        public static JobDef Rucksack_DeployShield;
        public static JobDef Rucksack_PackPortableShield;
        public static JobDef Rucksack_DeployBreachingCharge;
        public static JobDef Rucksack_ArmBreachingCharge;
        public static JobDef Rucksack_DeployDrone;
        public static JobDef Rucksack_PackKamikazeDrone;
        public static JobDef Rucksack_ReloadDroneRucksack;
        public static JobDef Rucksack_CryoFreezeTarget;

        public static HediffDef Rucksack_CarryingPassenger;
        public static HediffDef Rucksack_CryoStasis;

        public static ThingDef Apparel_CryoStasisRucksack;

        static RucksackDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(RucksackDefOf));
        }
    }
}
