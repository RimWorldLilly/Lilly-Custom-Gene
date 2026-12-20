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
    /// Draws the gene-effect settings inside a dedicated window.
    /// </summary>
    public sealed class GeneEffectSettingsUI
    {
        private readonly LillyCustomGeneMod mod;
        private readonly Dictionary<int, Vector2> entryScrollPositions = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, Vector2> modScrollPositions = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, HashSet<string>> selectedModsByCategory =
            new Dictionary<int, HashSet<string>>();
        private Vector2 categoryScrollPosition;
        private readonly Dictionary<int, int> selectionFilterByCategory = new Dictionary<int, int>();
        private readonly Dictionary<string, bool> expandedStatCategories =
            new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly Dictionary<int, string> categoryPresetNameBuffers =
            new Dictionary<int, string>();
        private string searchText = "";
        private string previousSearchText = "";
        private int expandedCategory = 0;
        private bool settingsChanged;

        private readonly Dictionary<string, string> numericBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private const int FilterAll = 0;
        private const int FilterSelected = 1;
        private const int FilterUnselected = 2;

        private sealed class ModGroupInfo
        {
            public string Name;
            public int Count;
            public int SelectedCount;
        }

        private sealed class StatValueEntry
        {
            public GeneValueSetting Setting;
            public StatDef Def;
        }

        private sealed class StatCategoryGroup
        {
            public string Key;
            public string Label;
            public int DisplayOrder;
            public List<StatValueEntry> Entries;
        }

        private static readonly string[] Categories =
        {
            "스탯 가산", "스탯 배율", "기술 적성", "신체 능력", "피해 유형별 배율",
            "GeneDef 숫자 필드", "GeneDef Boolean 필드", "욕구 활성화", "욕구 비활성화",
            "질병·부상 면역 부여", "상태 발생 차단", "능력 부여", "신체 부위 파괴 면역", "생체 통계 및 기분 효과"
        };

        public GeneEffectSettingsUI(LillyCustomGeneMod mod)
        {
            this.mod = mod;
        }

        /// <summary>
        /// Clears transient list browsing state after restoring default gene-effect settings.
        /// </summary>
        public void ResetViewState()
        {
            entryScrollPositions.Clear();
            modScrollPositions.Clear();
            selectedModsByCategory.Clear();
            categoryScrollPosition = Vector2.zero;
            selectionFilterByCategory.Clear();
            expandedStatCategories.Clear();
            categoryPresetNameBuffers.Clear();
            numericBuffers.Clear();
            searchText = "";
            previousSearchText = "";
            expandedCategory = 0;
        }

        /// <returns>True when a setting value changed and needs to be saved/applied.</returns>
        public bool Draw(Rect rect)
        {
            mod.Settings.EnsureDefaults();
            settingsChanged = false;

            Widgets.Label(new Rect(rect.x, rect.y, Mathf.Max(80f, rect.width - 224f), 24f), "커스텀 유전자 효과");
            Rect previewButtonRect = new Rect(rect.xMax - 218f, rect.y, 106f, 24f);
            if (Widgets.ButtonText(previewButtonRect, "통계 미리보기"))
                Find.WindowStack.Add(new GeneStatsPreviewWindow());
            TooltipHandler.TipRegion(previewButtonRect,
                "현재 맵이나 정착민을 사용하지 않고, 유전자·특성·배경·장비·부상을 제거한 기본 가상 인간형 폰으로 통계를 비교합니다.");

            if (Widgets.ButtonText(new Rect(rect.xMax - 106f, rect.y, 106f, 24f), "스탯 초기화"))
                mod.ConfirmEffectSettingsReset();
            float y = rect.y + 26f;

            Rect searchRect = new Rect(rect.x, y, Mathf.Max(80f, rect.width - 60f), 26f);
            string newSearch = Widgets.TextField(searchRect, searchText);
            if (!string.Equals(newSearch, searchText, StringComparison.Ordinal))
            {
                searchText = newSearch;
                ResetAllScrollPositions();
            }

            if (Widgets.ButtonText(new Rect(rect.xMax - 54f, y, 54f, 26f), "지우기"))
            {
                searchText = "";
                ResetAllScrollPositions();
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
                        ResetAllScrollPositions();
                    }
                }
            }

            y += 30f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 22f),
                "왼쪽에서 스텟 카테고리, 가운데에서 모드를 선택하면 오른쪽에 해당 항목이 표시됩니다.");
            y += 26f;

            float workAreaHeight = Mathf.Max(0f, rect.yMax - y - 8f);
            float categoryWidth = Mathf.Clamp(rect.width * 0.20f, 190f, 250f);
            Rect categoryRect = new Rect(rect.x, y, categoryWidth, workAreaHeight);
            Rect contentRect = new Rect(categoryRect.xMax + 8f, y,
                Mathf.Max(0f, rect.width - categoryWidth - 8f), workAreaHeight);

            DrawCategorySelector(categoryRect);
            DrawCategoryBody(contentRect, expandedCategory);

            return settingsChanged;
        }

        private void DrawCategorySelector(Rect rect)
        {
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f), "스텟 카테고리");
            Rect scrollRect = new Rect(rect.x, rect.y + 22f, rect.width,
                Mathf.Max(0f, rect.height - 22f));
            const float rowHeight = 30f;
            float contentHeight = Categories.Length * rowHeight;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));
            Vector2 scroll = categoryScrollPosition;
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            for (int i = 0; i < Categories.Length; i++)
            {
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 27f);
                bool selected = expandedCategory == i;
                bool hovered = Mouse.IsOver(row);

                // Make the active category unmistakable without relying on the default button tint.
                if (selected)
                    Widgets.DrawBoxSolid(row, new Color(0.035f, 0.29f, 0.38f, 1f));
                else if (hovered)
                    Widgets.DrawBoxSolid(row, new Color(0.18f, 0.22f, 0.25f, 0.95f));
                else
                    Widgets.DrawBoxSolid(row, new Color(0.10f, 0.12f, 0.14f, 0.72f));

                if (selected)
                    Widgets.DrawBoxSolid(new Rect(row.x, row.y, 4f, row.height),
                        new Color(0.20f, 0.82f, 0.95f, 1f));

                string marker = selected ? "◆  " : "   ";
                string buttonLabel = marker + Categories[i] + "  (" + GetSelectedCount(i) + ")";
                Color previousColor = GUI.color;
                GUI.color = selected
                    ? Color.white
                    : hovered ? new Color(0.92f, 0.96f, 0.98f, 1f)
                    : new Color(0.76f, 0.80f, 0.83f, 1f);
                Widgets.Label(new Rect(row.x + (selected ? 11f : 7f), row.y,
                    row.width - 14f, row.height), buttonLabel);
                GUI.color = previousColor;

                if (Widgets.ButtonInvisible(row))
                    expandedCategory = i;

                TooltipHandler.TipRegion(row,
                    Categories[i] + "\n선택 " + GetSelectedCount(i) + "개"
                    + (GetVisibleCount(i) > 0 ? " / 검색 결과 " + GetVisibleCount(i) + "개" : " / 검색 결과 없음"));
            }

            Widgets.EndScrollView();
            categoryScrollPosition = scroll;
        }

        private Rect DrawBuiltInModColumn(Rect rect)
        {
            float selectorWidth = Mathf.Clamp(rect.width * 0.31f, 216f, 304f);
            Rect selectorRect = new Rect(rect.x, rect.y, selectorWidth, rect.height);
            Widgets.Label(new Rect(selectorRect.x, selectorRect.y, selectorRect.width, 20f), "모드 목록");
            Rect builtInModRect = new Rect(selectorRect.x, selectorRect.y + 24f,
                selectorRect.width, 28f);
            Widgets.DrawBoxSolid(builtInModRect, new Color(0.08f, 0.26f, 0.28f, 0.95f));
            Widgets.Label(builtInModRect.ContractedBy(6f), "Lilly Custom Gene");
            TooltipHandler.TipRegion(builtInModRect,
                "이 카테고리는 Lilly Custom Gene의 GeneDef 생체 통계와 기본 기분 효과를 편집합니다.");

            return new Rect(selectorRect.xMax + 8f, rect.y,
                Mathf.Max(0f, rect.width - selectorWidth - 8f), rect.height);
        }

        private void DrawCategoryBody(Rect rect, int category)
        {
            rect = DrawCategoryPresetControls(rect, category);
            switch (category)
            {
                case 0:
                    DrawStatValueList(rect, mod.Settings.StatOffsets, category);
                    break;
                case 1:
                    DrawStatValueList(rect, mod.Settings.StatFactors, category);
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
                    DrawNumericFields(DrawBuiltInModColumn(rect));
                    break;
                case 6:
                    DrawBooleanFields(DrawBuiltInModColumn(rect));
                    break;
                case 7:
                    DrawToggleList(rect, mod.Settings.EnabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 8:
                    DrawToggleList(rect, mod.Settings.DisabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 9:
                    DrawToggleList(rect, mod.Settings.ImmuneHediffs, DefDatabase<HediffDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category,
                        "선택한 질병·부상에 대한 면역을 유전자에 부여합니다. 이미 있는 상태를 제거하거나 새로 부여하지 않습니다.");
                    break;
                case 10:
                    DrawToggleList(rect, mod.Settings.PreventHediffs, DefDatabase<HediffDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category,
                        "선택한 HediffGiver가 해당 상태를 발생시키지 못하게 막습니다. 이미 적용된 상태를 제거하지는 않습니다.");
                    break;
                case 11:
                    DrawToggleList(rect, mod.Settings.Abilities, DefDatabase<AbilityDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category);
                    break;
                case 12:
                    DrawToggleList(rect, mod.Settings.ProtectedBodyParts,
                        DefDatabase<BodyPartDef>.AllDefsListForReading,
                        x => x.defName, x => x.LabelCap.ToString(), category,
                        "선택한 신체 부위는 LillyCustomGene을 가진 폰에게 일반 피해가 누적되어도 파괴된 부위로 처리되지 않습니다. 부상은 계속 적용됩니다. 이미 사라진 부위, 수술 또는 직접 제거된 부위는 복구하지 않습니다.");
                    break;
                case 13:
                    DrawBiostatAndMoodSettings(DrawBuiltInModColumn(rect));
                    break;
            }
        }

        private Rect DrawCategoryPresetControls(Rect rect, int category)
        {
            const float rowHeight = 26f;
            const float labelWidth = 66f;
            const float buttonWidth = 72f;
            const float gap = 5f;

            Widgets.Label(new Rect(rect.x, rect.y, labelWidth, rowHeight), "서브창 프리셋");
            Rect saveButtonRect = new Rect(rect.xMax - buttonWidth * 2f - gap, rect.y, buttonWidth, rowHeight);
            Rect loadButtonRect = new Rect(rect.xMax - buttonWidth, rect.y, buttonWidth, rowHeight);
            Rect nameRect = new Rect(rect.x + labelWidth + gap, rect.y,
                Mathf.Max(80f, saveButtonRect.x - rect.x - labelWidth - gap * 2f), rowHeight);

            if (!categoryPresetNameBuffers.TryGetValue(category, out string presetName))
                presetName = string.Empty;
            GUI.SetNextControlName("LillyCustomGene_CategoryPresetName_" + category);
            categoryPresetNameBuffers[category] = Widgets.TextField(nameRect, presetName);
            TooltipHandler.TipRegion(nameRect, "현재 서브창 설정을 저장할 프리셋 이름");

            if (Widgets.ButtonText(saveButtonRect, "저장"))
                SaveCategoryPreset(category);
            if (Widgets.ButtonText(loadButtonRect, "불러오기"))
                OpenCategoryPresetMenu(category);

            return new Rect(rect.x, rect.y + rowHeight + 7f, rect.width,
                Mathf.Max(0f, rect.height - rowHeight - 7f));
        }

        private void SaveCategoryPreset(int category)
        {
            string requestedName = categoryPresetNameBuffers.TryGetValue(category, out string name)
                ? name : string.Empty;
            if (GeneSettingsPresetManager.TrySaveCategory(category, mod.Settings, requestedName,
                out string savedName, out string error))
            {
                categoryPresetNameBuffers[category] = savedName;
                Messages.Message("'" + Categories[category] + "' 프리셋을 저장했습니다: " + savedName,
                    MessageTypeDefOf.TaskCompletion, false);
            }
            else
            {
                Messages.Message(error, MessageTypeDefOf.RejectInput, false);
            }
        }

        private void OpenCategoryPresetMenu(int category)
        {
            List<string> names = GeneSettingsPresetManager.GetCategoryPresetNames(category, out string error);
            if (!string.IsNullOrEmpty(error))
            {
                Messages.Message(error, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (names.Count == 0)
            {
                Messages.Message("'" + Categories[category] + "'에 저장된 프리셋이 없습니다.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<FloatMenuOption> options = names.Select(name => new FloatMenuOption(name, () =>
            {
                if (GeneSettingsPresetManager.TryLoadCategory(category, name, mod.Settings, out string loadError))
                {
                    categoryPresetNameBuffers[category] = name;
                    ResetNumericBuffersForCategory(category);
                    mod.SaveAndApply();
                    Messages.Message("'" + Categories[category] + "' 프리셋을 불러왔습니다: " + name,
                        MessageTypeDefOf.TaskCompletion, false);
                }
                else
                {
                    Messages.Message(loadError, MessageTypeDefOf.RejectInput, false);
                }
            })).ToList();

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ResetNumericBuffersForCategory(int category)
        {
            string prefix = category + ":";
            foreach (string key in numericBuffers.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).ToList())
                numericBuffers.Remove(key);

            if (category == 5)
            {
                foreach (string key in numericBuffers.Keys
                    .Where(key => key.StartsWith("gene:", StringComparison.Ordinal)).ToList())
                    numericBuffers.Remove(key);
            }
            else if (category == 13)
            {
                numericBuffers.Remove("mood-effect-value");
                numericBuffers.Remove("biostat:biostatCpx");
                numericBuffers.Remove("biostat:biostatMet");
                numericBuffers.Remove("biostat:biostatArc");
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
                case 0: return CountStatValueList(mod.Settings.StatOffsets);
                case 1: return CountStatValueList(mod.Settings.StatFactors);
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
                case 12: return CountToggleList(mod.Settings.ProtectedBodyParts,
                    DefDatabase<BodyPartDef>.AllDefsListForReading,
                    x => x.defName, x => x.LabelCap.ToString());
                case 13:
                {
                    int visibleBiostats = 0;
                    if (IsVisible("유전자 복잡도", "biostatCpx", "Lilly Custom Gene", "GeneDef 생체 통계 complexity"))
                        visibleBiostats++;
                    if (IsVisible("대사 효율", "biostatMet", "Lilly Custom Gene", "GeneDef 생체 통계 metabolic efficiency"))
                        visibleBiostats++;
                    if (IsVisible("아키텍트 생체 통계", "biostatArc", "Lilly Custom Gene", "GeneDef 생체 통계 archite"))
                        visibleBiostats++;
                    if (IsVisible("기본 기분 효과", "MoodOffsetVeryHappyLillyCustomGene",
                        "Lilly Custom Gene", "유전자를 가진 폰에게 지속적으로 적용되는 기분 효과"))
                        visibleBiostats++;
                    return visibleBiostats;
                }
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
                case 12: return CountToggleEnabled(mod.Settings.ProtectedBodyParts);
                case 13: return 3 + (mod.Settings.MoodEffectEnabled ? 1 : 0);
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

        private int CountStatValueList(List<GeneValueSetting> settings)
        {
            var lookup = DefDatabase<StatDef>.AllDefsListForReading
                .ToDictionary(x => x.defName, x => x, StringComparer.Ordinal);
            return settings.Count(x => x != null && lookup.TryGetValue(x.Key, out StatDef def)
                && IsStatVisible(def));
        }
        private int CountToggleList<TDef>(List<GeneToggleSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            return settings.Count(x => x != null && lookup.TryGetValue(x.DefName, out TDef def)
                && IsVisible(label(def), x.DefName, def.modContentPack?.Name, def.description));
        }

        private void DrawStatValueList(Rect rect, List<GeneValueSetting> settings, int category)
        {
            var lookup = DefDatabase<StatDef>.AllDefsListForReading
                .ToDictionary(x => x.defName, x => x, StringComparer.Ordinal);
            List<StatValueEntry> entries = settings
                .Where(x => x != null && lookup.TryGetValue(x.Key, out StatDef def) && IsStatVisible(def))
                .Select(x => new StatValueEntry { Setting = x, Def = lookup[x.Key] })
                .ToList();

            List<ModGroupInfo> modGroups = BuildModGroups(entries,
                x => x.Def.modContentPack?.Name ?? "Core", x => x.Setting.Enabled);
            float selectorWidth = Mathf.Clamp(rect.width * 0.31f, 216f, 304f);
            Rect selectorRect = new Rect(rect.x, rect.y, selectorWidth, rect.height);
            Rect listRect = new Rect(selectorRect.xMax + 8f, rect.y,
                Mathf.Max(0f, rect.width - selectorWidth - 8f), rect.height);
            HashSet<string> selectedMods = DrawModSelector(selectorRect, category, modGroups);

            List<StatValueEntry> scopedEntries = entries
                .Where(x => selectedMods.Contains(x.Def.modContentPack?.Name ?? "Core"))
                .ToList();
            int selectedCount = scopedEntries.Count(x => x.Setting.Enabled);

            Action<bool> bulkAction = new Action<bool>(select =>
            {
                foreach (StatValueEntry item in scopedEntries)
                {
                    if (item.Setting.Enabled != select)
                    {
                        item.Setting.Enabled = select;
                        settingsChanged = true;
                    }
                }
            });

            Rect scrollRect = DrawListToolbar(listRect, category,
                GetSelectedModsLabel(selectedMods),
                scopedEntries.Count, selectedCount, bulkAction);
            List<StatCategoryGroup> statGroups = BuildStatCategoryGroups(scopedEntries);
            const float headerHeight = 27f;
            const float rowHeight = 30f;
            float contentHeight = 0f;
            foreach (StatCategoryGroup group in statGroups)
            {
                contentHeight += headerHeight;
                if (IsStatCategoryExpanded(category, group.Key))
                    contentHeight += group.Entries.Count(x => MatchesSelectionFilter(category, x.Setting.Enabled)) * rowHeight;
            }

            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(scrollRect.height, contentHeight));
            Vector2 scroll = GetEntryScrollPosition(category);
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            float valueWidth = Mathf.Min(100f, viewRect.width * 0.24f);
            float y = 0f;
            foreach (StatCategoryGroup group in statGroups)
            {
                bool expanded = IsStatCategoryExpanded(category, group.Key);
                int groupSelectedCount = group.Entries.Count(x => x.Setting.Enabled);
                Rect headerRect = new Rect(0f, y, viewRect.width, 25f);
                Widgets.DrawBoxSolid(headerRect, new Color(0.13f, 0.25f, 0.31f, 0.96f));
                string marker = expanded ? "▼" : "▶";
                Widgets.Label(headerRect.ContractedBy(6f), marker + "  " + group.Label +
                    "   " + groupSelectedCount + "/" + group.Entries.Count);
                if (Widgets.ButtonInvisible(headerRect))
                {
                    expandedStatCategories[GetStatCategoryStateKey(category, group.Key)] = !expanded;
                    entryScrollPositions[category] = Vector2.zero;
                    expanded = !expanded;
                }
                y += headerHeight;

                if (!expanded)
                    continue;

                foreach (StatValueEntry item in group.Entries)
                {
                    GeneValueSetting entry = item.Setting;
                    StatDef def = item.Def;
                    if (!MatchesSelectionFilter(category, entry.Enabled))
                        continue;

                    Rect row = new Rect(0f, y, viewRect.width, 26f);
                    bool enabled = entry.Enabled;
                    Widgets.Checkbox(row.x, row.y + 1f, ref enabled, 24f);

                    Rect valueRect = new Rect(row.x + 30f, row.y, valueWidth, 24f);
                    Rect labelRect = new Rect(valueRect.xMax + 8f, row.y,
                        Mathf.Max(0f, row.xMax - valueRect.xMax - 8f), row.height);
                    Widgets.Label(labelRect, def.LabelCap.ToString());
                    if (Widgets.ButtonInvisible(labelRect))
                        enabled = !enabled;
                    if (enabled != entry.Enabled)
                    {
                        entry.Enabled = enabled;
                        settingsChanged = true;
                    }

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

                    TooltipHandler.TipRegion(row, "DefName: " + entry.Key + "\n스텟 분류: " + group.Label
                        + "\n모드: " + (def.modContentPack?.Name ?? "Core")
                        + "\nPackageId: " + (def.modContentPack?.PackageId ?? "Ludeon.Core")
                        + (string.IsNullOrWhiteSpace(def.description) ? "" : "\n\n" + def.description));
                    y += rowHeight;
                }
            }

            Widgets.EndScrollView();
            entryScrollPositions[category] = scroll;
        }

        private List<StatCategoryGroup> BuildStatCategoryGroups(List<StatValueEntry> entries)
        {
            return entries.GroupBy(x => x.Def.category?.defName ?? "__Uncategorized__", StringComparer.Ordinal)
                .Select(group =>
                {
                    StatCategoryDef statCategory = group.First().Def.category;
                    return new StatCategoryGroup
                    {
                        Key = group.Key,
                        Label = statCategory?.LabelCap.ToString() ?? "기타",
                        DisplayOrder = statCategory?.displayOrder ?? int.MaxValue,
                        Entries = group
                            .OrderByDescending(x => x.Def.displayPriorityInCategory)
                            .ThenBy(x => x.Def.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                            .ThenBy(x => x.Def.defName, StringComparer.Ordinal)
                            .ToList()
                    };
                })
                .OrderBy(group => group.DisplayOrder)
                .ThenBy(group => group.Label, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private bool IsStatCategoryExpanded(int effectCategory, string statCategoryKey)
        {
            string stateKey = GetStatCategoryStateKey(effectCategory, statCategoryKey);
            return !expandedStatCategories.TryGetValue(stateKey, out bool expanded) || expanded;
        }

        private static string GetStatCategoryStateKey(int effectCategory, string statCategoryKey)
        {
            return effectCategory + ":" + statCategoryKey;
        }
        private void DrawValueList<TDef>(Rect rect, List<GeneValueSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label, int category) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            var entries = settings
                .Where(x => x != null && lookup.TryGetValue(x.Key, out TDef def)
                    && IsVisible(label(def), x.Key, def.modContentPack?.Name, def.description))
                .Select(x => new { Setting = x, Def = lookup[x.Key] })
                .ToList();

            List<ModGroupInfo> groups = BuildModGroups(entries,
                x => x.Def.modContentPack?.Name ?? "Core", x => x.Setting.Enabled);
            float selectorWidth = Mathf.Clamp(rect.width * 0.31f, 216f, 304f);
            Rect selectorRect = new Rect(rect.x, rect.y, selectorWidth, rect.height);
            Rect listRect = new Rect(selectorRect.xMax + 8f, rect.y,
                Mathf.Max(0f, rect.width - selectorWidth - 8f), rect.height);
            HashSet<string> selectedMods = DrawModSelector(selectorRect, category, groups);

            var scopedEntries = entries
                .Where(x => selectedMods.Contains(x.Def.modContentPack?.Name ?? "Core"))
                .ToList();
            int selectedCount = scopedEntries.Count(x => x.Setting.Enabled);

            Action<bool> bulkAction = new Action<bool>(select =>
            {
                foreach (var item in scopedEntries)
                {
                    if (item.Setting.Enabled != select)
                    {
                        item.Setting.Enabled = select;
                        settingsChanged = true;
                    }
                }
            });

            Rect scrollRect = DrawListToolbar(listRect, category,
                GetSelectedModsLabel(selectedMods),
                scopedEntries.Count, selectedCount, bulkAction);
            var visibleEntries = scopedEntries
                .Where(x => MatchesSelectionFilter(category, x.Setting.Enabled))
                .ToList();

            const float rowHeight = 30f;
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth,
                Mathf.Max(scrollRect.height, visibleEntries.Count * rowHeight));
            Vector2 scroll = GetEntryScrollPosition(category);
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            float valueWidth = Mathf.Min(100f, viewRect.width * 0.24f);
            for (int i = 0; i < visibleEntries.Count; i++)
            {
                var item = visibleEntries[i];
                GeneValueSetting entry = item.Setting;
                TDef def = item.Def;
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 26f);

                bool enabled = entry.Enabled;
                Widgets.Checkbox(row.x, row.y + 1f, ref enabled, 24f);

                // Keep the numeric editor between the checkbox and the long display label.
                Rect valueRect = new Rect(row.x + 30f, row.y, valueWidth, 24f);
                Rect labelRect = new Rect(valueRect.xMax + 8f, row.y,
                    Mathf.Max(0f, row.xMax - valueRect.xMax - 8f), row.height);
                Widgets.Label(labelRect, label(def));
                if (Widgets.ButtonInvisible(labelRect))
                    enabled = !enabled;
                if (enabled != entry.Enabled)
                {
                    entry.Enabled = enabled;
                    settingsChanged = true;
                }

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
            }

            Widgets.EndScrollView();
            entryScrollPositions[category] = scroll;
        }

        private List<ModGroupInfo> BuildModGroups<TEntry>(IEnumerable<TEntry> entries,
            Func<TEntry, string> getModName, Func<TEntry, bool> isSelected)
        {
            return entries.GroupBy(x => getModName(x) ?? "Core")
                .Select(g => new ModGroupInfo
                {
                    Name = g.Key,
                    Count = g.Count(),
                    SelectedCount = g.Count(isSelected)
                })
                .OrderBy(g => g.Name == "Core" ? 0 : 1)
                .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private HashSet<string> DrawModSelector(Rect rect, int category, List<ModGroupInfo> groups)
        {
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f), "모드 목록");
            HashSet<string> selectedMods = GetSelectedMods(category, groups);

            float buttonGap = 4f;
            float buttonWidth = Mathf.Max(0f, (rect.width - buttonGap) / 2f);
            Rect selectAllRect = new Rect(rect.x, rect.y + 22f, buttonWidth, 22f);
            Rect clearAllRect = new Rect(selectAllRect.xMax + buttonGap, rect.y + 22f,
                Mathf.Max(0f, rect.width - buttonWidth - buttonGap), 22f);

            if (Widgets.ButtonText(selectAllRect, "모드 전체 선택"))
            {
                foreach (ModGroupInfo group in groups)
                    selectedMods.Add(group.Name);
                entryScrollPositions[category] = Vector2.zero;
            }

            if (Widgets.ButtonText(clearAllRect, "모드 전체 해제"))
            {
                selectedMods.Clear();
                entryScrollPositions[category] = Vector2.zero;
            }

            Rect scrollRect = new Rect(rect.x, rect.y + 48f, rect.width,
                Mathf.Max(0f, rect.height - 48f));
            const float rowHeight = 27f;
            float contentHeight = rowHeight * groups.Count;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));
            Vector2 scroll = modScrollPositions.TryGetValue(category, out Vector2 saved)
                ? saved : Vector2.zero;
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            for (int i = 0; i < groups.Count; i++)
            {
                ModGroupInfo group = groups[i];
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 25f);
                bool selected = selectedMods.Contains(group.Name);
                if (selected)
                    Widgets.DrawBoxSolid(row, new Color(0.07f, 0.23f, 0.29f, 0.82f));
                bool nextSelected = selected;
                Widgets.Checkbox(row.x + 2f, row.y + 1f, ref nextSelected, 24f);

                Rect labelRect = new Rect(row.x + 30f, row.y,
                    Mathf.Max(0f, row.width - 30f), row.height);
                Widgets.Label(labelRect, group.Name + "  (" + group.SelectedCount + "/" + group.Count + ")");
                if (Widgets.ButtonInvisible(labelRect))
                    nextSelected = !nextSelected;

                if (nextSelected != selected)
                {
                    if (nextSelected)
                        selectedMods.Add(group.Name);
                    else
                        selectedMods.Remove(group.Name);
                    entryScrollPositions[category] = Vector2.zero;
                }

                TooltipHandler.TipRegion(row, group.Name + "\n효과 선택 " + group.SelectedCount
                    + " / 전체 항목 " + group.Count + "\n체크하면 오른쪽 목록에 이 모드의 항목이 표시됩니다.");
            }

            Widgets.EndScrollView();
            modScrollPositions[category] = scroll;
            return selectedMods;
        }

        private HashSet<string> GetSelectedMods(int category, List<ModGroupInfo> groups)
        {
            if (!selectedModsByCategory.TryGetValue(category, out HashSet<string> selectedMods))
            {
                selectedMods = new HashSet<string>(StringComparer.Ordinal);
                string defaultMod = groups.Any(x => x.Name == "Core")
                    ? "Core"
                    : groups.FirstOrDefault()?.Name;
                if (!string.IsNullOrEmpty(defaultMod))
                    selectedMods.Add(defaultMod);
                selectedModsByCategory[category] = selectedMods;
            }

            return selectedMods;
        }

        private static string GetSelectedModsLabel(HashSet<string> selectedMods)
        {
            if (selectedMods == null || selectedMods.Count == 0)
                return "모드 미선택";
            if (selectedMods.Count == 1)
                return selectedMods.First();
            return "선택 모드 " + selectedMods.Count + "개";
        }

        private Rect DrawListToolbar(Rect rect, int category, string scopeName,
            int itemCount, int selectedCount, Action<bool> bulkAction)
        {
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f),
                "선택 항목  |  " + scopeName + "  |  검색 " + itemCount + "개  |  선택 " + selectedCount + "개");

            float y = rect.y + 21f;
            float filterWidth = Mathf.Max(0f, (rect.width - 8f) / 3f);
            DrawFilterButton(new Rect(rect.x, y, filterWidth, 22f), category, FilterAll, "전체");
            DrawFilterButton(new Rect(rect.x + filterWidth + 4f, y, filterWidth, 22f),
                category, FilterSelected, "선택");
            DrawFilterButton(new Rect(rect.x + (filterWidth + 4f) * 2f, y,
                Mathf.Max(0f, rect.width - (filterWidth + 4f) * 2f), 22f),
                category, FilterUnselected, "선택 안함");
            y += 25f;

            if (bulkAction != null)
            {
                float buttonWidth = Mathf.Max(0f, (rect.width - 4f) / 2f);
                if (Widgets.ButtonText(new Rect(rect.x, y, buttonWidth, 22f), "검색 항목 선택"))
                    bulkAction(true);
                if (Widgets.ButtonText(new Rect(rect.x + buttonWidth + 4f, y,
                    Mathf.Max(0f, rect.width - buttonWidth - 4f), 22f), "검색 항목 해제"))
                    bulkAction(false);
                y += 25f;
            }

            return new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
        }

        private void DrawFilterButton(Rect rect, int category, int filter, string label)
        {
            int current = GetSelectionFilter(category);
            string buttonText = current == filter ? "● " + label : label;
            if (Widgets.ButtonText(rect, buttonText) && current != filter)
            {
                selectionFilterByCategory[category] = filter;
                entryScrollPositions[category] = Vector2.zero;
            }
        }

        private int GetSelectionFilter(int category)
        {
            return selectionFilterByCategory.TryGetValue(category, out int filter)
                ? filter : FilterAll;
        }

        private bool MatchesSelectionFilter(int category, bool enabled)
        {
            int filter = GetSelectionFilter(category);
            return filter == FilterAll
                || (filter == FilterSelected && enabled)
                || (filter == FilterUnselected && !enabled);
        }

        private Vector2 GetEntryScrollPosition(int category)
        {
            return entryScrollPositions.TryGetValue(category, out Vector2 position)
                ? position : Vector2.zero;
        }

        private void ResetAllScrollPositions()
        {
            entryScrollPositions.Clear();
            modScrollPositions.Clear();
        }

        private void DrawBiostatAndMoodSettings(Rect rect)
        {
            CustomGeneSettings settings = mod.Settings;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 20f), "선택 항목");

            float y = rect.y + 28f;
            bool showComplexity = IsVisible("유전자 복잡도", "biostatCpx", "Lilly Custom Gene",
                "GeneDef 생체 통계 complexity");
            bool showMetabolism = IsVisible("대사 효율", "biostatMet", "Lilly Custom Gene",
                "GeneDef 생체 통계 metabolic efficiency");
            bool showArchite = IsVisible("아키텍트 생체 통계", "biostatArc", "Lilly Custom Gene",
                "GeneDef 생체 통계 archite");

            if (showComplexity || showMetabolism || showArchite)
            {
                Widgets.Label(new Rect(rect.x, y, rect.width, 22f), "유전자 생체 통계");
                y += 26f;
                if (showComplexity)
                    y = DrawBiostatIntegerSetting(rect, y, "biostatCpx", "유전자 복잡도",
                        "GeneDef.biostatCpx에 적용되는 정수 값입니다.", settings.BiostatCpx,
                        value => settings.BiostatCpx = value);
                if (showMetabolism)
                    y = DrawBiostatIntegerSetting(rect, y, "biostatMet", "대사 효율",
                        "GeneDef.biostatMet에 적용되는 정수 값입니다.", settings.BiostatMet,
                        value => settings.BiostatMet = value);
                if (showArchite)
                    y = DrawBiostatIntegerSetting(rect, y, "biostatArc", "아키텍트 생체 통계",
                        "GeneDef.biostatArc에 적용되는 정수 값입니다.", settings.BiostatArc,
                        value => settings.BiostatArc = value);

                Widgets.Label(new Rect(rect.x, y + 2f, rect.width, 34f),
                    "기본값은 복잡도 0, 대사 효율 10, 아키텍트 생체 통계 0입니다.");
                y += 42f;
            }

            if (!IsVisible("기본 기분 효과", "MoodOffsetVeryHappyLillyCustomGene",
                "Lilly Custom Gene", "유전자를 가진 폰에게 지속적으로 적용되는 기분 효과"))
                return;

            Widgets.DrawBoxSolid(new Rect(rect.x, y, rect.width, 1f), new Color(0.35f, 0.35f, 0.35f, 0.8f));
            y += 10f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 22f), "기본 기분 효과");
            y += 24f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 36f),
                "LillyCustomGene을 가진 폰에게 지속적으로 적용되는 유전자 기분 효과입니다.");
            y += 40f;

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
            Rect valueRect = new Rect(rect.x, y, valueWidth, 26f);
            Rect valueLabelRect = new Rect(valueRect.xMax + 8f, y,
                Mathf.Max(0f, rect.xMax - valueRect.xMax - 8f), 26f);
            Widgets.Label(valueLabelRect, "기분 효과 수치");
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

        private float DrawBiostatIntegerSetting(Rect rect, float y, string fieldName, string label,
            string tooltip, int value, Action<int> setValue)
        {
            const float valueWidth = 120f;
            Rect valueRect = new Rect(rect.x, y, valueWidth, 26f);
            Rect labelRect = new Rect(valueRect.xMax + 8f, y,
                Mathf.Max(0f, rect.xMax - valueRect.xMax - 8f), 26f);
            Widgets.Label(labelRect, label);

            string bufferKey = "biostat:" + fieldName;
            if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                buffer = value.ToString(CultureInfo.InvariantCulture);
            GUI.SetNextControlName("LillyCustomGene_" + fieldName);
            string next = Widgets.TextField(valueRect, buffer);
            numericBuffers[bufferKey] = next;
            if (int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                && parsed != value)
            {
                setValue(parsed);
                settingsChanged = true;
            }

            TooltipHandler.TipRegion(valueRect, tooltip);
            TooltipHandler.TipRegion(labelRect, tooltip);
            return y + 32f;
        }

        private void DrawNumericFields(Rect rect)
        {
            List<GeneValueSetting> searched = mod.Settings.NumericGeneFields
                .Where(x => x != null && IsVisible(x.Key, x.Key, null))
                .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();
            int selectedCount = searched.Count(x => x.Enabled);
            Rect scrollRect = DrawListToolbar(rect, 5, "GeneDef 숫자 필드",
                searched.Count, selectedCount, select =>
                {
                    foreach (GeneValueSetting entry in searched)
                    {
                        if (entry.Enabled != select)
                        {
                            entry.Enabled = select;
                            settingsChanged = true;
                        }
                    }
                });
            List<GeneValueSetting> visible = searched
                .Where(x => MatchesSelectionFilter(5, x.Enabled)).ToList();

            const float rowHeight = 30f;
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth,
                Mathf.Max(scrollRect.height, visible.Count * rowHeight));
            Vector2 scroll = GetEntryScrollPosition(5);
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            float valueWidth = Mathf.Min(100f, viewRect.width * 0.24f);
            for (int i = 0; i < visible.Count; i++)
            {
                GeneValueSetting entry = visible[i];
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 26f);

                bool enabled = entry.Enabled;
                Widgets.Checkbox(row.x, row.y + 1f, ref enabled, 24f);

                // Keep the numeric editor between the checkbox and the field name.
                Rect valueRect = new Rect(row.x + 30f, row.y, valueWidth, 24f);
                Rect labelRect = new Rect(valueRect.xMax + 8f, row.y,
                    Mathf.Max(0f, row.xMax - valueRect.xMax - 8f), row.height);
                Widgets.Label(labelRect, entry.Key);
                if (Widgets.ButtonInvisible(labelRect))
                    enabled = !enabled;
                if (enabled != entry.Enabled)
                {
                    entry.Enabled = enabled;
                    settingsChanged = true;
                }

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

                TooltipHandler.TipRegion(row, "GeneDef 필드 타입: " + FieldTypeName(entry.Key));
            }
            Widgets.EndScrollView();
            entryScrollPositions[5] = scroll;
        }

        private void DrawBooleanFields(Rect rect)
        {
            List<GeneBoolFieldSetting> searched = mod.Settings.BooleanGeneFields
                .Where(x => x != null && IsVisible(x.FieldName, x.FieldName, null))
                .OrderBy(x => x.FieldName, StringComparer.OrdinalIgnoreCase).ToList();
            int selectedCount = searched.Count(x => x.UseOverride);
            Rect scrollRect = DrawListToolbar(rect, 6, "GeneDef Boolean 필드",
                searched.Count, selectedCount, select =>
                {
                    foreach (GeneBoolFieldSetting entry in searched)
                    {
                        if (entry.UseOverride != select)
                        {
                            entry.UseOverride = select;
                            settingsChanged = true;
                        }
                    }
                });
            List<GeneBoolFieldSetting> visible = searched
                .Where(x => MatchesSelectionFilter(6, x.UseOverride)).ToList();

            const float rowHeight = 30f;
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth,
                Mathf.Max(scrollRect.height, visible.Count * rowHeight));
            Vector2 scroll = GetEntryScrollPosition(6);
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            float valueWidth = Mathf.Min(82f, viewRect.width * 0.22f);
            for (int i = 0; i < visible.Count; i++)
            {
                GeneBoolFieldSetting entry = visible[i];
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 26f);

                // Keep both Boolean controls before the field name:
                // [override checkbox] [value checkbox] [True/False] [field name].
                bool use = entry.UseOverride;
                Widgets.Checkbox(row.x + 2f, row.y + 1f, ref use, 24f);
                if (use != entry.UseOverride)
                {
                    entry.UseOverride = use;
                    settingsChanged = true;
                }

                bool value = entry.Value;
                Rect valueCheckboxRect = new Rect(row.x + 32f, row.y + 1f, 24f, 24f);
                Widgets.Checkbox(valueCheckboxRect.x, valueCheckboxRect.y, ref value, 24f);
                Rect valueLabelRect = new Rect(row.x + 60f, row.y,
                    52f, row.height);
                Widgets.Label(valueLabelRect, value ? "True" : "False");
                Rect fieldLabelRect = new Rect(row.x + 116f, row.y,
                    Mathf.Max(0f, row.width - 116f), row.height);
                Widgets.Label(fieldLabelRect, entry.FieldName);

                if (value != entry.Value)
                {
                    entry.Value = value;
                    settingsChanged = true;
                }
                TooltipHandler.TipRegion(row, "GeneDef Boolean 필드");
            }
            Widgets.EndScrollView();
            entryScrollPositions[6] = scroll;
        }

        private void DrawToggleList<TDef>(Rect rect, List<GeneToggleSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label, int category, string explanation = null)
            where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            var entries = settings
                .Where(x => x != null && lookup.TryGetValue(x.DefName, out TDef def)
                    && IsVisible(label(def), x.DefName, def.modContentPack?.Name, def.description))
                .Select(x => new { Setting = x, Def = lookup[x.DefName] })
                .ToList();

            Rect workingRect = rect;
            if (!string.IsNullOrWhiteSpace(explanation))
            {
                Rect explanationRect = new Rect(rect.x, rect.y, rect.width, 34f);
                Widgets.Label(explanationRect, explanation);
                workingRect.y += 36f;
                workingRect.height = Mathf.Max(0f, workingRect.height - 36f);
            }

            List<ModGroupInfo> groups = BuildModGroups(entries,
                x => x.Def.modContentPack?.Name ?? "Core", x => x.Setting.Enabled);
            float selectorWidth = Mathf.Clamp(workingRect.width * 0.31f, 216f, 304f);
            Rect selectorRect = new Rect(workingRect.x, workingRect.y, selectorWidth, workingRect.height);
            Rect listRect = new Rect(selectorRect.xMax + 8f, workingRect.y,
                Mathf.Max(0f, workingRect.width - selectorWidth - 8f), workingRect.height);
            HashSet<string> selectedMods = DrawModSelector(selectorRect, category, groups);

            var scopedEntries = entries
                .Where(x => selectedMods.Contains(x.Def.modContentPack?.Name ?? "Core"))
                .ToList();
            int selectedCount = scopedEntries.Count(x => x.Setting.Enabled);

            Action<bool> bulkAction = new Action<bool>(select =>
            {
                foreach (var item in scopedEntries)
                {
                    if (item.Setting.Enabled != select)
                    {
                        item.Setting.Enabled = select;
                        settingsChanged = true;
                    }
                }
            });

            Rect scrollRect = DrawListToolbar(listRect, category,
                GetSelectedModsLabel(selectedMods),
                scopedEntries.Count, selectedCount, bulkAction);
            var visibleEntries = scopedEntries
                .Where(x => MatchesSelectionFilter(category, x.Setting.Enabled))
                .ToList();

            const float rowHeight = 28f;
            float contentWidth = Mathf.Max(0f, scrollRect.width - 18f);
            Rect viewRect = new Rect(0f, 0f, contentWidth,
                Mathf.Max(scrollRect.height, visibleEntries.Count * rowHeight));
            Vector2 scroll = GetEntryScrollPosition(category);
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            for (int i = 0; i < visibleEntries.Count; i++)
            {
                var item = visibleEntries[i];
                GeneToggleSetting entry = item.Setting;
                TDef def = item.Def;
                Rect row = new Rect(0f, i * rowHeight, viewRect.width, 25f);

                bool enabled = entry.Enabled;
                Widgets.Checkbox(row.x, row.y + 1f, ref enabled, 24f);
                Rect labelRect = new Rect(row.x + 30f, row.y,
                    Mathf.Max(0f, row.width - 30f), row.height);
                Widgets.Label(labelRect, label(def));
                if (Widgets.ButtonInvisible(labelRect))
                    enabled = !enabled;
                if (enabled != entry.Enabled)
                {
                    entry.Enabled = enabled;
                    settingsChanged = true;
                }

                TooltipHandler.TipRegion(row, "DefName: " + entry.DefName + "\n모드: "
                    + (def.modContentPack?.Name ?? "Core") + "\nPackageId: "
                    + (def.modContentPack?.PackageId ?? "Ludeon.Core")
                    + (string.IsNullOrWhiteSpace(def.description) ? "" : "\n\n" + def.description));
            }
            Widgets.EndScrollView();
            entryScrollPositions[category] = scroll;
        }

        private static string FieldTypeName(string fieldName)
        {
            FieldInfo field = typeof(GeneDef).GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
            return field?.FieldType.Name ?? "unknown";
        }

        private bool IsStatVisible(StatDef stat)
        {
            return IsVisible(stat.LabelCap.ToString(), stat.defName,
                    stat.modContentPack?.Name, stat.description)
                || IsVisible(stat.category?.LabelCap.ToString(), stat.category?.defName, null);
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

    /// <summary>
    /// Dedicated scrollable window for editing all gene effects.
    /// The same editor instance is reused so its search and category browsing state persists.
    /// </summary>
    public sealed class GeneEffectSettingsWindow : Window
    {
        private readonly LillyCustomGeneMod mod;
        private readonly GeneEffectSettingsUI editor;

        public GeneEffectSettingsWindow(LillyCustomGeneMod mod, GeneEffectSettingsUI editor)
        {
            this.mod = mod;
            this.editor = editor;
            doCloseX = true;
            doCloseButton = false;
            draggable = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize =>
            new Vector2(Mathf.Min(1280f, global::Verse.UI.screenWidth - 80f),
                Mathf.Min(900f, global::Verse.UI.screenHeight - 80f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(8f);
            bool changed = editor.Draw(area);

            if (changed)
                mod.SaveAndApply();
        }
    }
}
