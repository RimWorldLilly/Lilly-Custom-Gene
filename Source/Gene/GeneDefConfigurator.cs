using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Lilly.CustomGene.Settings;
using RimWorld;
using Verse;

namespace Lilly.CustomGene.Gene
{
    public static class GeneDefConfigurator
    {
        private const string GeneDefName = "LillyCustomGene";
        private const string MoodThoughtDefName = "MoodOffsetVeryHappyLillyCustomGene";
        private static readonly HashSet<string> ProtectedBodyPartDefNames = new HashSet<string>(StringComparer.Ordinal);
        private static readonly FieldInfo GeneCachedDescriptionField =
            typeof(GeneDef).GetField("cachedDescription", BindingFlags.Instance | BindingFlags.NonPublic);
        private static GeneDef cachedGene;
        private static bool geneBaselineCaptured;
        private static readonly Dictionary<XenotypeDef, List<GeneDef>> xenotypeGeneBaselines =
            new Dictionary<XenotypeDef, List<GeneDef>>();

        private static Dictionary<string, object> numericBaseline;
        private static Dictionary<string, object> booleanBaseline;
        private static List<StatModifier> baseOffsets;
        private static List<StatModifier> baseFactors;
        private static List<Aptitude> baseAptitudes;
        private static List<PawnCapacityModifier> baseCapacityMods;
        private static List<DamageFactor> baseDamageFactors;
        private static List<NeedDef> baseEnabledNeeds;
        private static List<NeedDef> baseDisabledNeeds;
        private static List<HediffDef> baseImmuneHediffs;
        private static List<HediffDef> basePreventHediffs;
        private static List<AbilityDef> baseAbilities;

        public static void ApplyAll()
        {
            if (!ModsConfig.BiotechActive)
                return;

            CustomGeneSettings settings = LillyCustomGeneMod.Instance?.Settings;
            if (settings == null)
                return;

            settings.EnsureDefaults();
            RefreshProtectedBodyPartCache(settings);
            GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            if (gene == null)
            {
                Log.Warning("[Lilly Custom Gene] GeneDef not found. Is Biotech active?");
                return;
            }

            CaptureGeneBaseline(gene);
            RestoreGeneBaseline(gene);
            gene.statOffsets ??= new List<StatModifier>();
            gene.statFactors ??= new List<StatModifier>();
            gene.aptitudes ??= new List<Aptitude>();
            gene.capMods ??= new List<PawnCapacityModifier>();
            gene.damageFactors ??= new List<DamageFactor>();

            ApplyNumericFieldSettings(gene, settings);
            ApplyBiostatSettings(gene, settings);
            ApplyBooleanFieldSettings(gene, settings);
            ApplyStatSettings(gene, settings);
            ApplyAptitudes(gene, settings);
            ApplyCapacityOffsets(gene, settings);
            ApplyDamageFactors(gene, settings);
            ApplyDefLists(gene, settings);
            ApplyMoodEffectSettings(gene, settings);
            ApplyXenotypeTargets(settings, gene);
            ApplyCustomXenotypeGenes(settings);
            ApplyToExistingPawns(true);
        }

        private static void RefreshProtectedBodyPartCache(CustomGeneSettings settings)
        {
            ProtectedBodyPartDefNames.Clear();
            if (settings?.ProtectedBodyParts == null)
                return;

            foreach (GeneToggleSetting entry in settings.ProtectedBodyParts)
            {
                if (entry != null && entry.Enabled && !string.IsNullOrEmpty(entry.DefName))
                    ProtectedBodyPartDefNames.Add(entry.DefName);
            }
        }

        /// <summary>
        /// True only for an active LillyCustomGene carrier and an enabled protected body part.
        /// </summary>
        public static bool ShouldProtectBodyPart(Pawn pawn, BodyPartRecord part)
        {
            if (!ModsConfig.BiotechActive || pawn?.genes == null || part?.def == null
                || ProtectedBodyPartDefNames.Count == 0)
                return false;

            GeneDef customGene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            return customGene != null
                && pawn.genes.HasActiveGene(customGene)
                && ProtectedBodyPartDefNames.Contains(part.def.defName);
        }

        /// <summary>
        /// Reapplies the current GeneDef configuration and refreshes every loaded pawn
        /// that has (or receives) LillyCustomGene. Returns -1 when no game is loaded.
        /// </summary>
        public static int ReapplyAndRefreshExistingPawns()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.World == null
                || !ModsConfig.BiotechActive)
                return -1;

            ApplyAll();

            GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            if (gene == null)
                return 0;

            return PawnsFinder.AllMapsWorldAndTemporary_Alive.Count(pawn =>
                pawn?.genes != null && pawn.genes.GenesListForReading.Any(x => x.def == gene));
        }

        private static void CaptureGeneBaseline(GeneDef gene)
        {
            if (geneBaselineCaptured && cachedGene == gene)
                return;

            cachedGene = gene;
            numericBaseline = new Dictionary<string, object>(StringComparer.Ordinal);
            booleanBaseline = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (FieldInfo field in typeof(GeneDef).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.FieldType == typeof(float) || field.FieldType == typeof(int))
                    numericBaseline[field.Name] = field.GetValue(gene);
                else if (field.FieldType == typeof(bool))
                    booleanBaseline[field.Name] = field.GetValue(gene);
            }

            baseOffsets = CloneStats(gene.statOffsets);
            baseFactors = CloneStats(gene.statFactors);
            baseAptitudes = gene.aptitudes?.Select(x => new Aptitude(x.skill, x.level)).ToList();
            baseCapacityMods = gene.capMods?.Select(CloneCapacity).ToList();
            baseDamageFactors = gene.damageFactors?.Select(x =>
                new DamageFactor { damageDef = x.damageDef, factor = x.factor }).ToList();
            baseEnabledNeeds = gene.enablesNeeds?.ToList();
            baseDisabledNeeds = gene.disablesNeeds?.ToList();
            baseImmuneHediffs = gene.makeImmuneTo?.ToList();
            basePreventHediffs = gene.hediffGiversCannotGive?.ToList();
            baseAbilities = gene.abilities?.ToList();
            geneBaselineCaptured = true;
        }

        private static void RestoreGeneBaseline(GeneDef gene)
        {
            foreach (KeyValuePair<string, object> pair in numericBaseline)
                typeof(GeneDef).GetField(pair.Key, BindingFlags.Instance | BindingFlags.Public)?.SetValue(gene, pair.Value);
            foreach (KeyValuePair<string, object> pair in booleanBaseline)
                typeof(GeneDef).GetField(pair.Key, BindingFlags.Instance | BindingFlags.Public)?.SetValue(gene, pair.Value);

            gene.statOffsets = CloneStats(baseOffsets);
            gene.statFactors = CloneStats(baseFactors);
            gene.aptitudes = baseAptitudes?.Select(x => new Aptitude(x.skill, x.level)).ToList();
            gene.capMods = baseCapacityMods?.Select(CloneCapacity).ToList();
            gene.damageFactors = baseDamageFactors?.Select(x =>
                new DamageFactor { damageDef = x.damageDef, factor = x.factor }).ToList();
            gene.enablesNeeds = baseEnabledNeeds?.ToList();
            gene.disablesNeeds = baseDisabledNeeds?.ToList();
            gene.makeImmuneTo = baseImmuneHediffs?.ToList();
            gene.hediffGiversCannotGive = basePreventHediffs?.ToList();
            gene.abilities = baseAbilities?.ToList();
        }

        private static List<StatModifier> CloneStats(List<StatModifier> source)
        {
            return source?.Select(x => new StatModifier { stat = x.stat, value = x.value }).ToList();
        }

        private static PawnCapacityModifier CloneCapacity(PawnCapacityModifier source)
        {
            return new PawnCapacityModifier
            {
                capacity = source.capacity,
                offset = source.offset,
                postFactor = source.postFactor,
                setMax = source.setMax,
                statFactorMod = source.statFactorMod,
                setMaxCurveOverride = source.setMaxCurveOverride,
                setMaxCurveEvaluateStat = source.setMaxCurveEvaluateStat
            };
        }

        private static void ApplyNumericFieldSettings(GeneDef gene, CustomGeneSettings settings)
        {
            foreach (GeneValueSetting entry in settings.NumericGeneFields.Where(x => x != null && x.Enabled))
            {
                if (entry.Key == "biostatCpx" || entry.Key == "biostatMet" || entry.Key == "biostatArc")
                    continue;

                FieldInfo field = typeof(GeneDef).GetField(entry.Key, BindingFlags.Instance | BindingFlags.Public);
                if (field == null || (field.FieldType != typeof(float) && field.FieldType != typeof(int)))
                    continue;
                try
                {
                    object value = field.FieldType == typeof(int)
                        ? (object)Convert.ToInt32(Math.Round(entry.Value), CultureInfo.InvariantCulture)
                        : entry.Value;
                    field.SetValue(gene, value);
                }
                catch (Exception ex)
                {
                    Log.Warning("[Lilly Custom Gene] Could not set GeneDef field " + entry.Key + ": " + ex.Message);
                }
            }
        }

        private static void ApplyBiostatSettings(GeneDef gene, CustomGeneSettings settings)
        {
            SetGeneDefIntegerField(gene, "biostatCpx", settings.BiostatCpx);
            SetGeneDefIntegerField(gene, "biostatMet", settings.BiostatMet);
            SetGeneDefIntegerField(gene, "biostatArc", settings.BiostatArc);
        }

        private static void SetGeneDefIntegerField(GeneDef gene, string fieldName, int value)
        {
            FieldInfo field = typeof(GeneDef).GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
            if (field == null || field.FieldType != typeof(int))
            {
                Log.Warning("[Lilly Custom Gene] GeneDef integer field was not found: " + fieldName);
                return;
            }

            field.SetValue(gene, value);
        }

        private static void ApplyBooleanFieldSettings(GeneDef gene, CustomGeneSettings settings)
        {
            foreach (GeneBoolFieldSetting entry in settings.BooleanGeneFields.Where(x => x != null && x.UseOverride))
            {
                FieldInfo field = typeof(GeneDef).GetField(entry.FieldName, BindingFlags.Instance | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(bool))
                    field.SetValue(gene, entry.Value);
            }
        }

        private static void ApplyStatSettings(GeneDef gene, CustomGeneSettings settings)
        {
            ApplyStatList(gene.statOffsets, settings.StatOffsets, DefDatabase<StatDef>.GetNamedSilentFail);
            ApplyStatList(gene.statFactors, settings.StatFactors, DefDatabase<StatDef>.GetNamedSilentFail);
        }

        private static void ApplyStatList(List<StatModifier> target, List<GeneValueSetting> entries,
            Func<string, StatDef> resolver)
        {
            foreach (GeneValueSetting entry in entries.Where(x => x != null && x.Enabled))
            {
                StatDef stat = resolver(entry.Key);
                if (stat == null) continue;
                StatModifier existing = target.FirstOrDefault(x => x.stat == stat);
                if (existing == null)
                {
                    existing = new StatModifier { stat = stat };
                    target.Add(existing);
                }
                existing.value = entry.Value;
            }
        }

        private static void ApplyAptitudes(GeneDef gene, CustomGeneSettings settings)
        {
            foreach (GeneValueSetting entry in settings.Aptitudes.Where(x => x != null && x.Enabled))
            {
                SkillDef skill = DefDatabase<SkillDef>.GetNamedSilentFail(entry.Key);
                if (skill == null) continue;
                Aptitude existing = gene.aptitudes.FirstOrDefault(x => x.skill == skill);
                if (existing == null)
                {
                    existing = new Aptitude(skill, 0);
                    gene.aptitudes.Add(existing);
                }
                existing.level = Convert.ToInt32(Math.Round(entry.Value), CultureInfo.InvariantCulture);
            }
        }

        private static void ApplyCapacityOffsets(GeneDef gene, CustomGeneSettings settings)
        {
            foreach (GeneValueSetting entry in settings.CapacityOffsets.Where(x => x != null && x.Enabled))
            {
                PawnCapacityDef capacity = DefDatabase<PawnCapacityDef>.GetNamedSilentFail(entry.Key);
                if (capacity == null) continue;
                PawnCapacityModifier existing = gene.capMods.FirstOrDefault(x => x.capacity == capacity);
                if (existing == null)
                {
                    existing = new PawnCapacityModifier { capacity = capacity };
                    gene.capMods.Add(existing);
                }
                existing.offset = entry.Value;
            }
        }

        private static void ApplyDamageFactors(GeneDef gene, CustomGeneSettings settings)
        {
            foreach (GeneValueSetting entry in settings.DamageFactors.Where(x => x != null && x.Enabled))
            {
                DamageDef damage = DefDatabase<DamageDef>.GetNamedSilentFail(entry.Key);
                if (damage == null) continue;
                DamageFactor existing = gene.damageFactors.FirstOrDefault(x => x.damageDef == damage);
                if (existing == null)
                {
                    existing = new DamageFactor { damageDef = damage };
                    gene.damageFactors.Add(existing);
                }
                existing.factor = entry.Value;
            }
        }

        private static void ApplyDefLists(GeneDef gene, CustomGeneSettings settings)
        {
            AddSelected(settings.EnabledNeeds, gene.enablesNeeds, DefDatabase<NeedDef>.GetNamedSilentFail, x => gene.enablesNeeds = x);
            AddSelected(settings.DisabledNeeds, gene.disablesNeeds, DefDatabase<NeedDef>.GetNamedSilentFail, x => gene.disablesNeeds = x);
            AddSelected(settings.ImmuneHediffs, gene.makeImmuneTo, DefDatabase<HediffDef>.GetNamedSilentFail, x => gene.makeImmuneTo = x);
            AddSelected(settings.PreventHediffs, gene.hediffGiversCannotGive, DefDatabase<HediffDef>.GetNamedSilentFail, x => gene.hediffGiversCannotGive = x);
            AddSelected(settings.Abilities, gene.abilities, DefDatabase<AbilityDef>.GetNamedSilentFail, x => gene.abilities = x);
        }

        private static void AddSelected<TDef>(List<GeneToggleSetting> entries, List<TDef> target,
            Func<string, TDef> resolver, Action<List<TDef>> assign) where TDef : Def
        {
            foreach (GeneToggleSetting entry in entries.Where(x => x != null && x.Enabled))
            {
                TDef def = resolver(entry.DefName);
                if (def == null) continue;
                if (target == null)
                {
                    target = new List<TDef>();
                    assign(target);
                }
                if (!target.Contains(def))
                    target.Add(def);
            }
        }

        private static void ApplyXenotypeTargets(CustomGeneSettings settings, GeneDef gene)
        {
            foreach (XenotypeDef xenotype in DefDatabase<XenotypeDef>.AllDefsListForReading)
            {
                if (xenotype == null) continue;
                if (!xenotypeGeneBaselines.ContainsKey(xenotype))
                    xenotypeGeneBaselines[xenotype] = xenotype.genes?.ToList() ?? new List<GeneDef>();
                xenotype.genes = xenotypeGeneBaselines[xenotype].ToList();
                if (settings.SelectedXenotypeDefNames.Contains(xenotype.defName)
                    && !xenotype.genes.Contains(gene))
                    xenotype.genes.Add(gene);
            }
        }

        private static void ApplyCustomXenotypeGenes(CustomGeneSettings settings)
        {
            XenotypeDef customXenotype = DefDatabase<XenotypeDef>.GetNamedSilentFail("LillyCustomXenotype");
            if (customXenotype == null)
                return;

            List<GeneDef> selectedGenes = new List<GeneDef>();
            HashSet<string> seenDefNames = new HashSet<string>(StringComparer.Ordinal);
            IEnumerable<string> selectedDefNames = settings.CustomXenotypeGeneDefNames
                ?? Enumerable.Empty<string>();
            foreach (string defName in selectedDefNames)
            {
                if (string.IsNullOrWhiteSpace(defName) || !seenDefNames.Add(defName))
                    continue;

                GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(defName);
                if (gene != null)
                    selectedGenes.Add(gene);
            }

            customXenotype.genes = selectedGenes;
        }

        private static void ApplyMoodEffectSettings(GeneDef gene, CustomGeneSettings settings)
        {
            ThoughtDef thought = DefDatabase<ThoughtDef>.GetNamedSilentFail(MoodThoughtDefName);
            if (thought == null || thought.stages.NullOrEmpty())
            {
                Log.Warning("[Lilly Custom Gene] Mood ThoughtDef or its first stage was not found: "
                    + MoodThoughtDefName);
                return;
            }

            thought.stages[0].baseMoodEffect = settings.MoodEffectEnabled
                ? settings.MoodEffectValue
                : 0f;

            // GeneDef caches its rendered description; clear it so the displayed mood value
            // follows changes made in Mod Options.
            GeneCachedDescriptionField?.SetValue(gene, null);
        }

        public static bool ShouldApplyToPawn(Pawn pawn)
        {
            if (pawn == null || pawn.genes == null || pawn.def == null)
                return false;

            CustomGeneSettings settings = LillyCustomGeneMod.Instance?.Settings;
            if (settings == null) return false;

            bool raceMatch = settings.SelectedRaceDefNames.Contains(pawn.def.defName);
            bool xenotypeMatch = pawn.genes.Xenotype != null
                && settings.SelectedXenotypeDefNames.Contains(pawn.genes.Xenotype.defName);
            return raceMatch || xenotypeMatch;
        }

        public static void ApplyToPawn(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || !ShouldApplyToPawn(pawn))
                return;

            GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            if (gene == null) return;
            if (!pawn.genes.GenesListForReading.Any(x => x.def == gene))
                pawn.genes.AddGene(gene, true);
        }

        public static void ApplyToExistingPawns(bool refreshGeneCaches = false)
        {
            if (Current.ProgramState != ProgramState.Playing || Find.World == null)
                return;
            CustomGeneSettings settings = LillyCustomGeneMod.Instance?.Settings;
            if (settings == null)
                return;
            bool hasTargets = settings.SelectedRaceDefNames.Count > 0
                || settings.SelectedXenotypeDefNames.Count > 0;
            if (!refreshGeneCaches && !hasTargets)
                return;

            GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            if (gene == null) return;

            MethodInfo notifyGenesChanged = AccessTools.Method(typeof(Pawn_GeneTracker), "Notify_GenesChanged");
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (hasTargets)
                    ApplyToPawn(pawn);
                if (!refreshGeneCaches || pawn?.genes == null
                    || !pawn.genes.GenesListForReading.Any(x => x.def == gene))
                    continue;

                if (notifyGenesChanged != null)
                {
                    try
                    {
                        notifyGenesChanged.Invoke(pawn.genes, new object[] { gene });
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[Lilly Custom Gene] Could not refresh gene cache for "
                            + pawn.LabelShort + ": " + ex.Message);
                    }
                }

                pawn.needs?.mood?.thoughts?.situational?.Notify_SituationalThoughtsDirty();
            }
        }
    }
}
