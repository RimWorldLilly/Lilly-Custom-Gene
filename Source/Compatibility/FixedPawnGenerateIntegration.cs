using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly.CustomGene.Settings;
using RimWorld;
using Verse;

namespace Lilly.CustomGene.Compatibility
{
    /// <summary>
    /// Optional, reflection-only integration with Fixed Pawn Generate.
    /// No compile-time assembly reference or hard dependency is required.
    /// </summary>
    public static class FixedPawnGenerateIntegration
    {
        private const string FixedPawnDefTypeName = "FixedPawnGenerate.FixedPawnDef";
        private const string FixedPawnUtilityTypeName = "FixedPawnGenerate.FixedPawnUtility";
        private static bool patchesInstalled;
        private static bool missingMethodsLogged;

        public static bool IsAvailable => AccessTools.TypeByName(FixedPawnDefTypeName) != null;

        public static void TryInitialize()
        {
            if (patchesInstalled)
                return;

            Type utilityType = AccessTools.TypeByName(FixedPawnUtilityTypeName);
            if (utilityType == null)
                return;

            MethodInfo modifyRequest = AccessTools.Method(utilityType, "ModifyRequest");
            MethodInfo modifyPawn = AccessTools.Method(utilityType, "ModifyPawn");
            if (modifyRequest == null || modifyPawn == null)
            {
                if (!missingMethodsLogged)
                {
                    Log.Warning("[Lilly Custom Gene] Fixed Pawn Generate was detected, but its generation hooks were not found. "
                        + "This version of Fixed Pawn Generate is not supported by the optional integration.");
                    missingMethodsLogged = true;
                }
                return;
            }

            try
            {
                Harmony harmony = new Harmony(LillyCustomGeneMod.HarmonyId);
                harmony.Patch(modifyRequest,
                    postfix: new HarmonyMethod(AccessTools.Method(
                        typeof(FixedPawnGenerateIntegration), nameof(ModifyRequestPostfix))));
                harmony.Patch(modifyPawn,
                    postfix: new HarmonyMethod(AccessTools.Method(
                        typeof(FixedPawnGenerateIntegration), nameof(ModifyPawnPostfix))));

                patchesInstalled = true;
                Log.Message("[Lilly Custom Gene] Optional Fixed Pawn Generate integration enabled.");
            }
            catch (Exception ex)
            {
                Log.Error("[Lilly Custom Gene] Could not install the Fixed Pawn Generate compatibility patches: " + ex);
            }
        }

        public static List<Def> GetFixedPawnDefs()
        {
            Type fixedPawnDefType = AccessTools.TypeByName(FixedPawnDefTypeName);
            if (fixedPawnDefType == null)
                return new List<Def>();

            try
            {
                Type databaseType = typeof(DefDatabase<>).MakeGenericType(fixedPawnDefType);
                PropertyInfo defsProperty = databaseType.GetProperty(
                    "AllDefsListForReading", BindingFlags.Public | BindingFlags.Static);
                IEnumerable defs = defsProperty?.GetValue(null) as IEnumerable;
                if (defs == null)
                    return new List<Def>();

                return defs.Cast<object>()
                    .OfType<Def>()
                    .OrderBy(x => x.modContentPack?.Name ?? "Core", StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.defName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                Log.Warning("[Lilly Custom Gene] Could not enumerate FixedPawnDef definitions: " + ex.Message);
                return new List<Def>();
            }
        }

        public static PawnKindDef GetPawnKind(Def fixedPawnDef)
        {
            return GetFieldValue(fixedPawnDef, "pawnKind") as PawnKindDef;
        }

        public static XenotypeDef GetOriginalXenotype(Def fixedPawnDef)
        {
            return GetFieldValue(fixedPawnDef, "xenotype") as XenotypeDef;
        }

        public static string GetOriginalCustomXenotypeName(Def fixedPawnDef)
        {
            return GetFieldValue(fixedPawnDef, "customXenotype") as string;
        }

        private static object GetFieldValue(Def fixedPawnDef, string fieldName)
        {
            if (fixedPawnDef == null)
                return null;

            FieldInfo field = AccessTools.Field(fixedPawnDef.GetType(), fieldName);
            return field?.GetValue(fixedPawnDef);
        }

        private static FixedPawnGeneSetting GetSetting(object fixedPawnDef)
        {
            string defName = (fixedPawnDef as Def)?.defName;
            if (string.IsNullOrWhiteSpace(defName))
                return null;

            CustomGeneSettings settings = LillyCustomGeneMod.Instance?.Settings;
            return settings?.GetFixedPawnGeneSetting(defName, false);
        }

        /// <summary>
        /// Fixed Pawn Generate has already populated the request from its FixedPawnDef.
        /// Override only the selected def's xenotype here, immediately before generation.
        /// </summary>
        private static void ModifyRequestPostfix(ref PawnGenerationRequest __0, object __1)
        {
            if (!ModsConfig.BiotechActive)
                return;

            try
            {
                FixedPawnGeneSetting setting = GetSetting(__1);
                if (setting == null || !setting.OverrideXenotype)
                    return;

                if (string.IsNullOrWhiteSpace(setting.XenotypeDefName))
                {
                    // An explicit empty choice clears both FixedPawnDef.xenotype and
                    // FixedPawnDef.customXenotype for this generated pawn only.
                    __0.ForcedXenotype = null;
                    __0.ForcedCustomXenotype = null;
                    return;
                }

                XenotypeDef xenotype = DefDatabase<XenotypeDef>.GetNamedSilentFail(setting.XenotypeDefName);
                if (xenotype == null)
                {
                    Log.Warning("[Lilly Custom Gene] FixedPawnDef '" + ((Def)__1).defName
                        + "' refers to unavailable XenotypeDef '" + setting.XenotypeDefName + "'. "
                        + "Its original Fixed Pawn Generate xenotype was left unchanged.");
                    return;
                }

                __0.ForcedXenotype = xenotype;
                __0.ForcedCustomXenotype = null;
            }
            catch (Exception ex)
            {
                Log.Error("[Lilly Custom Gene] Failed to override Fixed Pawn Generate xenotype: " + ex);
            }
        }

        /// <summary>
        /// Fixed Pawn Generate applies its native pawn data in ModifyPawn. Add selected genes
        /// afterward so its own forcedGenes override handling remains intact.
        /// </summary>
        private static void ModifyPawnPostfix(Pawn __0, object __1)
        {
            if (!ModsConfig.BiotechActive || __0?.genes == null)
                return;

            try
            {
                FixedPawnGeneSetting setting = GetSetting(__1);
                if (setting?.GeneDefNames == null || setting.GeneDefNames.Count == 0)
                    return;

                foreach (string geneDefName in setting.GeneDefNames
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.Ordinal))
                {
                    GeneDef geneDef = DefDatabase<GeneDef>.GetNamedSilentFail(geneDefName);
                    if (geneDef == null)
                        continue;

                    Verse.Gene gene = __0.genes.GetGene(geneDef);
                    if (gene == null)
                    {
                        __0.genes.AddGene(geneDef, true);
                        gene = __0.genes.GetGene(geneDef);
                    }

                    if (gene == null)
                        continue;

                    // Match Fixed Pawn Generate's own forcedGenes behavior: the selected
                    // gene takes precedence over another gene in the same endogene category.
                    foreach (Verse.Gene existingGene in __0.genes.GenesListForReading)
                    {
                        if (existingGene.def.endogeneCategory == geneDef.endogeneCategory)
                            existingGene.overriddenByGene = gene;
                    }
                    gene.overriddenByGene = null;
                }
            }
            catch (Exception ex)
            {
                Log.Error("[Lilly Custom Gene] Failed to add selected genes to a Fixed Pawn Generate pawn: " + ex);
            }
        }
    }
}