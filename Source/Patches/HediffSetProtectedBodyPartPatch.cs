using HarmonyLib;
using Lilly.CustomGene.Gene;
using Verse;

namespace Lilly.CustomGene.Patches
{
    [HarmonyPatch(typeof(HediffSet), nameof(HediffSet.GetPartHealth))]
    internal static class HediffSet_ProtectedBodyPartPatch
    {
        private static void Postfix(HediffSet __instance, BodyPartRecord part, ref float __result)
        {
            if (__result > 0f || __instance?.pawn == null || part == null)
                return;

            // Do not pretend an already missing part has been restored.
            if (__instance.PartIsMissing(part))
                return;

            if (GeneDefConfigurator.ShouldProtectBodyPart(__instance.pawn, part))
                __result = 1f;
        }
    }
}
