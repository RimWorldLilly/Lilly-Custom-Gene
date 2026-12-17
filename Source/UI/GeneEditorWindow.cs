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
    public sealed class GeneEditorWindow : Window
    {
        private readonly LillyCustomGeneMod mod;
        private Vector2 scrollPosition;
        private string searchText = "";
        private int category;
        private readonly Dictionary<string, string> numericBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly string[] Categories =
        {
            "스탯 가산", "스탯 배율", "기술 적성", "신체 능력", "피해 유형별 배율",
            "GeneDef 숫자 필드", "GeneDef Boolean 필드", "욕구 활성화", "욕구 비활성화",
            "질병·부상 면역", "상태 발생 차단", "능력 부여"
        };

        public GeneEditorWindow(LillyCustomGeneMod mod)
        {
            this.mod = mod;
            doCloseX = true;
            doCloseButton = true;
            draggable = false;
            resizeable = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(global::Verse.UI.screenWidth, global::Verse.UI.screenHeight);
        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            mod.Settings.EnsureDefaults();
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(8f);

            if (Widgets.ButtonText(new Rect(area.x, area.y, 210f, 27f), Categories[category] + " ▼"))
                ShowCategoryMenu();

            Rect searchRect = new Rect(area.x + 218f, area.y, Mathf.Max(100f, area.width - 218f), 27f);
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "표시 이름, DefName 또는 GeneDef 필드명 검색");

            Widgets.Label(new Rect(area.x, area.y + 31f, area.width, 24f),
                "체크한 항목만 유전자에 적용됩니다. 숫자는 해당 유전자 필드의 실제 값으로 사용합니다.");

            // Leave a dedicated footer for Window's native close button; keep checkbox rows out of it.
            Rect contentRect = new Rect(area.x, area.y + 59f, area.width, area.height - 99f);
            switch (category)
            {
                case 0: DrawValueList(contentRect, mod.Settings.StatOffsets, DefDatabase<StatDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 1: DrawValueList(contentRect, mod.Settings.StatFactors, DefDatabase<StatDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 2: DrawValueList(contentRect, mod.Settings.Aptitudes, DefDatabase<SkillDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 3: DrawValueList(contentRect, mod.Settings.CapacityOffsets, DefDatabase<PawnCapacityDef>.AllDefsListForReading, x => x.defName, x => x.GetLabelFor().ToString()); break;
                case 4: DrawValueList(contentRect, mod.Settings.DamageFactors, DefDatabase<DamageDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 5: DrawNumericFields(contentRect); break;
                case 6: DrawBooleanFields(contentRect); break;
                case 7: DrawToggleList(contentRect, mod.Settings.EnabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 8: DrawToggleList(contentRect, mod.Settings.DisabledNeeds, DefDatabase<NeedDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 9: DrawToggleList(contentRect, mod.Settings.ImmuneHediffs, DefDatabase<HediffDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 10: DrawToggleList(contentRect, mod.Settings.PreventHediffs, DefDatabase<HediffDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
                case 11: DrawToggleList(contentRect, mod.Settings.Abilities, DefDatabase<AbilityDef>.AllDefsListForReading, x => x.defName, x => x.LabelCap.ToString()); break;
            }
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.SaveAndApply();
        }

        private void ShowCategoryMenu()
        {
            var options = new List<FloatMenuOption>();
            for (int i = 0; i < Categories.Length; i++)
            {
                int captured = i;
                options.Add(new FloatMenuOption(Categories[i], () =>
                {
                    category = captured;
                    scrollPosition = Vector2.zero;
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void DrawValueList<TDef>(Rect rect, List<GeneValueSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            List<GeneValueSetting> visible = settings
                .Where(x => x != null && lookup.ContainsKey(x.Key)
                    && IsVisible(label(lookup[x.Key]), x.Key, lookup[x.Key].modContentPack?.Name, lookup[x.Key].description))
                .OrderBy(x => label(lookup[x.Key]), StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Key, StringComparer.Ordinal).ToList();

            int enabledCount = settings.Count(x => x != null && x.Enabled);
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 22f),
                "로드된 Def " + defs.Count + "개  |  검색 결과 " + visible.Count + "개  |  선택 " + enabledCount + "개");

            Rect scrollRect = new Rect(rect.x, rect.y + 25f, rect.width, rect.height - 25f);
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 20f, Mathf.Max(scrollRect.height, visible.Count * 27f));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float y = 0f;
            const float valueWidth = 110f;
            foreach (GeneValueSetting entry in visible)
            {
                TDef def = lookup[entry.Key];
                Rect row = new Rect(0f, y, viewRect.width, 25f);
                bool enabled = entry.Enabled;
                Widgets.CheckboxLabeled(new Rect(row.x, row.y, row.width - valueWidth - 8f, row.height),
                    label(def) + " [" + entry.Key + "]", ref enabled);
                entry.Enabled = enabled;

                Rect valueRect = new Rect(row.xMax - valueWidth, row.y, valueWidth, 24f);
                string bufferKey = category + ":" + entry.Key;
                if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                    buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);
                GUI.SetNextControlName("LillyCustomGene_Value_" + bufferKey);
                string next = Widgets.TextField(valueRect, buffer);
                numericBuffers[bufferKey] = next;
                if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                    && !float.IsNaN(parsed) && !float.IsInfinity(parsed))
                    entry.Value = parsed;

                TooltipHandler.TipRegion(row, "DefName: " + entry.Key + "\n출처: "
                    + (def.modContentPack?.Name ?? "Core") + "\nPackageId: "
                    + (def.modContentPack?.PackageId ?? "Ludeon.Core")
                    + (string.IsNullOrWhiteSpace(def.description) ? "" : "\n\n" + def.description));
                y += 27f;
            }
            Widgets.EndScrollView();
        }

        private void DrawNumericFields(Rect rect)
        {
            List<GeneValueSetting> visible = mod.Settings.NumericGeneFields
                .Where(x => x != null && IsVisible(x.Key, x.Key, null))
                .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToList();
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 22f), "GeneDef 숫자 필드 " + visible.Count + "개");

            Rect scrollRect = new Rect(rect.x, rect.y + 25f, rect.width, rect.height - 25f);
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 20f, Mathf.Max(scrollRect.height, visible.Count * 27f));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);
            float y = 0f;
            foreach (GeneValueSetting entry in visible)
            {
                Rect row = new Rect(0f, y, viewRect.width, 25f);
                bool enabled = entry.Enabled;
                Widgets.CheckboxLabeled(new Rect(row.x, row.y, row.width - 120f, row.height),
                    entry.Key + " [" + FieldTypeName(entry.Key) + "]", ref enabled);
                entry.Enabled = enabled;
                Rect valueRect = new Rect(row.xMax - 110f, row.y, 110f, 24f);
                string bufferKey = "gene:" + entry.Key;
                if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                    buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);
                GUI.SetNextControlName("LillyCustomGene_GeneField_" + entry.Key);
                string next = Widgets.TextField(valueRect, buffer);
                numericBuffers[bufferKey] = next;
                if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    && !float.IsNaN(value) && !float.IsInfinity(value))
                    entry.Value = value;
                y += 27f;
            }
            Widgets.EndScrollView();
        }

        private void DrawBooleanFields(Rect rect)
        {
            List<GeneBoolFieldSetting> visible = mod.Settings.BooleanGeneFields
                .Where(x => x != null && IsVisible(x.FieldName, x.FieldName, null))
                .OrderBy(x => x.FieldName, StringComparer.OrdinalIgnoreCase).ToList();
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 22f), "GeneDef Boolean 필드 " + visible.Count + "개");

            Rect scrollRect = new Rect(rect.x, rect.y + 25f, rect.width, rect.height - 25f);
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 20f, Mathf.Max(scrollRect.height, visible.Count * 27f));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);
            float y = 0f;
            foreach (GeneBoolFieldSetting entry in visible)
            {
                Rect row = new Rect(0f, y, viewRect.width, 25f);
                bool use = entry.UseOverride;
                Widgets.CheckboxLabeled(new Rect(row.x, row.y, row.width - 190f, row.height),
                    entry.FieldName + " 설정 사용", ref use);
                entry.UseOverride = use;
                bool value = entry.Value;
                Widgets.CheckboxLabeled(new Rect(row.xMax - 180f, row.y, 180f, row.height),
                    value ? "값: True" : "값: False", ref value);
                entry.Value = value;
                y += 27f;
            }
            Widgets.EndScrollView();
        }

        private void DrawToggleList<TDef>(Rect rect, List<GeneToggleSetting> settings, List<TDef> defs,
            Func<TDef, string> key, Func<TDef, string> label) where TDef : Def
        {
            var lookup = defs.ToDictionary(key, x => x, StringComparer.Ordinal);
            List<GeneToggleSetting> visible = settings
                .Where(x => x != null && lookup.ContainsKey(x.DefName)
                    && IsVisible(label(lookup[x.DefName]), x.DefName, lookup[x.DefName].modContentPack?.Name, lookup[x.DefName].description))
                .OrderBy(x => label(lookup[x.DefName]), StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.DefName, StringComparer.Ordinal).ToList();

            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 22f),
                "검색 결과 " + visible.Count + "개  |  선택 " + settings.Count(x => x != null && x.Enabled) + "개");
            Rect scrollRect = new Rect(rect.x, rect.y + 25f, rect.width, rect.height - 25f);
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 20f, Mathf.Max(scrollRect.height, visible.Count * 26f));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);
            float y = 0f;
            foreach (GeneToggleSetting entry in visible)
            {
                TDef def = lookup[entry.DefName];
                bool enabled = entry.Enabled;
                Rect row = new Rect(0f, y, viewRect.width, 24f);
                Widgets.CheckboxLabeled(row, label(def) + " [" + entry.DefName + "]", ref enabled);
                entry.Enabled = enabled;
                TooltipHandler.TipRegion(row, "DefName: " + entry.DefName + "\n출처: "
                    + (def.modContentPack?.Name ?? "Core")
                    + (string.IsNullOrWhiteSpace(def.description) ? "" : "\n\n" + def.description));
                y += 26f;
            }
            Widgets.EndScrollView();
        }

        private string FieldTypeName(string fieldName)
        {
            FieldInfo field = typeof(GeneDef).GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
            return field?.FieldType.Name ?? "unknown";
        }

        private bool IsVisible(string label, string defName, string modName, string description = null)
        {
            if (string.IsNullOrWhiteSpace(searchText)) return true;
            return Contains(label, searchText) || Contains(defName, searchText)
                || Contains(modName, searchText) || Contains(description, searchText);
        }

        private static bool Contains(string source, string value)
        {
            return !string.IsNullOrEmpty(source)
                && source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
