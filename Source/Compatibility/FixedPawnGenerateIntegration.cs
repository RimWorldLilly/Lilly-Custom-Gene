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
                ApplyConfiguredGenes(__0, GetSetting(__1));
            }
            catch (Exception ex)
            {
                Log.Error("[Lilly Custom Gene] Failed to add selected genes to a Fixed Pawn Generate pawn: " + ex);
            }
        }

        /// <summary>
        /// Reapplies per-FixedPawnDef settings to pawns already tracked by Fixed Pawn Generate.
        /// It does not regenerate a pawn or reapply unrelated FPG data.
        /// </summary>
        public static int ReapplyStoredPawns(out int failedCount)
        {
            failedCount = 0;
            if (!IsAvailable || !ModsConfig.BiotechActive
                || Current.ProgramState != ProgramState.Playing || Find.World == null)
                return 0;

            TryInitialize();

            try
            {
                Type utilityType = AccessTools.TypeByName(FixedPawnUtilityTypeName);
                PropertyInfo managerProperty = utilityType == null
                    ? null
                    : AccessTools.Property(utilityType, "Manager");
                object manager = managerProperty?.GetValue(null);
                if (manager == null)
                    return 0;

                FieldInfo storedPawnsField = AccessTools.Field(manager.GetType(), "spawnedPawns");
                IDictionary storedPawns = storedPawnsField?.GetValue(manager) as IDictionary;
                if (storedPawns == null)
                {
                    failedCount++;
                    Log.Warning("[Lilly Custom Gene] Could not read Fixed Pawn Generate's stored pawn registry.");
                    return 0;
                }

                List<KeyValuePair<Pawn, Def>> snapshot = new List<KeyValuePair<Pawn, Def>>();
                foreach (DictionaryEntry entry in storedPawns)
                {
                    Pawn pawn = entry.Key as Pawn;
                    Def fixedPawnDef = entry.Value as Def;
                    if (pawn != null && fixedPawnDef != null)
                        snapshot.Add(new KeyValuePair<Pawn, Def>(pawn, fixedPawnDef));
                }

                int updatedCount = 0;
                foreach (KeyValuePair<Pawn, Def> entry in snapshot)
                {
                    Pawn pawn = entry.Key;
                    if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.genes == null)
                        continue;

                    FixedPawnGeneSetting setting = GetSetting(entry.Value);
                    if (setting == null)
                        continue;

                    try
                    {
                        bool changed = false;
                        if (setting.OverrideXenotype)
                        {
                            changed |= ApplySelectedXenotype(pawn, setting);
                        }
                        else if (setting.RestoreOriginalXenotype)
                        {
                            changed |= ApplyOriginalXenotype(pawn, entry.Value);
                        }

                        int addedGenes = ApplyConfiguredGenes(pawn, setting);
                        changed |= addedGenes > 0;

                        if (changed)
                        {
                            pawn.needs?.mood?.thoughts?.situational?.Notify_SituationalThoughtsDirty();
                            updatedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        Log.Warning("[Lilly Custom Gene] Could not reapply FixedPawnDef '"
                            + entry.Value.defName + "' to pawn '" + pawn.LabelShort + "': " + ex);
                    }
                }

                Log.Message("[Lilly Custom Gene] Reapplied Fixed Pawn Generate settings to "
                    + updatedCount + " stored pawns. Failed: " + failedCount
                    + ", tracked: " + snapshot.Count + ".");
                return updatedCount;
            }
            catch (Exception ex)
            {
                failedCount++;
                Log.Error("[Lilly Custom Gene] Could not enumerate Fixed Pawn Generate's stored pawns: " + ex);
                return 0;
            }
        }

        private static bool ApplySelectedXenotype(Pawn pawn, FixedPawnGeneSetting setting)
        {
            if (pawn?.genes == null)
                return false;

            if (string.IsNullOrWhiteSpace(setting.XenotypeDefName))
                return ClearXenotype(pawn);

            XenotypeDef xenotype = DefDatabase<XenotypeDef>.GetNamedSilentFail(setting.XenotypeDefName);
            if (xenotype == null)
            {
                Log.Warning("[Lilly Custom Gene] Cannot reapply missing XenotypeDef '"
                    + setting.XenotypeDefName + "' to " + pawn.LabelShort + ".");
                return false;
            }

            // SetXenotype replaces existing xenogenes while preserving endogenes.
            pawn.genes.SetXenotype(xenotype);
            return true;
        }

        private static bool ApplyOriginalXenotype(Pawn pawn, Def fixedPawnDef)
        {
            string customName = GetOriginalCustomXenotypeName(fixedPawnDef);
            if (!string.IsNullOrWhiteSpace(customName))
            {
                if (ApplyCustomXenotype(pawn, customName))
                    return true;

                Log.Warning("[Lilly Custom Gene] Original custom xenotype '" + customName
                    + "' for FixedPawnDef '" + fixedPawnDef.defName
                    + "' could not be resolved. Falling back to the original XenotypeDef when available.");
            }

            XenotypeDef originalXenotype = GetOriginalXenotype(fixedPawnDef);
            if (originalXenotype != null)
            {
                pawn.genes.SetXenotype(originalXenotype);
                return true;
            }

            // If the FixedPawnDef had no explicit xenotype, keep the pawn's generated one.
            return false;
        }

        private static bool ApplyCustomXenotype(Pawn pawn, string customName)
        {
            if (pawn?.genes == null || string.IsNullOrWhiteSpace(customName))
                return false;

            IEnumerable customXenotypes = GetStaticMemberValue(
                typeof(CharacterCardUtility), "CustomXenotypesForReading") as IEnumerable;
            if (customXenotypes == null)
                return false;

            object customXenotype = customXenotypes.Cast<object>().FirstOrDefault(x =>
                string.Equals(GetMemberValue(x, "name") as string, customName, StringComparison.Ordinal));
            if (customXenotype == null)
                return false;

            IEnumerable customGeneEntries = GetMemberValue(customXenotype, "genes") as IEnumerable;
            if (customGeneEntries == null)
                return false;

            List<GeneDef> customGenes = customGeneEntries.Cast<object>().OfType<GeneDef>().ToList();
            bool inheritable = GetMemberValue(customXenotype, "inheritable") is bool value && value;
            object iconDef = GetMemberValue(customXenotype, "IconDef")
                ?? GetMemberValue(customXenotype, "iconDef");

            MethodInfo setXenotypeDirect = AccessTools.Method(
                typeof(Pawn_GeneTracker), "SetXenotypeDirect", new[] { typeof(XenotypeDef) });
            MethodInfo clearXenogenes = AccessTools.Method(typeof(Pawn_GeneTracker), "ClearXenogenes");
            FieldInfo xenotypeNameField = AccessTools.Field(typeof(Pawn_GeneTracker), "xenotypeName");
            FieldInfo iconDefField = AccessTools.Field(typeof(Pawn_GeneTracker), "iconDef");
            if (setXenotypeDirect == null || clearXenogenes == null
                || xenotypeNameField == null || iconDefField == null)
            {
                Log.Warning("[Lilly Custom Gene] This RimWorld version does not expose the fields needed "
                    + "to restore a custom xenotype on an existing pawn.");
                return false;
            }

            // Resolve all required members before clearing the current xenogenes.
            setXenotypeDirect.Invoke(pawn.genes, new object[] { null });
            clearXenogenes.Invoke(pawn.genes, null);
            xenotypeNameField.SetValue(pawn.genes, customName);
            iconDefField.SetValue(pawn.genes, iconDef);
            foreach (GeneDef geneDef in customGenes)
                pawn.genes.AddGene(geneDef, !inheritable);
            return true;
        }

        private static bool ClearXenotype(Pawn pawn)
        {
            if (pawn?.genes == null)
                return false;

            MethodInfo setXenotypeDirect = AccessTools.Method(
                typeof(Pawn_GeneTracker), "SetXenotypeDirect", new[] { typeof(XenotypeDef) });
            MethodInfo clearXenogenes = AccessTools.Method(typeof(Pawn_GeneTracker), "ClearXenogenes");
            if (setXenotypeDirect == null || clearXenogenes == null)
            {
                Log.Warning("[Lilly Custom Gene] Could not clear xenotype data on " + pawn.LabelShort + ".");
                return false;
            }

            setXenotypeDirect.Invoke(pawn.genes, new object[] { null });
            clearXenogenes.Invoke(pawn.genes, null);
            AccessTools.Field(typeof(Pawn_GeneTracker), "xenotypeName")?.SetValue(pawn.genes, null);
            AccessTools.Field(typeof(Pawn_GeneTracker), "iconDef")?.SetValue(pawn.genes, null);
            return true;
        }

        private static object GetStaticMemberValue(Type type, string memberName)
        {
            if (type == null)
                return null;

            FieldInfo field = AccessTools.Field(type, memberName);
            if (field != null && field.IsStatic)
                return field.GetValue(null);

            PropertyInfo property = AccessTools.Property(type, memberName);
            return property?.GetValue(null);
        }

        private static object GetMemberValue(object instance, string memberName)
        {
            if (instance == null)
                return null;

            FieldInfo field = AccessTools.Field(instance.GetType(), memberName);
            if (field != null)
                return field.GetValue(instance);

            PropertyInfo property = AccessTools.Property(instance.GetType(), memberName);
            return property?.GetValue(instance);
        }

        private static int ApplyConfiguredGenes(Pawn pawn, FixedPawnGeneSetting setting)
        {
            if (!ModsConfig.BiotechActive || pawn?.genes == null
                || setting?.GeneDefNames == null || setting.GeneDefNames.Count == 0)
                return 0;

            int addedCount = 0;
            foreach (string geneDefName in setting.GeneDefNames
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal))
            {
                GeneDef geneDef = DefDatabase<GeneDef>.GetNamedSilentFail(geneDefName);
                if (geneDef == null)
                    continue;

                Verse.Gene gene = pawn.genes.GetGene(geneDef);
                if (gene == null)
                {
                    pawn.genes.AddGene(geneDef, true);
                    gene = pawn.genes.GetGene(geneDef);
                    if (gene != null)
                        addedCount++;
                }

                if (gene == null)
                    continue;

                // Match Fixed Pawn Generate's forcedGenes priority behavior.
                foreach (Verse.Gene existingGene in pawn.genes.GenesListForReading)
                {
                    if (existingGene.def.endogeneCategory == geneDef.endogeneCategory)
                        existingGene.overriddenByGene = gene;
                }
                gene.overriddenByGene = null;
            }

            return addedCount;
        }
    }
}