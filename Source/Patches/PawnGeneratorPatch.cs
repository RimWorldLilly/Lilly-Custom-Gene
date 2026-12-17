using System.Reflection;
using HarmonyLib;
using Lilly.CustomGene.Gene;
using Verse;

namespace Lilly.CustomGene.Patches
{
    [HarmonyPatch]
    internal static class PawnGenerator_GeneratePawn_Patch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn),
                new[] { typeof(PawnGenerationRequest) });
        }

        private static void Postfix(Pawn __result)
        {
            GeneDefConfigurator.ApplyToPawn(__result);
        }
    }
}
