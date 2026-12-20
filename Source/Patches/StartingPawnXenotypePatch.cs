using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly.CustomGene.Settings;
using RimWorld;
using Verse;

namespace Lilly.CustomGene.Patches
{
    internal static class StartingPawnXenotypePatchUtility
    {
        private static readonly HashSet<int> ExplicitSelections = new HashSet<int>();
        private static readonly HashSet<string> AutoManagedXenotypeNames = new HashSet<string>(StringComparer.Ordinal);

        public static void ApplyToDefaultRequest(ref PawnGenerationRequest request)
        {
            LillyCustomGeneMod mod = LillyCustomGeneMod.Instance;
            if (mod?.Settings?.AutoSetStartingPawnXenotype != true)
                return;
            ApplyConfiguredXenotype(ref request, mod.Settings);
        }

        public static void ResolveIndexedRequest(int index, ref PawnGenerationRequest request)
        {
            if (ExplicitSelections.Contains(index))
                return;
            if (request.Context != PawnGenerationContext.PlayerStarter
                || request.ForcedCustomXenotype != null || request.AllowedXenotypes != null)
                return;

            CustomGeneSettings settings = LillyCustomGeneMod.Instance?.Settings;
            bool autoManaged = IsAutoManagedXenotype(request.ForcedXenotype, settings);
            bool vanillaDefault = request.ForcedXenotype == null || request.ForcedXenotype == XenotypeDefOf.Baseliner;
            if (!autoManaged && !vanillaDefault)
                return;

            // Undo values cached by older versions before evaluating the current option and race rule.
            if (autoManaged)
                request.ForcedXenotype = XenotypeDefOf.Baseliner;
            if (settings?.AutoSetStartingPawnXenotype == true)
                ApplyConfiguredXenotype(ref request, settings);

            SyncAlreadyGeneratedStartingPawn(index, request, settings);
        }

        private static void SyncAlreadyGeneratedStartingPawn(
            int index, PawnGenerationRequest request, CustomGeneSettings settings)
        {
            GameInitData initData = Find.GameInitData;
            if (index < 0 || initData?.startingAndOptionalPawns == null
                || index >= initData.startingAndOptionalPawns.Count)
                return;

            Pawn pawn = initData.startingAndOptionalPawns[index];
            if (pawn?.genes == null)
                return;

            XenotypeDef currentXenotype = pawn.genes.Xenotype;
            if (currentXenotype != XenotypeDefOf.Baseliner
                && !IsAutoManagedXenotype(currentXenotype, settings))
                return;

            XenotypeDef desiredXenotype = request.ForcedXenotype ?? XenotypeDefOf.Baseliner;
            if (currentXenotype != desiredXenotype)
                pawn.genes.SetXenotype(desiredXenotype);
        }

        public static void MarkExplicitSelection(int index) => ExplicitSelections.Add(index);

        public static void ReorderExplicitSelections(int from, int to)
        {
            if (from == to || ExplicitSelections.Count == 0)
                return;
            bool moved = ExplicitSelections.Contains(from);
            var updated = new HashSet<int>();
            foreach (int index in ExplicitSelections)
            {
                if (index == from) continue;
                if (from < to && index > from && index <= to) updated.Add(index - 1);
                else if (from > to && index >= to && index < from) updated.Add(index + 1);
                else updated.Add(index);
            }
            if (moved) updated.Add(to);
            ExplicitSelections.Clear();
            foreach (int index in updated) ExplicitSelections.Add(index);
        }

        public static void ClearExplicitSelections()
        {
            ExplicitSelections.Clear();
            AutoManagedXenotypeNames.Clear();
        }

        private static bool IsAutoManagedXenotype(XenotypeDef xenotype, CustomGeneSettings settings)
        {
            if (xenotype == null) return false;
            if (AutoManagedXenotypeNames.Contains(xenotype.defName)) return true;
            if (settings == null) return false;
            if (string.Equals(settings.StartingPawnDefaultXenotypeDefName, xenotype.defName, StringComparison.Ordinal))
                return true;
            return settings.StartingPawnRaceRules != null && settings.StartingPawnRaceRules.Any(rule =>
                rule != null && rule.UseReplacement
                && string.Equals(rule.ReplacementXenotypeDefName, xenotype.defName, StringComparison.Ordinal));
        }

        private static void ApplyConfiguredXenotype(ref PawnGenerationRequest request, CustomGeneSettings settings)
        {
            if (settings == null || !ModsConfig.BiotechActive || request.Context != PawnGenerationContext.PlayerStarter)
                return;
            ThingDef race = request.KindDef?.race;
            if (race?.race?.Humanlike != true)
                return;

            StartingPawnXenotypeRaceRule rule = settings.StartingPawnRaceRules?.FirstOrDefault(x =>
                x != null && string.Equals(x.RaceDefName, race.defName, StringComparison.Ordinal));
            if (rule != null && !rule.UseReplacement)
                return;

            string defName = rule != null && rule.UseReplacement
                ? rule.ReplacementXenotypeDefName
                : settings.StartingPawnDefaultXenotypeDefName;
            XenotypeDef xenotype = DefDatabase<XenotypeDef>.GetNamedSilentFail(defName);
            if (xenotype == null)
                return;
            request.ForcedXenotype = xenotype;
            request.ForcedCustomXenotype = null;
            AutoManagedXenotypeNames.Add(xenotype.defName);
        }
    }

    [HarmonyPatch]
    internal static class StartingPawnUtility_DefaultStartingPawnRequest_Patch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.PropertyGetter(typeof(StartingPawnUtility), "DefaultStartingPawnRequest");
        private static void Postfix(ref PawnGenerationRequest __result) =>
            StartingPawnXenotypePatchUtility.ApplyToDefaultRequest(ref __result);
    }

    [HarmonyPatch]
    internal static class StartingPawnUtility_GetGenerationRequest_Patch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(StartingPawnUtility), nameof(StartingPawnUtility.GetGenerationRequest), new[] { typeof(int) });
        private static void Postfix(int index, ref PawnGenerationRequest __result) =>
            StartingPawnXenotypePatchUtility.ResolveIndexedRequest(index, ref __result);
    }

    [HarmonyPatch]
    internal static class CharacterCardUtility_SetupGenerationRequest_Patch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(CharacterCardUtility), "SetupGenerationRequest");
        private static void Prefix(int index) =>
            StartingPawnXenotypePatchUtility.MarkExplicitSelection(index);
    }

    [HarmonyPatch]
    internal static class StartingPawnUtility_ReorderRequests_Patch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(StartingPawnUtility), nameof(StartingPawnUtility.ReorderRequests), new[] { typeof(int), typeof(int) });
        private static void Postfix(int from, int to) =>
            StartingPawnXenotypePatchUtility.ReorderExplicitSelections(from, to);
    }

    [HarmonyPatch]
    internal static class StartingPawnUtility_ClearAllStartingPawns_Patch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(StartingPawnUtility), nameof(StartingPawnUtility.ClearAllStartingPawns));
        private static void Postfix() =>
            StartingPawnXenotypePatchUtility.ClearExplicitSelections();
    }
}
