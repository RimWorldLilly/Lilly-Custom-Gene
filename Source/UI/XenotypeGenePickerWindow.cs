using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    /// <summary>
    /// Selects the GeneDefs that make up LillyCustomXenotype.
    /// The selected DefNames are stored in ModSettings and applied to the XenotypeDef.
    /// </summary>
    public sealed class XenotypeGenePickerWindow : Window
    {
        private readonly LillyCustomGeneMod mod;
        private Vector2 scrollPosition;
        private string searchText = "";

        private const float ModHeaderHeight = 25f;
        private static readonly Color ModHeaderBackground = new Color(0.15f, 0.28f, 0.35f, 0.96f);
        private static readonly Color ModHeaderAccent = new Color(0.35f, 0.72f, 0.78f, 1f);
        private static readonly Color ModHeaderText = new Color(0.88f, 0.96f, 0.98f, 1f);

        public XenotypeGenePickerWindow(LillyCustomGeneMod mod)
        {
            this.mod = mod;
            doCloseX = true;
            doCloseButton = true;
            draggable = false;
            resizeable = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(1050f, global::Verse.UI.screenWidth - 80f),
            Mathf.Min(820f, global::Verse.UI.screenHeight - 80f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(8f);

            Widgets.Label(new Rect(area.x, area.y, area.width, 26f), "LillyCustomXenotype - 유전자 구성");
            Widgets.Label(new Rect(area.x, area.y + 25f, area.width, 22f),
                "체크한 유전자들이 커스텀 유전자형의 유전자 목록이 됩니다. 모드별로 그룹화되어 표시됩니다.");

            Rect searchRect = new Rect(area.x, area.y + 50f, area.width, 26f);
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "유전자 이름, DefName, 모드 이름 또는 PackageId 검색");

            List<GeneDef> allGenes = DefDatabase<GeneDef>.AllDefsListForReading
                .Where(x => x != null)
                .ToList();
            string search = searchText.Trim();
            List<GeneDef> visible = allGenes
                .Where(gene => Matches(gene, search))
                .OrderBy(gene => gene.modContentPack?.Name ?? "Core", StringComparer.OrdinalIgnoreCase)
                .ThenBy(gene => gene.label ?? gene.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(gene => gene.defName, StringComparer.Ordinal)
                .ToList();

            List<string> selected = mod.Settings.CustomXenotypeGeneDefNames;
            int loadedSelectedCount = selected.Count(name =>
                DefDatabase<GeneDef>.GetNamedSilentFail(name) != null);
            int unavailableCount = selected.Count - loadedSelectedCount;
            string status = "전체 " + allGenes.Count + "개  |  검색 결과 " + visible.Count
                + "개  |  선택 " + loadedSelectedCount + "개";
            if (unavailableCount > 0)
                status += "  |  현재 로드되지 않은 유전자 " + unavailableCount + "개";
            Widgets.Label(new Rect(area.x, area.y + 78f, area.width, 23f), status);

            float controlsY = area.y + 104f;
            if (Widgets.ButtonText(new Rect(area.x, controlsY, 110f, 25f), "검색 결과 선택"))
            {
                foreach (GeneDef gene in visible)
                    if (!selected.Contains(gene.defName))
                        selected.Add(gene.defName);
                mod.SaveAndApply();
            }
            if (Widgets.ButtonText(new Rect(area.x + 116f, controlsY, 110f, 25f), "검색 결과 해제"))
            {
                HashSet<string> visibleNames = new HashSet<string>(
                    visible.Select(gene => gene.defName), StringComparer.Ordinal);
                selected.RemoveAll(visibleNames.Contains);
                mod.SaveAndApply();
            }

            // Reserve the native bottom close-button area so it never overlaps a selectable row.
            Rect scrollRect = new Rect(area.x, controlsY + 30f, area.width,
                Mathf.Max(0f, area.height - 176f));
            const float rowHeight = 25f;
            int sourceGroupCount = visible.Select(gene => gene.modContentPack?.Name ?? "Core")
                .Distinct(StringComparer.Ordinal).Count();
            float contentHeight = visible.Count * rowHeight + sourceGroupCount * ModHeaderHeight;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 18f),
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref scrollPosition, viewRect);

            float y = 0f;
            string previousMod = null;
            foreach (GeneDef gene in visible)
            {
                string sourceMod = gene.modContentPack?.Name ?? "Core";
                if (!string.Equals(previousMod, sourceMod, StringComparison.Ordinal))
                {
                    DrawModHeader(new Rect(0f, y, viewRect.width, ModHeaderHeight), sourceMod);
                    y += ModHeaderHeight;
                    previousMod = sourceMod;
                }

                Rect row = new Rect(0f, y, viewRect.width, rowHeight);
                bool enabled = selected.Contains(gene.defName);
                string label = (gene.label ?? gene.defName).CapitalizeFirst()
                    + " [" + gene.defName + "]";
                Widgets.CheckboxLabeled(row, label, ref enabled);

                bool changed = false;
                if (enabled && !selected.Contains(gene.defName))
                {
                    selected.Add(gene.defName);
                    changed = true;
                }
                else if (!enabled && selected.Contains(gene.defName))
                {
                    selected.RemoveAll(name => name == gene.defName);
                    changed = true;
                }

                TooltipHandler.TipRegion(row, gene.LabelCap.ToString() + "\nDefName: " + gene.defName
                    + "\n모드: " + sourceMod
                    + "\nPackageId: " + (gene.modContentPack?.PackageId ?? "Ludeon.Core")
                    + (string.IsNullOrWhiteSpace(gene.description) ? "" : "\n\n" + gene.description));

                if (changed)
                    mod.SaveAndApply();

                y += rowHeight;
            }

            Widgets.EndScrollView();
        }

        private static void DrawModHeader(Rect rect, string modName)
        {
            Widgets.DrawBoxSolid(rect, ModHeaderBackground);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 4f, rect.height), ModHeaderAccent);

            Color previousColor = GUI.color;
            GUI.color = ModHeaderText;
            Widgets.Label(new Rect(rect.x + 11f, rect.y + 1f, rect.width - 15f, rect.height - 2f),
                modName);
            GUI.color = previousColor;
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.SaveAndApply();
        }

        private static bool Matches(GeneDef gene, string search)
        {
            if (string.IsNullOrEmpty(search))
                return true;

            return Contains(gene.label, search)
                || Contains(gene.defName, search)
                || Contains(gene.description, search)
                || Contains(gene.modContentPack?.Name, search)
                || Contains(gene.modContentPack?.PackageId, search);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
