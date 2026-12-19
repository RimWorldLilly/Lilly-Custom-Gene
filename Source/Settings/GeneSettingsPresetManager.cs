using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Verse;

namespace Lilly.CustomGene.Settings
{
    /// <summary>
    /// Saves and loads complete CustomGeneSettings snapshots as user-managed XML presets.
    /// Presets live outside the mod folder so they survive mod updates.
    /// </summary>
    public static class GeneSettingsPresetManager
    {
        private const int CurrentPresetVersion = 1;
        private const string RootNodeName = "LillyCustomGenePreset";
        private const string CategoryRootNodeName = "LillyCustomGeneEffectCategoryPreset";

        private static readonly string[] CategoryFolderNames =
        {
            "StatOffsets", "StatFactors", "Aptitudes", "CapacityOffsets", "DamageFactors",
            "NumericGeneFields", "BooleanGeneFields", "EnabledNeeds", "DisabledNeeds",
            "ImmuneHediffs", "PreventHediffs", "Abilities", "ProtectedBodyParts", "MoodEffect"
        };

        private sealed class CategoryPreset : IExposable
        {
            public int Category = -1;
            public List<GeneValueSetting> Values = new List<GeneValueSetting>();
            public List<GeneBoolFieldSetting> BooleanFields = new List<GeneBoolFieldSetting>();
            public List<GeneToggleSetting> Toggles = new List<GeneToggleSetting>();
            public bool MoodEffectEnabled;
            public float MoodEffectValue = 1000f;
            public int BiostatCpx;
            public int BiostatMet = 10;
            public int BiostatArc;

            public void ExposeData()
            {
                Scribe_Values.Look(ref Category, "category", -1);
                Scribe_Collections.Look(ref Values, "values", LookMode.Deep);
                Scribe_Collections.Look(ref BooleanFields, "booleanFields", LookMode.Deep);
                Scribe_Collections.Look(ref Toggles, "toggles", LookMode.Deep);
                Scribe_Values.Look(ref MoodEffectEnabled, "moodEffectEnabled", true);
                Scribe_Values.Look(ref MoodEffectValue, "moodEffectValue", 1000f);
                Scribe_Values.Look(ref BiostatCpx, "biostatCpx", 0);
                Scribe_Values.Look(ref BiostatMet, "biostatMet", 10);
                Scribe_Values.Look(ref BiostatArc, "biostatArc", 0);
            }
        }

        public static string PresetFolderPath =>
            Path.Combine(GenFilePaths.ConfigFolderPath, "Lilly Custom Gene", "Presets");

        public static List<string> GetPresetNames(out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(PresetFolderPath);
                return Directory.GetFiles(PresetFolderPath, "*.xml", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                error = "프리셋 폴더를 읽지 못했습니다: " + ex.Message;
                Log.Error("[Lilly Custom Gene] " + error);
                return new List<string>();
            }
        }

        public static bool TrySave(CustomGeneSettings current, string requestedName,
            out string savedName, out string error)
        {
            savedName = NormalizeName(requestedName);
            error = null;
            if (current == null)
            {
                error = "저장할 설정을 찾을 수 없습니다.";
                return false;
            }
            if (string.IsNullOrEmpty(savedName))
            {
                error = "프리셋 이름을 입력하세요. 파일 경로 문자는 사용할 수 없습니다.";
                return false;
            }

            bool savingStarted = false;
            try
            {
                Directory.CreateDirectory(PresetFolderPath);
                CustomGeneSettings snapshot = new CustomGeneSettings();
                snapshot.CopyFrom(current);

                string path = Path.Combine(PresetFolderPath, savedName + ".xml");
                Scribe.saver.InitSaving(path, RootNodeName);
                savingStarted = true;
                int version = CurrentPresetVersion;
                Scribe_Values.Look(ref version, "presetVersion", CurrentPresetVersion, true);
                snapshot.ExposeData();
                Scribe.saver.FinalizeSaving();
                savingStarted = false;
                return true;
            }
            catch (Exception ex)
            {
                if (savingStarted)
                    Scribe.saver.ForceStop();
                error = "프리셋 저장에 실패했습니다: " + ex.Message;
                Log.Error("[Lilly Custom Gene] " + error + "\n" + ex);
                return false;
            }
        }

        public static bool TryLoad(string requestedName, CustomGeneSettings target, out string error)
        {
            error = null;
            string safeName = NormalizeName(requestedName);
            if (string.IsNullOrEmpty(safeName) || target == null)
            {
                error = "프리셋 이름 또는 대상 설정이 올바르지 않습니다.";
                return false;
            }

            string path = Path.Combine(PresetFolderPath, safeName + ".xml");
            if (!File.Exists(path))
            {
                error = "프리셋 파일을 찾을 수 없습니다: " + safeName;
                return false;
            }

            bool loadingStarted = false;
            try
            {
                CustomGeneSettings snapshot = new CustomGeneSettings();
                Scribe.loader.InitLoading(path);
                loadingStarted = true;
                int version = 0;
                Scribe_Values.Look(ref version, "presetVersion", 0);
                snapshot.ExposeData();
                Scribe.loader.FinalizeLoading();
                loadingStarted = false;

                if (version != CurrentPresetVersion)
                    throw new InvalidDataException("지원하지 않는 프리셋 버전입니다: " + version);

                snapshot.EnsureDefaults();
                target.CopyFrom(snapshot);
                return true;
            }
            catch (Exception ex)
            {
                if (loadingStarted)
                    Scribe.loader.ForceStop();
                error = "프리셋 불러오기에 실패했습니다: " + ex.Message;
                Log.Error("[Lilly Custom Gene] " + error + "\n" + ex);
                return false;
            }
        }

        public static List<string> GetCategoryPresetNames(int category, out string error)
        {
            error = null;
            if (!IsValidCategory(category))
            {
                error = "올바르지 않은 설정 카테고리입니다.";
                return new List<string>();
            }

            try
            {
                string folder = GetCategoryPresetFolderPath(category);
                Directory.CreateDirectory(folder);
                return Directory.GetFiles(folder, "*.xml", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                error = "서브창 프리셋 폴더를 읽지 못했습니다: " + ex.Message;
                Log.Error("[Lilly Custom Gene] " + error);
                return new List<string>();
            }
        }

        public static bool TrySaveCategory(int category, CustomGeneSettings current, string requestedName,
            out string savedName, out string error)
        {
            savedName = NormalizeName(requestedName);
            error = null;
            if (!IsValidCategory(category) || current == null)
            {
                error = "저장할 설정 카테고리를 찾을 수 없습니다.";
                return false;
            }
            if (string.IsNullOrEmpty(savedName))
            {
                error = "프리셋 이름을 입력하세요. 파일 경로 문자는 사용할 수 없습니다.";
                return false;
            }

            bool savingStarted = false;
            try
            {
                current.EnsureDefaults();
                Directory.CreateDirectory(GetCategoryPresetFolderPath(category));
                CategoryPreset snapshot = CaptureCategory(category, current);
                string path = Path.Combine(GetCategoryPresetFolderPath(category), savedName + ".xml");
                Scribe.saver.InitSaving(path, CategoryRootNodeName);
                savingStarted = true;
                int version = CurrentPresetVersion;
                Scribe_Values.Look(ref version, "presetVersion", CurrentPresetVersion, true);
                snapshot.ExposeData();
                Scribe.saver.FinalizeSaving();
                savingStarted = false;
                return true;
            }
            catch (Exception ex)
            {
                if (savingStarted)
                    Scribe.saver.ForceStop();
                error = "서브창 프리셋 저장에 실패했습니다: " + ex.Message;
                Log.Error("[Lilly Custom Gene] " + error + "\n" + ex);
                return false;
            }
        }

        public static bool TryLoadCategory(int category, string requestedName, CustomGeneSettings target, out string error)
        {
            error = null;
            string safeName = NormalizeName(requestedName);
            if (!IsValidCategory(category) || string.IsNullOrEmpty(safeName) || target == null)
            {
                error = "프리셋 이름 또는 대상 카테고리가 올바르지 않습니다.";
                return false;
            }

            string path = Path.Combine(GetCategoryPresetFolderPath(category), safeName + ".xml");
            if (!File.Exists(path))
            {
                error = "서브창 프리셋 파일을 찾을 수 없습니다: " + safeName;
                return false;
            }

            bool loadingStarted = false;
            try
            {
                CategoryPreset snapshot = new CategoryPreset();
                Scribe.loader.InitLoading(path);
                loadingStarted = true;
                int version = 0;
                Scribe_Values.Look(ref version, "presetVersion", 0);
                snapshot.ExposeData();
                Scribe.loader.FinalizeLoading();
                loadingStarted = false;

                if (version != CurrentPresetVersion)
                    throw new InvalidDataException("지원하지 않는 프리셋 버전입니다: " + version);
                if (snapshot.Category != category)
                    throw new InvalidDataException("이 프리셋은 다른 설정 서브창에서 저장되었습니다.");

                target.EnsureDefaults();
                ApplyCategory(category, snapshot, target);
                target.EnsureDefaults();
                return true;
            }
            catch (Exception ex)
            {
                if (loadingStarted)
                    Scribe.loader.ForceStop();
                error = "서브창 프리셋 불러오기에 실패했습니다: " + ex.Message;
                Log.Error("[Lilly Custom Gene] " + error + "\n" + ex);
                return false;
            }
        }

        private static CategoryPreset CaptureCategory(int category, CustomGeneSettings settings)
        {
            CategoryPreset preset = new CategoryPreset { Category = category };
            switch (category)
            {
                case 0: preset.Values = CloneValues(settings.StatOffsets); break;
                case 1: preset.Values = CloneValues(settings.StatFactors); break;
                case 2: preset.Values = CloneValues(settings.Aptitudes); break;
                case 3: preset.Values = CloneValues(settings.CapacityOffsets); break;
                case 4: preset.Values = CloneValues(settings.DamageFactors); break;
                case 5: preset.Values = CloneValues(settings.NumericGeneFields); break;
                case 6:
                    preset.BooleanFields = settings.BooleanGeneFields?.Where(x => x != null)
                        .Select(x => new GeneBoolFieldSetting(x.FieldName)
                            { UseOverride = x.UseOverride, Value = x.Value }).ToList()
                        ?? new List<GeneBoolFieldSetting>();
                    break;
                case 7: preset.Toggles = CloneToggles(settings.EnabledNeeds); break;
                case 8: preset.Toggles = CloneToggles(settings.DisabledNeeds); break;
                case 9: preset.Toggles = CloneToggles(settings.ImmuneHediffs); break;
                case 10: preset.Toggles = CloneToggles(settings.PreventHediffs); break;
                case 11: preset.Toggles = CloneToggles(settings.Abilities); break;
                case 12: preset.Toggles = CloneToggles(settings.ProtectedBodyParts); break;
                case 13:
                    preset.MoodEffectEnabled = settings.MoodEffectEnabled;
                    preset.MoodEffectValue = settings.MoodEffectValue;
                    preset.BiostatCpx = settings.BiostatCpx;
                    preset.BiostatMet = settings.BiostatMet;
                    preset.BiostatArc = settings.BiostatArc;
                    break;
            }
            return preset;
        }

        private static void ApplyCategory(int category, CategoryPreset preset, CustomGeneSettings target)
        {
            switch (category)
            {
                case 0: ApplyValues(target.StatOffsets, preset.Values); break;
                case 1: ApplyValues(target.StatFactors, preset.Values); break;
                case 2: ApplyValues(target.Aptitudes, preset.Values); break;
                case 3: ApplyValues(target.CapacityOffsets, preset.Values); break;
                case 4: ApplyValues(target.DamageFactors, preset.Values); break;
                case 5: ApplyValues(target.NumericGeneFields, preset.Values); break;
                case 6: ApplyBooleanFields(target.BooleanGeneFields, preset.BooleanFields); break;
                case 7: ApplyToggles(target.EnabledNeeds, preset.Toggles); break;
                case 8: ApplyToggles(target.DisabledNeeds, preset.Toggles); break;
                case 9: ApplyToggles(target.ImmuneHediffs, preset.Toggles); break;
                case 10: ApplyToggles(target.PreventHediffs, preset.Toggles); break;
                case 11: ApplyToggles(target.Abilities, preset.Toggles); break;
                case 12: ApplyToggles(target.ProtectedBodyParts, preset.Toggles); break;
                case 13:
                    target.MoodEffectEnabled = preset.MoodEffectEnabled;
                    target.MoodEffectValue = preset.MoodEffectValue;
                    target.BiostatCpx = preset.BiostatCpx;
                    target.BiostatMet = preset.BiostatMet;
                    target.BiostatArc = preset.BiostatArc;
                    break;
            }
        }

        private static void ApplyValues(List<GeneValueSetting> target, List<GeneValueSetting> source)
        {
            target ??= new List<GeneValueSetting>();
            var lookup = (source ?? new List<GeneValueSetting>()).Where(x => x != null && !string.IsNullOrEmpty(x.Key))
                .GroupBy(x => x.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
            var existing = new HashSet<string>(target.Where(x => x != null).Select(x => x.Key), StringComparer.Ordinal);
            foreach (GeneValueSetting item in target)
            {
                if (item != null && lookup.TryGetValue(item.Key, out GeneValueSetting saved))
                {
                    item.Enabled = saved.Enabled;
                    item.Value = saved.Value;
                }
            }
            foreach (GeneValueSetting saved in lookup.Values)
            {
                if (existing.Add(saved.Key))
                    target.Add(new GeneValueSetting(saved.Key, saved.Value) { Enabled = saved.Enabled });
            }
        }

        private static void ApplyToggles(List<GeneToggleSetting> target, List<GeneToggleSetting> source)
        {
            var lookup = (source ?? new List<GeneToggleSetting>()).Where(x => x != null && !string.IsNullOrEmpty(x.DefName))
                .GroupBy(x => x.DefName, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
            var existing = new HashSet<string>(target.Where(x => x != null).Select(x => x.DefName), StringComparer.Ordinal);
            foreach (GeneToggleSetting item in target)
            {
                if (item != null && lookup.TryGetValue(item.DefName, out GeneToggleSetting saved))
                    item.Enabled = saved.Enabled;
            }
            foreach (GeneToggleSetting saved in lookup.Values)
            {
                if (existing.Add(saved.DefName))
                    target.Add(new GeneToggleSetting(saved.DefName) { Enabled = saved.Enabled });
            }
        }

        private static void ApplyBooleanFields(List<GeneBoolFieldSetting> target, List<GeneBoolFieldSetting> source)
        {
            var lookup = (source ?? new List<GeneBoolFieldSetting>()).Where(x => x != null && !string.IsNullOrEmpty(x.FieldName))
                .GroupBy(x => x.FieldName, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
            var existing = new HashSet<string>(target.Where(x => x != null).Select(x => x.FieldName), StringComparer.Ordinal);
            foreach (GeneBoolFieldSetting item in target)
            {
                if (item != null && lookup.TryGetValue(item.FieldName, out GeneBoolFieldSetting saved))
                {
                    item.UseOverride = saved.UseOverride;
                    item.Value = saved.Value;
                }
            }
            foreach (GeneBoolFieldSetting saved in lookup.Values)
            {
                if (existing.Add(saved.FieldName))
                    target.Add(new GeneBoolFieldSetting(saved.FieldName)
                        { UseOverride = saved.UseOverride, Value = saved.Value });
            }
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

        private static bool IsValidCategory(int category)
        {
            return category >= 0 && category < CategoryFolderNames.Length;
        }

        private static string GetCategoryPresetFolderPath(int category)
        {
            return Path.Combine(PresetFolderPath, "Subwindows", CategoryFolderNames[category]);
        }
        private static string NormalizeName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            string name = value.Trim();
            if (name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);

            char[] invalid = Path.GetInvalidFileNameChars()
                .Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' })
                .Distinct()
                .ToArray();
            name = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray())
                .Trim()
                .TrimEnd('.', ' ');

            if (string.IsNullOrWhiteSpace(name) || name == "." || name == "..")
                return null;
            if (name.Length > 64)
                name = name.Substring(0, 64).TrimEnd('.', ' ');

            return name.Length == 0 || Path.GetFileName(name) != name ? null : name;
        }
    }
}
