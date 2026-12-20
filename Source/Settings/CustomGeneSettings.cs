using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace Lilly.CustomGene.Settings
{
    public sealed class CustomGeneSettings : ModSettings
    {
        public List<string> SelectedRaceDefNames = new List<string>();
        public List<string> SelectedXenotypeDefNames = new List<string>();
        public List<string> CustomXenotypeGeneDefNames = new List<string> { "LillyCustomGene" };
        public bool AutoSetStartingPawnXenotype;
        public string StartingPawnDefaultXenotypeDefName = "LillyCustomXenotype";
        public List<StartingPawnXenotypeRaceRule> StartingPawnRaceRules = new List<StartingPawnXenotypeRaceRule>();
        public List<FixedPawnGeneSetting> FixedPawnGeneSettings = new List<FixedPawnGeneSetting>();
        private bool customXenotypeGenesInitialized = true;
        public List<GeneValueSetting> StatOffsets = new List<GeneValueSetting>();
        public List<GeneValueSetting> StatFactors = new List<GeneValueSetting>();
        public List<GeneValueSetting> Aptitudes = new List<GeneValueSetting>();
        public List<GeneValueSetting> CapacityOffsets = new List<GeneValueSetting>();
        public List<GeneValueSetting> DamageFactors = new List<GeneValueSetting>();
        public List<GeneValueSetting> NumericGeneFields = new List<GeneValueSetting>();
        // These are edited in the combined biostat/mood category, not the generic numeric-field list.
        public int BiostatCpx;
        public int BiostatMet = 10;
        public int BiostatArc;
        public List<GeneBoolFieldSetting> BooleanGeneFields = new List<GeneBoolFieldSetting>();
        public List<GeneToggleSetting> EnabledNeeds = new List<GeneToggleSetting>();
        public List<GeneToggleSetting> DisabledNeeds = new List<GeneToggleSetting>();
        public List<GeneToggleSetting> ImmuneHediffs = new List<GeneToggleSetting>();
        public List<GeneToggleSetting> PreventHediffs = new List<GeneToggleSetting>();
        public List<GeneToggleSetting> ProtectedBodyParts = new List<GeneToggleSetting>();
        public List<GeneToggleSetting> Abilities = new List<GeneToggleSetting>();
        public bool MoodEffectEnabled = true;
        public float MoodEffectValue = 1000f;
        private bool definitionsDiscovered;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref SelectedRaceDefNames, "selectedRaceDefNames", LookMode.Value);
            Scribe_Collections.Look(ref SelectedXenotypeDefNames, "selectedXenotypeDefNames", LookMode.Value);
            Scribe_Collections.Look(ref CustomXenotypeGeneDefNames, "customXenotypeGeneDefNames", LookMode.Value);
            Scribe_Values.Look(ref AutoSetStartingPawnXenotype, "autoSetStartingPawnXenotype", false);
            Scribe_Values.Look(ref StartingPawnDefaultXenotypeDefName, "startingPawnDefaultXenotypeDefName", "LillyCustomXenotype");
            Scribe_Collections.Look(ref StartingPawnRaceRules, "startingPawnRaceRules", LookMode.Deep);
            Scribe_Collections.Look(ref FixedPawnGeneSettings, "fixedPawnGeneSettings", LookMode.Deep);
            Scribe_Values.Look(ref customXenotypeGenesInitialized, "customXenotypeGenesInitialized", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && !customXenotypeGenesInitialized)
            {
                CustomXenotypeGeneDefNames = new List<string> { "LillyCustomGene" };
                customXenotypeGenesInitialized = true;
            }
            Scribe_Collections.Look(ref StatOffsets, "statOffsets", LookMode.Deep);
            Scribe_Collections.Look(ref StatFactors, "statFactors", LookMode.Deep);
            Scribe_Collections.Look(ref Aptitudes, "aptitudes", LookMode.Deep);
            Scribe_Collections.Look(ref CapacityOffsets, "capacityOffsets", LookMode.Deep);
            Scribe_Collections.Look(ref DamageFactors, "damageFactors", LookMode.Deep);
            Scribe_Collections.Look(ref NumericGeneFields, "numericGeneFields", LookMode.Deep);
            Scribe_Values.Look(ref BiostatCpx, "biostatCpx", 0);
            Scribe_Values.Look(ref BiostatMet, "biostatMet", 10);
            Scribe_Values.Look(ref BiostatArc, "biostatArc", 0);
            Scribe_Collections.Look(ref BooleanGeneFields, "booleanGeneFields", LookMode.Deep);
            Scribe_Collections.Look(ref EnabledNeeds, "enabledNeeds", LookMode.Deep);
            Scribe_Collections.Look(ref DisabledNeeds, "disabledNeeds", LookMode.Deep);
            Scribe_Collections.Look(ref ImmuneHediffs, "immuneHediffs", LookMode.Deep);
            Scribe_Collections.Look(ref PreventHediffs, "preventHediffs", LookMode.Deep);
            Scribe_Collections.Look(ref ProtectedBodyParts, "protectedBodyParts", LookMode.Deep);
            Scribe_Collections.Look(ref Abilities, "abilities", LookMode.Deep);
            Scribe_Values.Look(ref MoodEffectEnabled, "moodEffectEnabled", true);
            Scribe_Values.Look(ref MoodEffectValue, "moodEffectValue", 1000f);
        }

        public void CopyFrom(CustomGeneSettings source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            SelectedRaceDefNames = source.SelectedRaceDefNames?.Where(x => x != null).ToList()
                ?? new List<string>();
            SelectedXenotypeDefNames = source.SelectedXenotypeDefNames?.Where(x => x != null).ToList()
                ?? new List<string>();
            CustomXenotypeGeneDefNames = source.customXenotypeGenesInitialized
                ? source.CustomXenotypeGeneDefNames?.Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.Ordinal).ToList() ?? new List<string>()
                : new List<string> { "LillyCustomGene" };
            customXenotypeGenesInitialized = true;
            AutoSetStartingPawnXenotype = source.AutoSetStartingPawnXenotype;
            StartingPawnDefaultXenotypeDefName = source.StartingPawnDefaultXenotypeDefName;
            StartingPawnRaceRules = source.StartingPawnRaceRules?.Where(x => x != null)
                .Select(x => x.Clone()).ToList() ?? new List<StartingPawnXenotypeRaceRule>();
            FixedPawnGeneSettings = source.FixedPawnGeneSettings?.Where(x => x != null)
                .Select(x => x.Clone()).ToList() ?? new List<FixedPawnGeneSetting>();
            StatOffsets = CloneValues(source.StatOffsets);
            StatFactors = CloneValues(source.StatFactors);
            Aptitudes = CloneValues(source.Aptitudes);
            CapacityOffsets = CloneValues(source.CapacityOffsets);
            DamageFactors = CloneValues(source.DamageFactors);
            NumericGeneFields = CloneValues(source.NumericGeneFields);
            BiostatCpx = source.BiostatCpx;
            BiostatMet = source.BiostatMet;
            BiostatArc = source.BiostatArc;
            BooleanGeneFields = source.BooleanGeneFields?.Where(x => x != null)
                .Select(x => new GeneBoolFieldSetting(x.FieldName) { UseOverride = x.UseOverride, Value = x.Value })
                .ToList() ?? new List<GeneBoolFieldSetting>();
            EnabledNeeds = CloneToggles(source.EnabledNeeds);
            DisabledNeeds = CloneToggles(source.DisabledNeeds);
            ImmuneHediffs = CloneToggles(source.ImmuneHediffs);
            PreventHediffs = CloneToggles(source.PreventHediffs);
            ProtectedBodyParts = CloneToggles(source.ProtectedBodyParts);
            Abilities = CloneToggles(source.Abilities);
            MoodEffectEnabled = source.MoodEffectEnabled;
            MoodEffectValue = source.MoodEffectValue;

            // Presets may have been created with a different mod list. Rediscover current Defs
            // after copying so newly available entries are appended with their normal defaults.
            definitionsDiscovered = false;
            EnsureDefaults();
        }


        public FixedPawnGeneSetting GetFixedPawnGeneSetting(string fixedPawnDefName, bool create)
        {
            if (string.IsNullOrWhiteSpace(fixedPawnDefName))
                return null;

            FixedPawnGeneSettings ??= new List<FixedPawnGeneSetting>();
            FixedPawnGeneSetting setting = FixedPawnGeneSettings.FirstOrDefault(x =>
                x != null && string.Equals(x.FixedPawnDefName, fixedPawnDefName, StringComparison.Ordinal));
            if (setting == null && create)
            {
                setting = new FixedPawnGeneSetting(fixedPawnDefName);
                FixedPawnGeneSettings.Add(setting);
            }
            return setting;
        }

        private static List<GeneValueSetting> CloneValues(List<GeneValueSetting> source)
        {
            return source?.Where(x => x != null)
                .Select(x => new GeneValueSetting(x.Key, x.Value) { Enabled = x.Enabled })
                .ToList() ?? new List<GeneValueSetting>();
        }

        private static List<GeneToggleSetting> CloneToggles(List<GeneToggleSetting> source)
        {
            return source?.Where(x => x != null)
                .Select(x => new GeneToggleSetting(x.DefName) { Enabled = x.Enabled })
                .ToList() ?? new List<GeneToggleSetting>();
        }

        /// <summary>
        /// Restores gene-effect options only. Target race and xenotype selections are preserved.
        /// </summary>
        public void ResetEffectSettingsToDefaults()
        {
            EnsureDefaults();

            StatOffsets.Clear();
            StatFactors.Clear();
            Aptitudes.Clear();
            CapacityOffsets.Clear();
            DamageFactors.Clear();
            NumericGeneFields.Clear();
            BooleanGeneFields.Clear();
            EnabledNeeds.Clear();
            DisabledNeeds.Clear();
            ImmuneHediffs.Clear();
            PreventHediffs.Clear();
            ProtectedBodyParts.Clear();
            Abilities.Clear();

            BiostatCpx = 0;
            BiostatMet = 10;
            BiostatArc = 0;
            MoodEffectEnabled = true;
            MoodEffectValue = 1000f;

            definitionsDiscovered = false;
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            SelectedRaceDefNames ??= new List<string>();
            SelectedXenotypeDefNames ??= new List<string>();
            if (string.IsNullOrWhiteSpace(StartingPawnDefaultXenotypeDefName))
                StartingPawnDefaultXenotypeDefName = "LillyCustomXenotype";
            StartingPawnRaceRules ??= new List<StartingPawnXenotypeRaceRule>();
            StartingPawnRaceRules.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.RaceDefName));
            var seenStartingPawnRaces = new HashSet<string>(StringComparer.Ordinal);
            StartingPawnRaceRules.RemoveAll(x => !seenStartingPawnRaces.Add(x.RaceDefName));
            if (!customXenotypeGenesInitialized)
            {
                CustomXenotypeGeneDefNames = new List<string> { "LillyCustomGene" };
                customXenotypeGenesInitialized = true;
            }
            CustomXenotypeGeneDefNames ??= new List<string>();
            FixedPawnGeneSettings ??= new List<FixedPawnGeneSetting>();
            StatOffsets ??= new List<GeneValueSetting>();
            StatFactors ??= new List<GeneValueSetting>();
            Aptitudes ??= new List<GeneValueSetting>();
            CapacityOffsets ??= new List<GeneValueSetting>();
            DamageFactors ??= new List<GeneValueSetting>();
            NumericGeneFields ??= new List<GeneValueSetting>();
            BooleanGeneFields ??= new List<GeneBoolFieldSetting>();
            EnabledNeeds ??= new List<GeneToggleSetting>();
            DisabledNeeds ??= new List<GeneToggleSetting>();
            ImmuneHediffs ??= new List<GeneToggleSetting>();
            PreventHediffs ??= new List<GeneToggleSetting>();
            ProtectedBodyParts ??= new List<GeneToggleSetting>();
            Abilities ??= new List<GeneToggleSetting>();

            // Migrate previously configured biostat entries from the generic numeric list.
            MigrateDedicatedBiostatFields();

            // Mod constructors can run before DefDatabase has finished loading.
            // Keep discovery pending until core definitions are available.
            if (definitionsDiscovered || DefDatabase<StatDef>.AllDefsListForReading.NullOrEmpty())
                return;

            EnsureValues(StatOffsets, DefDatabase<StatDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureValues(StatFactors, DefDatabase<StatDef>.AllDefsListForReading.Select(x => x.defName), 1f);
            EnsureValues(Aptitudes, DefDatabase<SkillDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureValues(CapacityOffsets, DefDatabase<PawnCapacityDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureValues(DamageFactors, DefDatabase<DamageDef>.AllDefsListForReading.Select(x => x.defName), 1f);

            foreach (FieldInfo field in typeof(GeneDef).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.DeclaringType == typeof(GeneDef)
                    && (field.FieldType == typeof(float) || field.FieldType == typeof(int))
                    && !IsDedicatedBiostatField(field.Name))
                {
                    if (!NumericGeneFields.Any(x => x != null && x.Key == field.Name))
                        NumericGeneFields.Add(new GeneValueSetting(field.Name));
                }
                else if (field.DeclaringType == typeof(GeneDef) && field.FieldType == typeof(bool))
                {
                    if (!BooleanGeneFields.Any(x => x != null && x.FieldName == field.Name))
                        BooleanGeneFields.Add(new GeneBoolFieldSetting(field.Name));
                }
            }

            EnsureToggles(EnabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureToggles(DisabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureToggles(ImmuneHediffs, DefDatabase<HediffDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureToggles(PreventHediffs, DefDatabase<HediffDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureToggles(ProtectedBodyParts, DefDatabase<BodyPartDef>.AllDefsListForReading.Select(x => x.defName));
            EnsureToggles(Abilities, DefDatabase<AbilityDef>.AllDefsListForReading.Select(x => x.defName));
            definitionsDiscovered = true;
        }

        private void MigrateDedicatedBiostatFields()
        {
            MigrateLegacyBiostatValue("biostatCpx", ref BiostatCpx);
            MigrateLegacyBiostatValue("biostatMet", ref BiostatMet);
            MigrateLegacyBiostatValue("biostatArc", ref BiostatArc);
            NumericGeneFields.RemoveAll(x => x != null && IsDedicatedBiostatField(x.Key));
        }

        private void MigrateLegacyBiostatValue(string fieldName, ref int target)
        {
            GeneValueSetting legacy = NumericGeneFields.FirstOrDefault(x =>
                x != null && x.Enabled && string.Equals(x.Key, fieldName, StringComparison.Ordinal));
            if (legacy != null)
                target = Convert.ToInt32(Math.Round(legacy.Value));
        }

        private static bool IsDedicatedBiostatField(string fieldName)
        {
            return string.Equals(fieldName, "biostatCpx", StringComparison.Ordinal)
                || string.Equals(fieldName, "biostatMet", StringComparison.Ordinal)
                || string.Equals(fieldName, "biostatArc", StringComparison.Ordinal);
        }

        private static void EnsureValues(List<GeneValueSetting> list, IEnumerable<string> keys, float defaultValue = 0f)
        {
            var existing = new HashSet<string>(list.Where(x => x != null).Select(x => x.Key), StringComparer.Ordinal);
            foreach (string key in keys)
                if (!string.IsNullOrEmpty(key) && existing.Add(key))
                    list.Add(new GeneValueSetting(key, defaultValue));
        }

        private static void EnsureToggles(List<GeneToggleSetting> list, IEnumerable<string> keys)
        {
            var existing = new HashSet<string>(list.Where(x => x != null).Select(x => x.DefName), StringComparer.Ordinal);
            foreach (string key in keys)
                if (!string.IsNullOrEmpty(key) && existing.Add(key))
                    list.Add(new GeneToggleSetting(key));
        }
    }
}
