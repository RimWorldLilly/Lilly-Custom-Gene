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
