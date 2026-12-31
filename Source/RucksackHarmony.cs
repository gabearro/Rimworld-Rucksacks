using System;
using HarmonyLib;
using Verse;

namespace Rucksacks
{
    [StaticConstructorOnStartup]
    public static class RucksackHarmony
    {
        static RucksackHarmony()
        {
            try
            {
                RucksackDebug.Trace("Harmony patching start assembly=" + typeof(RucksackHarmony).Assembly.Location);
                new Harmony("gabriel.rucksacks").PatchAll(typeof(RucksackHarmony).Assembly);
                BreachingChargeThingDefUtility.EnsureRegistered();
                RucksackDebug.Trace("Harmony patching complete");
                Log.Message("[Rucksacks] Initialized: Harmony patches applied; runtime " + Environment.Version + ".");
            }
            catch (Exception ex)
            {
                Log.Error("[Rucksacks trace] Harmony patching failed: " + ex);
                throw;
            }
        }
    }
}
