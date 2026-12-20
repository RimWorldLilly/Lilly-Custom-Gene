using System.Reflection;
using HarmonyLib;
using Lilly.CustomGene;
using RimWorld;
using Verse;

namespace Lilly.CustomGene.Patches
{
    /// <summary>
    /// Overrides only the default request used for newly generated starting pawns.
    /// Explicit xenotype choices made on the starting-pawn card are stored separately
    /// and are not intercepted by this patch.
    /// </summary>
    [HarmonyPatch]
    internal static class StartingPawnUtility_DefaultStartingPawnRequest_Patch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(StartingPawnUtility), "DefaultStartingPawnRequest");
        }

        private static void Postfix(ref PawnGenerationRequest __result)
        {
            LillyCustomGeneMod mod = LillyCustomGeneMod.Instance;
            if (mod?.Settings?.AutoSetStartingPawnXenotype != true || !ModsConfig.BiotechActive)
                return;

            XenotypeDef customXenotype = DefDatabase<XenotypeDef>.GetNamedSilentFail("LillyCustomXenotype");
            if (customXenotype == null)
                return;

            __result.ForcedXenotype = customXenotype;
            __result.ForcedCustomXenotype = null;
        }
    }
}
