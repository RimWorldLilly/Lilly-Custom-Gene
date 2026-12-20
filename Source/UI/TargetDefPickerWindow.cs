using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.CustomGene.Settings;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    public sealed class TargetDefPickerWindow : Window
    {
        private readonly LillyCustomGeneMod mod;
        private readonly bool xenotypeMode;
        private Vector2 scrollPosition;

        private const float ModHeaderHeight = 25f;
        private static readonly Color ModHeaderBackground = new Color(0.15f, 0.28f, 0.35f, 0.96f);
        private static readonly Color ModHeaderAccent = new Color(0.35f, 0.72f, 0.78f, 1f);
        private static readonly Color ModHeaderText = new Color(0.88f, 0.96f, 0.98f, 1f);
        private string searchText = "";
        private int selectionFilter;
        private const int FilterAll = 0;
        private const int FilterSelected = 1;
        private const int FilterUnselected = 2;
        private static Texture2D LillyIcon => ContentFinder<Texture2D>.Get("Lilly_64", false);

        public TargetDefPickerWindow(LillyCustomGeneMod mod, bool xenotypeMode)
        {
            this.mod = mod;
            this.xenotypeMode = xenotypeMode;
            doCloseX = true;
            doCloseButton = true;
            draggable = false;
            resizeable = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(Mathf.Min(1000f, global::Verse.UI.screenWidth - 80f),
            Mathf.Min(800f, global::Verse.UI.screenHeight - 80f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(8f);
            Widgets.Label(new Rect(area.x, area.y, area.width, 26f),
                xenotypeMode ? "대상 유전자형 (XenotypeDef)" : "대상 종족 (ThingDef)");

            Rect searchRect = new Rect(area.x, area.y + 28f, area.width, 26f);
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "표시 이름, DefName, 모드 이름 또는 PackageId 검색");

            List<Def> defs = xenotypeMode
                ? DefDatabase<XenotypeDef>.AllDefsListForReading.Cast<Def>().ToList()
                : DefDatabase<ThingDef>.AllDefsListForReading.Where(x => x.race != null && x.race.Humanlike).Cast<Def>().ToList();

            string search = searchText.Trim();
            List<Def> searchResults = defs.Where(def => Matches(def, search))
                .OrderBy(def => def.modContentPack?.Name ?? "Core", StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.label ?? def.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.defName, StringComparer.Ordinal).ToList();

            List<string> selected = xenotypeMode ? mod.Settings.SelectedXenotypeDefNames : mod.Settings.SelectedRaceDefNames;
            HashSet<string> selectedNames = new HashSet<string>(selected, StringComparer.Ordinal);
            List<Def> visible = searchResults.Where(def =>
                MatchesSelectionFilter(selectedNames.Contains(def.defName))).ToList();
            int selectedCount = selectedNames.Count(name => defs.Any(def => def.defName == name));
            Widgets.Label(new Rect(area.x, area.y + 58f, area.width, 23f),
                "전체 " + defs.Count + "개  |  검색 결과 " + searchResults.Count
                + "개  |  표시 " + visible.Count + "개  |  선택 " + selectedCount + "개");

            float controlsY = area.y + 84f;
            if (Widgets.ButtonText(new Rect(area.x, controlsY, 110f, 25f), "검색 결과 선택"))
            {
                foreach (Def def in searchResults)
                    if (!selected.Contains(def.defName)) selected.Add(def.defName);
                mod.SaveAndApply();
            }
            if (Widgets.ButtonText(new Rect(area.x + 116f, controlsY, 110f, 25f), "검색 결과 해제"))
            {
                var names = new HashSet<string>(searchResults.Select(x => x.defName), StringComparer.Ordinal);
                selected.RemoveAll(names.Contains);
                mod.SaveAndApply();
            }

            float filterY = controlsY + 30f;
            if (DrawSelectionFilterButtons(new Rect(area.x, filterY, area.width, 22f)))
                scrollPosition = Vector2.zero;

            // Reserve the native bottom close-button area so it never overlaps a selectable row.
            Rect scrollRect = new Rect(area.x, filterY + 26f, area.width, area.height - 182f);
            const float rowHeight = 25f;
            int sourceGroupCount = visible.Select(def => def.modContentPack?.Name ?? "Core")
                .Distinct(StringComparer.Ordinal).Count();
            float contentHeight = visible.Count * rowHeight + sourceGroupCount * ModHeaderHeight;
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 18f,
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float y = 0f;
            if (visible.Count == 0)
            {
                Widgets.Label(new Rect(8f, 6f, viewRect.width - 16f, 30f),
                    searchResults.Count == 0 ? "검색 결과가 없습니다." : "현재 필터에 표시할 항목이 없습니다.");
            }
            string previousMod = null;
            foreach (Def def in visible)
            {
                string sourceMod = def.modContentPack?.Name ?? "Core";
                if (!string.Equals(previousMod, sourceMod, StringComparison.Ordinal))
                {
                    DrawModHeader(new Rect(0f, y, viewRect.width, ModHeaderHeight), sourceMod);
                    y += ModHeaderHeight;
                    previousMod = sourceMod;
                }

                Rect row = new Rect(0f, y, viewRect.width, rowHeight);
                bool enabled = selectedNames.Contains(def.defName);
                Widgets.Checkbox(row.x + 2f, row.y + 1f, ref enabled, 20f);
                if (LillyIcon != null)
                    GUI.DrawTexture(new Rect(row.x + 26f, row.y + 3f, 19f, 19f), LillyIcon);
                Rect labelRect = new Rect(row.x + 50f, row.y, row.width - 54f, row.height);
                if (Widgets.ButtonInvisible(labelRect))
                    enabled = !enabled;
                Widgets.Label(labelRect,
                    (def.label ?? def.defName).CapitalizeFirst() + " [" + def.defName + "]");
                if (enabled && !selected.Contains(def.defName))
                {
                    selected.Add(def.defName);
                    mod.SaveAndApply();
                }
                else if (!enabled && selected.Contains(def.defName))
                {
                    selected.RemoveAll(name => name == def.defName);
                    mod.SaveAndApply();
                }
                TooltipHandler.TipRegion(row, "DefName: " + def.defName + "\n모드: " + sourceMod
                    + "\nPackageId: " + (def.modContentPack?.PackageId ?? "Ludeon.Core"));
                y += rowHeight;
            }
            Widgets.EndScrollView();
        }

        private bool DrawSelectionFilterButtons(Rect rect)
        {
            const float gap = 4f;
            float width = Mathf.Max(0f, (rect.width - gap * 2f) / 3f);
            bool changed = false;
            changed |= DrawSelectionFilterButton(
                new Rect(rect.x, rect.y, width, rect.height), FilterAll, "전체");
            changed |= DrawSelectionFilterButton(
                new Rect(rect.x + width + gap, rect.y, width, rect.height), FilterSelected, "선택");
            changed |= DrawSelectionFilterButton(
                new Rect(rect.x + (width + gap) * 2f, rect.y,
                    Mathf.Max(0f, rect.width - (width + gap) * 2f), rect.height),
                FilterUnselected, "선택 안함");
            return changed;
        }

        private bool DrawSelectionFilterButton(Rect rect, int filter, string label)
        {
            string buttonLabel = selectionFilter == filter ? "● " + label : label;
            if (!Widgets.ButtonText(rect, buttonLabel) || selectionFilter == filter)
                return false;
            selectionFilter = filter;
            return true;
        }

        private bool MatchesSelectionFilter(bool selected)
        {
            return selectionFilter == FilterAll
                || (selectionFilter == FilterSelected && selected)
                || (selectionFilter == FilterUnselected && !selected);
        }

        private static void DrawModHeader(Rect rect, string modName)
        {
            // A tinted header makes the owning mod name look like a group title,
            // while keeping actual selectable Def rows in the normal UI style.
            Widgets.DrawBoxSolid(rect, ModHeaderBackground);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 4f, rect.height), ModHeaderAccent);

            Color previousColor = GUI.color;
            GUI.color = ModHeaderText;
            Widgets.Label(new Rect(rect.x + 11f, rect.y + 1f, rect.width - 15f, rect.height - 2f), modName);
            GUI.color = previousColor;
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.SaveAndApply();
        }

        private static bool Matches(Def def, string search)
        {
            if (string.IsNullOrEmpty(search)) return true;
            return Contains(def.label, search) || Contains(def.defName, search)
                || Contains(def.modContentPack?.Name, search)
                || Contains(def.modContentPack?.PackageId, search);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
