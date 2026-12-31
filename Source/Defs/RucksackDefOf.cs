using RimWorld;
using Verse;

namespace Rucksacks
{
    [DefOf]
    public static class RucksackDefOf
    {
        public static ApparelLayerDef Rucksack;

        public static JobDef Rucksack_StrapPawn;
        public static JobDef Rucksack_PassengerCarried;
        public static JobDef Rucksack_DeployShield;
        public static JobDef Rucksack_PackPortableShield;
        public static JobDef Rucksack_DeployBreachingCharge;
        public static JobDef Rucksack_ArmBreachingCharge;
        public static JobDef Rucksack_PackBreachingCharge;
        public static JobDef Rucksack_DeployDrone;
        public static JobDef Rucksack_PackKamikazeDrone;
        public static JobDef Rucksack_ReloadDroneRucksack;
        public static JobDef Rucksack_ReloadTriageRucksack;
        public static JobDef Rucksack_ReloadMendingRucksack;
        public static JobDef Rucksack_CryoFreezeTarget;
        public static JobDef Rucksack_DeployDecoy;

        public static HediffDef Rucksack_CarryingPassenger;
        public static HediffDef Rucksack_CryoStasis;
        public static HediffDef Rucksack_TriageStabilized;
        public static HediffDef Rucksack_RelayLinked;

        public static ThingDef Rucksack_Cryo;
        public static ThingDef Rucksack_DeployedDecoy;
        public static ThingDef Rucksack_LaunchedDecoy;
        public static ThingDef Rucksack_DroneReloadPod;

        static RucksackDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(RucksackDefOf));
        }
    }
}
