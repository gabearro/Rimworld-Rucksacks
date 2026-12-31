using HarmonyLib;
using RimWorld;
using Verse;

namespace Rucksacks
{
    // Vanilla recognizes only Belt as a pack layer. Rucksacks occupy their own slot
    // but still need directional pack textures, depth ordering and body offsets.
    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.RenderAsPack))]
    public static class PawnRenderUtility_RenderAsPack_RucksackPatch
    {
        public static void Postfix(Apparel apparel, ref bool __result)
        {
            if (__result)
                return;

            var properties = apparel?.def?.apparel;
            if (properties?.wornGraphicData?.renderUtilityAsPack == true &&
                properties.LastLayer == RucksackDefOf.Rucksack)
                __result = true;
        }
    }
}
