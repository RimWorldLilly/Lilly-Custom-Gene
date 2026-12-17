using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Lilly.CustomGene.Settings;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    /// <summary>
    /// Draws the gene effect editor inline inside the mod settings page.
    /// It is deliberately not a Window: category content is part of the main options scroll area.
    /// </summary>
    public sealed class GeneEffectSettingsUI
    {
        private const float HeaderHeight = 28f;
        private const float HeaderSpacing = 4f;
        private const float ExpandedHeight = 252f;
        private const float ColumnGap = 12f;

        private readonly LillyCustomGeneMod mod;
        private Vector2 scrollPosition;
        private string searchText = "";
        private string previousSearchText = "";
        private int expandedCategory = 0;
        private bool settingsChanged;

        private readonly Dictionary<string, string> numericBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly string[] Categories =
        {
            "스탯 가산", "스탯 배율", "기술 적성", "신체 능력", "피해 유형별 배율",
            "GeneDef 숫자 필드", "GeneDef Boolean 필드", "욕구 활성화", "욕구 비활성화",
            "질병·부상 면역", "상태 발생 차단", "능력 부여", "기본 기분 효과"
        };

        public GeneEffectSettingsUI(LillyCustomGeneMod mod)
        {
            this.mod = mod;
        }

        public float GetHeight()
        {
            return 82f + Categories.Length * (HeaderHeight + HeaderSpacing)
                + (expandedCategory >= 0 ? ExpandedHeight + 8f : 0f);
        }

        /// <returns>True when a setting value changed and needs to be saved/applied.</returns>
        public bool Draw(Rect rect)
        {
            mod.Settings.EnsureDefaults();
            settingsChanged = false;

            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 24f), "커스텀 유전자 효과");
            float y = rect.y + 26f;

            Rect searchRect = new Rect(rect.x, y, Mathf.Max(80f, rect.width - 60f), 26f);
            string newSearch = Widgets.TextField(searchRect, searchText);
            if (!string.Equals(newSearch, searchText, StringComparison.Ordinal))
            {
                searchText = newSearch;
                scrollPosition = Vector2.zero;
            }

            if (Widgets.ButtonText(new Rect(rect.xMax - 54f, y, 54f, 26f), "지우기"))
            {
                searchText = "";
                scrollPosition = Vector2.zero;
            }
            TooltipHandler.TipRegion(searchRect, "표시 이름, DefName, 모드 이름 또는 GeneDef 필드명 검색");

            if (!string.Equals(previousSearchText, searchText, StringComparison.Ordinal))
            {
                previousSearchText = searchText;
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    int firstMatch = FindFirstCategoryWithMatches();
                    if (firstMatch >= 0 && firstMatch != expandedCategory)
                    {
                        expandedCategory = firstMatch;
                        scrollPosition = Vector2.zero;
                    }
                }
            }

            y += 30f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 22f),
                "체크한 항목만 적용됩니다. 각 카테고리를 눌러 펼치거나 접을 수 있습니다.");
            y += 26f;

            for (int i = 0; i < Categories.Length; i++)
            {
                int selectedCount = GetSelectedCount(i);
                string marker = expandedCategory == i ? "▼ " : "▶ ";
                string buttonLabel = marker + Categories[i] + "    (선택 " + selectedCount + "개)";
                if (Widgets.ButtonText(new Rect(rect.x, y, rect.width, HeaderHeight), buttonLabel))
                {
                    expandedCategory = expandedCategory == i ? -1 : i;
                    scrollPosition = Vector2.zero;
                }

                y += HeaderHeight + HeaderSpacing;
                if (expandedCategory == i)
                {
                    Rect bodyRect = new Rect(rect.x + 6f, y, Mathf.Max(0f, rect.width - 12f), ExpandedHeight);
                    DrawCategoryBody(bodyRect, i);
                    y += ExpandedHeight + 8f;
                }
            }

            return settingsChanged;
        }

        private void DrawCategoryBody(Rect rect, int category)
        {
            switch (category)
            {
                case 0:
                    DrawValueList(rect, mod.Settings.StatOffsets, DefDatabase<StatDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 1:
                    DrawValueList(rect, mod.Settings.StatFactors, DefDatabase<StatDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 2:
                    DrawValueList(rect, mod.Settings.Aptitudes, DefDatabase<SkillDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 3:
                    DrawValueList(rect, mod.Settings.CapacityOffsets, DefDatabase<PawnCapacityDef>.AllDefsListForReading,
                        x => x.defName, x => x.GetLabelFor().ToString(), category);
                    break;
                case 4:
                    DrawValueList(rect, mod.Settings.DamageFactors, DefDatabase<DamageDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 5:
                    DrawNumericFields(rect);
                    break;
                case 6:
                    DrawBooleanFields(rect);
                    break;
                case 7:
                    DrawToggleList(rect, mod.Settings.EnabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString());
                    break;
                case 8:
                    DrawToggleList(rect, mod.Settings.DisabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString());
                    break;
                case 9:
                    DrawToggleList(rect, mod.Settings.ImmuneHediffs, DefDatabase<HediffDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString());
                    break;
                case 10:
                    DrawToggleList(rect, mod.Settings.PreventHediffs, DefDatabase<HediffDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString());
                    break;
                case 11:
                    DrawToggleList(rect, mod.Settings.Abilities, DefDatabase<AbilityDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString());
                    break;
                case 12:
                    DrawMoodEffectSettings(rect);
                    break;
            }
        }

        private int FindFirstCategoryWithMatches()
        {
            for (int i = 0; i < Categories.Length; i++)
                if (GetVisibleCount(i) > 0)
                    return i;
            return -1;
        }

        private int GetVisibleCount(int category)
        {
            switch (category)
            {
                case 0: return CountValueList(mod.Settings.StatOffsets, DefDatabase<StatDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 1: return CountValueList(mod.Settings.StatFactors, DefDatabase<StatDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 2: return CountValueList(mod.Settings.Aptitudes, DefDatabase<SkillDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 3: return CountValueList(mod.Settings.CapacityOffsets, DefDatabase<PawnCapacityDef>.AllDefsListForReading, x => x.defName, x => x.GetLabelFor().ToString());
                case 4: return CountValueList(mod.Settings.DamageFactors, DefDatabase<DamageDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 5: return mod.Settings.NumericGeneFields.Count(x => x != null && IsVisible(x.Key, x.Key, null));
                case 6: return mod.Settings.BooleanGeneFields.Count(x => x != null && IsVisible(x.FieldName, x.FieldName, null));
                case 7: return CountToggleList(mod.Settings.EnabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 8: return CountToggleList(mod.Settings.DisabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 9: return CountToggleList(mod.Settings.ImmuneHediffs, DefDatabase<HediffDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 10: return CountToggleList(mod.Settings.PreventHediffs, DefDatabase<HediffDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 11: return CountToggleList(mod.Settings.Abilities, DefDatabase<AbilityDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString());
                case 12:
                    return IsVisible("기본 기분 효과", "MoodOffsetVeryHappyLillyCustomGene",
                        "Lilly Custom Gene", "유전자를 가진 폰에게 지속적으로 적용되는 기분 효과") ? 1 : 0;
                default: return 0;
            }
        }

        private int GetSelectedCount(int category)
        {
            switch (category)
            {
                case 0: return CountEnabled(mod.Settings.StatOffsets);
                case 1: return CountEnabled(mod.Settings.StatFactors);
                case 2: return CountEnabled(mod.Settings.Aptitudes);
                case 3: return CountEnabled(mod.Settings.CapacityOffsets);
                case 4: return CountEnabled(mod.Settings.DamageFactors);
                case 5: return CountEnabled(mod.Settings.NumericGeneFields);
                case 6: return mod.Settings.BooleanGeneFields.Count(x => x != null && x.UseOverride);
                case 7: return CountToggleEnabled(mod.Settings.EnabledNeeds);
                case 8: return CountToggleEnabled(mod.Settings.DisabledNeeds);
                case 9: return CountToggleEnabled(mod.Settings.ImmuneHediffs);
                case 10: return CountToggleEnabled(mod.Settings.PreventHediffs);
                case 11: return CountToggleEnabled(mod.Settings.Abilities);
                case 12: return mod.Settings.MoodEffectEnabled ? 1 : 0;
                default: return 0;
            }
        }

        private static int CountEnabled(List<GeneValueSetting> settings)
        {
            return settings.Count(x => x != null && x.Enabled);
        }

        private static int CountToggleEnabled(List<GeneToggleSetting> settings)
        {
            return settings.Count(x => x != null && x.Enabled);
        }

        private int CountValueList<TDef>(List<GeneValueSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            return settings.Count(x => x != null && lookup.TryGetValue(x.Key, out TDef def)
                && IsVisible(label(def), x.Key, def.modContentPack?.Name, def.description));
        }

        private int CountToggleList<TDef>(List<GeneToggleSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            return settings.Count(x => x != null && lookup.TryGetValue(x.DefName, out TDef def)
                && IsVisible(label(def), x.DefName, def.modContentPack?.Name, def.description));
        }

        private void DrawValueList<TDef>(Rect rect, List<GeneValueSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label, int category) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            var groups = settings
                .Where(x => x != null && lookup.TryGetValue(x.Key, out TDef def)
                    && IsVisible(label(def), x.Key, def.modContentPack?.Name, def.description))
                .Select(x => new { Setting = x, Def = lookup[x.Key] })
                .GroupBy(x => x.Def.modContentPack?.Name ?? "Core")
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int visibleCount = groups.Sum(g => g.Count());
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f),
                "로드된 Def " + defs.Count + "개  |  검색 결과 " + visibleCount + "개  |  선택 " + CountEnabled(settings) + "개");

            const float headerHeight = 24f;
            const float rowHeight = 30f;
            const float groupGap = 7f;
            float contentHeight = groups.Sum(g => headerHeight + g.Count() * rowHeight + groupGap);

            Rect scrollRect = new Rect(rect.x, rect.y + 22f, rect.width, rect.height - 22f);
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float y = 0f;
            float valueWidth = Mathf.Min(100f, viewRect.width * 0.24f);
            foreach (var group in groups)
            {
                DrawModGroupHeader(new Rect(0f, y, viewRect.width, headerHeight), group.Key, group.Count());
                y += headerHeight;
                foreach (var item in group)
                {
                    GeneValueSetting entry = item.Setting;
                    TDef def = item.Def;
                    Rect row = new Rect(0f, y, viewRect.width, 26f);

                    bool enabled = entry.Enabled;
                    Rect checkRect = new Rect(row.x, row.y, Mathf.Max(24f, row.width - valueWidth - 8f), row.height);
                    Widgets.CheckboxLabeled(checkRect, label(def) + " [" + entry.Key + "]", ref enabled);
                    if (enabled != entry.Enabled)
                    {
                        entry.Enabled = enabled;
                        settingsChanged = true;
                    }

                    Rect valueRect = new Rect(row.xMax - valueWidth, row.y, valueWidth, 24f);
                    string bufferKey = category + ":" + entry.Key;
                    if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                        buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);
                    GUI.SetNextControlName("LillyCustomGene_Value_" + category + "_" + entry.Key);
                    string next = Widgets.TextField(valueRect, buffer);
                    numericBuffers[bufferKey] = next;
                    if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                        && !float.IsNaN(parsed) && !float.IsInfinity(parsed)
                        && Math.Abs(parsed - entry.Value) > 0.000001f)
                    {
                        entry.Value = parsed;
                        settingsChanged = true;
                    }

                    TooltipHandler.TipRegion(row, "DefName: " + entry.Key + "\n모드: "
                        + (def.modContentPack?.Name ?? "Core") + "\nPackageId: "
                        + (def.modContentPack?.PackageId ?? "Ludeon.Core")
                        + (string.IsNullOrWhiteSpace(def.description) ? "" : "\n\n" + def.description));
                    y += rowHeight;
                }
                y += groupGap;
            }
            Widgets.EndScrollView();
        }

        private static void DrawModGroupHeader(Rect rect, string modName, int count)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.035f, 0.19f, 0.20f, 0.96f));
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 3f, rect.height), new Color(0.20f, 0.82f, 0.82f, 1f));
            GUI.color = new Color(0.72f, 0.94f, 0.94f, 1f);
            Widgets.Label(new Rect(rect.x + 10f, rect.y + 2f, rect.width - 16f, rect.height - 4f),
                modName + "  (" + count + ")");
            GUI.color = Color.white;
        }

        private void DrawMoodEffectSettings(Rect rect)
        {
            CustomGeneSettings settings = mod.Settings;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 36f),
                "LillyCustomGene을 가진 폰에게 지속적으로 적용되는 유전자 기분 효과입니다.");

            float y = rect.y + 42f;
            bool enabled = settings.MoodEffectEnabled;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, rect.width, 26f),
                "기본 기분 효과 사용", ref enabled);
            if (enabled != settings.MoodEffectEnabled)
            {
                settings.MoodEffectEnabled = enabled;
                settingsChanged = true;
            }

            y += 36f;
            const float valueWidth = 120f;
            Widgets.Label(new Rect(rect.x, y, Mathf.Max(80f, rect.width - valueWidth - 12f), 26f),
                "기분 효과 수치");
            Rect valueRect = new Rect(rect.xMax - valueWidth, y, valueWidth, 26f);
            const string bufferKey = "mood-effect-value";
            if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                buffer = settings.MoodEffectValue.ToString("0.###", CultureInfo.InvariantCulture);
            GUI.SetNextControlName("LillyCustomGene_MoodEffectValue");
            string next = Widgets.TextField(valueRect, buffer);
            numericBuffers[bufferKey] = next;
            if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && !float.IsNaN(parsed) && !float.IsInfinity(parsed)
                && Math.Abs(parsed - settings.MoodEffectValue) > 0.000001f)
            {
                settings.MoodEffectValue = parsed;
                settingsChanged = true;
            }

            y += 34f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 42f),
                "게임의 기본 기분 효과 단위입니다. +100은 기분 계산상 +1.0에 해당합니다. 음수도 설정할 수 있습니다.");
            TooltipHandler.TipRegion(valueRect,
                "ThoughtDef baseMoodEffect에 적용되는 값입니다. 1000은 매우 큰 보너스로, 기분이 사실상 최대로 제한될 수 있습니다.");
        }

        private void DrawNumericFields(Rect rect)
        {
            List<GeneValueSetting> visible = mod.Settings.NumericGeneFields
                .Where(x => x != null && IsVisible(x.Key, x.Key, null))
                .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f),
                "GeneDef 숫자 필드 " + visible.Count + "개");

            Rect scrollRect = new Rect(rect.x, rect.y + 22f, rect.width, rect.height - 22f);
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            const float rowHeight = 30f;
            Rect viewRect = new Rect(0f, 0f, contentWidth,
                Mathf.Max(scrollRect.height, visible.Count * rowHeight));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float valueWidth = Mathf.Min(100f, viewRect.width * 0.24f);
            for (int i = 0; i < visible.Count; i++)
            {
                GeneValueSetting entry = visible[i];
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 26f);

                bool enabled = entry.Enabled;
                Widgets.CheckboxLabeled(new Rect(row.x, row.y,
                    Mathf.Max(24f, row.width - valueWidth - 8f), row.height),
                    entry.Key + " [" + FieldTypeName(entry.Key) + "]", ref enabled);
                if (enabled != entry.Enabled)
                {
                    entry.Enabled = enabled;
                    settingsChanged = true;
                }

                Rect valueRect = new Rect(row.xMax - valueWidth, row.y, valueWidth, 24f);
                string bufferKey = "gene:" + entry.Key;
                if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                    buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);
                GUI.SetNextControlName("LillyCustomGene_GeneField_" + entry.Key);
                string next = Widgets.TextField(valueRect, buffer);
                numericBuffers[bufferKey] = next;
                if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    && !float.IsNaN(value) && !float.IsInfinity(value)
                    && Math.Abs(value - entry.Value) > 0.000001f)
                {
                    entry.Value = value;
                    settingsChanged = true;
                }
            }
            Widgets.EndScrollView();
        }

        private void DrawBooleanFields(Rect rect)
        {
            List<GeneBoolFieldSetting> visible = mod.Settings.BooleanGeneFields
                .Where(x => x != null && IsVisible(x.FieldName, x.FieldName, null))
                .OrderBy(x => x.FieldName, StringComparer.OrdinalIgnoreCase).ToList();
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f),
                "GeneDef Boolean 필드 " + visible.Count + "개");

            Rect scrollRect = new Rect(rect.x, rect.y + 22f, rect.width, rect.height - 22f);
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            const float rowHeight = 30f;
            Rect viewRect = new Rect(0f, 0f, contentWidth,
                Mathf.Max(scrollRect.height, visible.Count * rowHeight));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float valueWidth = Mathf.Min(82f, viewRect.width * 0.22f);
            for (int i = 0; i < visible.Count; i++)
            {
                GeneBoolFieldSetting entry = visible[i];
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 26f);

                bool use = entry.UseOverride;
                Widgets.CheckboxLabeled(new Rect(row.x, row.y,
                    Mathf.Max(24f, row.width - valueWidth - 8f), row.height),
                    entry.FieldName + " 사용", ref use);
                if (use != entry.UseOverride)
                {
                    entry.UseOverride = use;
                    settingsChanged = true;
                }

                bool value = entry.Value;
                Rect valueRect = new Rect(row.xMax - valueWidth, row.y, valueWidth, row.height);
                Widgets.CheckboxLabeled(valueRect, value ? "True" : "False", ref value);
                if (value != entry.Value)
                {
                    entry.Value = value;
                    settingsChanged = true;
                }
            }
            Widgets.EndScrollView();
        }

        private void DrawToggleList<TDef>(Rect rect, List<GeneToggleSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            var groups = settings
                .Where(x => x != null && lookup.TryGetValue(x.DefName, out TDef def)
                    && IsVisible(label(def), x.DefName, def.modContentPack?.Name, def.description))
                .Select(x => new { Setting = x, Def = lookup[x.DefName] })
                .GroupBy(x => x.Def.modContentPack?.Name ?? "Core")
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int visibleCount = groups.Sum(g => g.Count());
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f),
                "검색 결과 " + visibleCount + "개  |  선택 " + CountToggleEnabled(settings) + "개");
            const float headerHeight = 24f;
            const float rowHeight = 28f;
            const float groupGap = 7f;
            float contentHeight = groups.Sum(g => headerHeight + g.Count() * rowHeight + groupGap);

            Rect scrollRect = new Rect(rect.x, rect.y + 22f, rect.width, rect.height - 22f);
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float y = 0f;
            foreach (var group in groups)
            {
                DrawModGroupHeader(new Rect(0f, y, viewRect.width, headerHeight), group.Key, group.Count());
                y += headerHeight;
                foreach (var item in group)
                {
                    GeneToggleSetting entry = item.Setting;
                    TDef def = item.Def;
                    Rect row = new Rect(0f, y, viewRect.width, 25f);

                    bool enabled = entry.Enabled;
                    Widgets.CheckboxLabeled(row, label(def) + " [" + entry.DefName + "]", ref enabled);
                    if (enabled != entry.Enabled)
                    {
                        entry.Enabled = enabled;
                        settingsChanged = true;
                    }

                    TooltipHandler.TipRegion(row, "DefName: " + entry.DefName + "\n모드: "
                        + (def.modContentPack?.Name ?? "Core")
                        + (string.IsNullOrWhiteSpace(def.description) ? "" : "\n\n" + def.description));
                    y += rowHeight;
                }
                y += groupGap;
            }
            Widgets.EndScrollView();
        }

        private static string FieldTypeName(string fieldName)
        {
            FieldInfo field = typeof(GeneDef).GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
            return field?.FieldType.Name ?? "unknown";
        }

        private bool IsVisible(string label, string defName, string modName, string description = null)
        {
            if (string.IsNullOrWhiteSpace(searchText))
                return true;

            return Contains(label, searchText)
                || Contains(defName, searchText)
                || Contains(modName, searchText)
                || Contains(description, searchText);
        }

        private static bool Contains(string source, string value)
        {
            return !string.IsNullOrEmpty(source)
                && source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
