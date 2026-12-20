using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        private const string AllModsKey = "*";
        private const float ModRowHeight = 32f;
        private const float GeneRowHeight = 25f;
        private const float GeneCategoryHeaderHeight = 34f;

        private readonly LillyCustomGeneMod mod;
        private Vector2 modScrollPosition;
        private Vector2 geneScrollPosition;
        private string searchText = "";
        private string selectedModKey = AllModsKey;
        private int geneSelectionFilter = 0;
        private const int FilterAll = 0;
        private const int FilterSelected = 1;
        private const int FilterUnselected = 2;
        private readonly Dictionary<string, bool> collapsedGeneCategories =
            new Dictionary<string, bool>(StringComparer.Ordinal);

        private static Texture2D LillyIcon => ContentFinder<Texture2D>.Get("Lilly_64", false);
        private static readonly Color SelectedModBackground = new Color(0.08f, 0.26f, 0.28f, 0.95f);
        private static readonly Color ModAccent = new Color(0.35f, 0.72f, 0.78f, 1f);

        private static readonly FieldInfo BiostatCpxField =
            typeof(GeneDef).GetField("biostatCpx", BindingFlags.Instance | BindingFlags.Public);
        private static readonly FieldInfo BiostatMetField =
            typeof(GeneDef).GetField("biostatMet", BindingFlags.Instance | BindingFlags.Public);
        private static readonly FieldInfo BiostatArcField =
            typeof(GeneDef).GetField("biostatArc", BindingFlags.Instance | BindingFlags.Public);

        private sealed class GeneModGroup
        {
            public string Key;
            public string Name;
            public string PackageId;
            public List<GeneDef> AllGenes;
            public List<GeneDef> VisibleGenes;
        }

        private sealed class GeneCategoryGroup
        {
            public string Key;
            public string Label;
            public float DisplayPriority;
            public List<GeneDef> Genes;
        }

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

            Widgets.Label(new Rect(area.x, area.y, area.width - 116f, 26f), "LillyCustomXenotype - 유전자 구성");
            Rect statsButtonRect = new Rect(area.xMax - 108f, area.y, 108f, 25f);
            if (Widgets.ButtonText(statsButtonRect, "통계 보기"))
                Find.WindowStack.Add(new XenotypeGeneStatsWindow(mod));
            TooltipHandler.TipRegion(statsButtonRect,
                "현재 선택된 모든 유전자가 변경하는 스탯, 신체 능력, 면역, 욕구, 특성, 능력, 행동 및 기타 효과를 확인합니다. 기본폰을 사용하지 않습니다.");
            Widgets.Label(new Rect(area.x, area.y + 25f, area.width, 22f),
                "왼쪽에서 모드를 선택하면 오른쪽에 해당 모드의 유전자만 표시됩니다.");

            Rect searchRect = new Rect(area.x, area.y + 50f, area.width, 26f);
            string newSearch = Widgets.TextField(searchRect, searchText);
            if (!string.Equals(newSearch, searchText, StringComparison.Ordinal))
            {
                searchText = newSearch;
                modScrollPosition = Vector2.zero;
                geneScrollPosition = Vector2.zero;
            }
            TooltipHandler.TipRegion(searchRect, "유전자 이름, DefName, 설명, 모드 이름 또는 PackageId 검색");

            List<GeneDef> allGenes = DefDatabase<GeneDef>.AllDefsListForReading
                .Where(gene => gene != null)
                .ToList();
            string search = searchText.Trim();
            List<GeneModGroup> groups = BuildModGroups(allGenes, search);
            List<GeneDef> allVisibleGenes = groups
                .SelectMany(group => group.VisibleGenes)
                .OrderBy(gene => GetModName(gene), StringComparer.OrdinalIgnoreCase)
                .ThenBy(gene => gene.label ?? gene.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(gene => gene.defName, StringComparer.Ordinal)
                .ToList();

            List<string> selected = mod.Settings.CustomXenotypeGeneDefNames;
            HashSet<string> selectedNames = new HashSet<string>(selected, StringComparer.Ordinal);
            List<GeneDef> loadedSelectedGenes = allGenes
                .Where(gene => selectedNames.Contains(gene.defName))
                .ToList();
            int loadedSelectedCount = loadedSelectedGenes.Count;
            int unavailableCount = selectedNames.Count - loadedSelectedCount;
            string status = "전체 유전자 " + allGenes.Count + "개  |  검색 결과 " + allVisibleGenes.Count
                + "개  |  선택 " + loadedSelectedCount + "개  |  "
                + FormatBiostatTotals(loadedSelectedGenes);
            if (unavailableCount > 0)
                status += "  |  현재 로드되지 않은 유전자 " + unavailableCount + "개";
            Widgets.Label(new Rect(area.x, area.y + 78f, area.width, 23f), status);

            float columnsY = area.y + 106f;
            float leftWidth = Mathf.Clamp(area.width * 0.28f, 220f, 290f);
            Rect leftColumn = new Rect(area.x, columnsY, leftWidth, area.yMax - columnsY);
            Rect rightColumn = new Rect(leftColumn.xMax + 10f, columnsY,
                Mathf.Max(0f, area.width - leftWidth - 10f), area.yMax - columnsY);

            Widgets.Label(new Rect(leftColumn.x, leftColumn.y, leftColumn.width, 22f), "모드 목록");
            Widgets.Label(new Rect(rightColumn.x, rightColumn.y, rightColumn.width, 22f),
                selectedModKey == AllModsKey ? "유전자 목록 - 모든 모드" : "유전자 목록 - " + GetSelectedModName(groups));

            DrawModList(leftColumn, groups, allGenes.Count, selectedNames);
            DrawGeneList(rightColumn, groups, allVisibleGenes, selected, selectedNames);
        }

        private List<GeneModGroup> BuildModGroups(List<GeneDef> allGenes, string search)
        {
            List<GeneModGroup> result = new List<GeneModGroup>();
            foreach (IGrouping<string, GeneDef> grouping in allGenes.GroupBy(GetModKey, StringComparer.Ordinal))
            {
                List<GeneDef> groupGenes = grouping
                    .OrderBy(gene => gene.label ?? gene.defName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(gene => gene.defName, StringComparer.Ordinal)
                    .ToList();
                GeneDef first = groupGenes[0];
                List<GeneDef> visibleGenes = groupGenes.Where(gene => Matches(gene, search)).ToList();
                if (visibleGenes.Count == 0)
                    continue;

                result.Add(new GeneModGroup
                {
                    Key = grouping.Key,
                    Name = GetModName(first),
                    PackageId = first.modContentPack?.PackageId ?? "Ludeon.Core",
                    AllGenes = groupGenes,
                    VisibleGenes = visibleGenes
                });
            }

            return result.OrderBy(group => group.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.PackageId, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void DrawModList(Rect columnRect, List<GeneModGroup> groups, int totalGeneCount,
            HashSet<string> selectedNames)
        {
            Rect scrollRect = new Rect(columnRect.x, columnRect.y + 24f, columnRect.width,
                Mathf.Max(0f, columnRect.height - 66f));
            float contentHeight = (groups.Count + 1) * ModRowHeight;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref modScrollPosition, viewRect);

            float y = 0f;
            int allSelectedCount = selectedNames.Count(name =>
                DefDatabase<GeneDef>.GetNamedSilentFail(name) != null);
            DrawModRow(new Rect(0f, y, viewRect.width, ModRowHeight), AllModsKey, "모든 모드",
                allSelectedCount, totalGeneCount, "모든 로드된 모드의 유전자를 표시합니다.");
            y += ModRowHeight;

            foreach (GeneModGroup group in groups)
            {
                int selectedCount = group.AllGenes.Count(gene => selectedNames.Contains(gene.defName));
                string tooltip = "PackageId: " + group.PackageId + "\n검색 결과: " + group.VisibleGenes.Count
                    + " / 전체: " + group.AllGenes.Count;
                DrawModRow(new Rect(0f, y, viewRect.width, ModRowHeight), group.Key, group.Name,
                    selectedCount, group.AllGenes.Count, tooltip);
                y += ModRowHeight;
            }

            Widgets.EndScrollView();
        }

        private void DrawModRow(Rect row, string key, string label, int selectedCount,
            int totalCount, string tooltip)
        {
            bool isSelected = string.Equals(selectedModKey, key, StringComparison.Ordinal);
            if (isSelected)
                Widgets.DrawBoxSolid(row, SelectedModBackground);

            if (Widgets.ButtonInvisible(row))
            {
                selectedModKey = key;
                geneScrollPosition = Vector2.zero;
            }

            Rect accent = new Rect(row.x, row.y + 2f, 3f, row.height - 4f);
            if (isSelected)
                Widgets.DrawBoxSolid(accent, ModAccent);
            string countText = " (" + selectedCount + "/" + totalCount + ")";
            Widgets.Label(new Rect(row.x + 7f, row.y + 1f, Mathf.Max(0f, row.width - 14f), row.height - 2f), label + countText);
            TooltipHandler.TipRegion(row, tooltip);
        }

        private void DrawGeneList(Rect columnRect, List<GeneModGroup> groups,
            List<GeneDef> allVisibleGenes, List<string> selected, HashSet<string> selectedNames)
        {
            GeneModGroup selectedGroup = selectedModKey == AllModsKey
                ? null : groups.FirstOrDefault(group => group.Key == selectedModKey);
            List<GeneDef> visibleGenes = selectedModKey == AllModsKey
                ? allVisibleGenes
                : selectedGroup?.VisibleGenes ?? new List<GeneDef>();

            float controlsY = columnRect.y + 24f;
            if (Widgets.ButtonText(new Rect(columnRect.x, controlsY, 112f, 25f), "표시 유전자 선택"))
            {
                foreach (GeneDef gene in visibleGenes)
                    if (selectedNames.Add(gene.defName))
                        selected.Add(gene.defName);
                mod.SaveAndApply();
            }
            if (Widgets.ButtonText(new Rect(columnRect.x + 118f, controlsY, 112f, 25f), "검색 결과 해제"))
            {
                HashSet<string> visibleNames = new HashSet<string>(
                    visibleGenes.Select(gene => gene.defName), StringComparer.Ordinal);
                selected.RemoveAll(visibleNames.Contains);
                selectedNames.ExceptWith(visibleNames);
                mod.SaveAndApply();
            }
            TooltipHandler.TipRegion(new Rect(columnRect.x, controlsY, 230f, 25f),
                "현재 검색 및 모드 범위의 검색 결과 전체를 선택하거나 해제합니다. 표시 필터와 무관합니다.");

            float filterY = controlsY + 30f;
            const float filterGap = 4f;
            float filterWidth = Mathf.Max(0f, (columnRect.width - filterGap * 2f) / 3f);
            if (DrawSelectionFilter(new Rect(columnRect.x, filterY, filterWidth, 22f), FilterAll, "전체"))
                geneScrollPosition = Vector2.zero;
            if (DrawSelectionFilter(new Rect(columnRect.x + filterWidth + filterGap, filterY, filterWidth, 22f),
                FilterSelected, "선택"))
                geneScrollPosition = Vector2.zero;
            if (DrawSelectionFilter(new Rect(columnRect.x + (filterWidth + filterGap) * 2f, filterY,
                Mathf.Max(0f, columnRect.width - (filterWidth + filterGap) * 2f), 22f),
                FilterUnselected, "선택 안함"))
                geneScrollPosition = Vector2.zero;

            List<GeneDef> displayedGenes = visibleGenes
                .Where(gene => MatchesSelectionFilter(selectedNames.Contains(gene.defName))).ToList();
            Rect scrollRect = new Rect(columnRect.x, filterY + 26f, columnRect.width,
                Mathf.Max(0f, columnRect.height - 122f));
            List<GeneCategoryGroup> categoryGroups = BuildGeneCategoryGroups(displayedGenes);
            float contentHeight = 0f;
            foreach (GeneCategoryGroup group in categoryGroups)
            {
                contentHeight += GeneCategoryHeaderHeight;
                if (!IsGeneCategoryCollapsed(group.Key))
                    contentHeight += group.Genes.Count * GeneRowHeight;
            }
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 18f),
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref geneScrollPosition, viewRect);

            if (displayedGenes.Count == 0)
            {
                string emptyMessage = visibleGenes.Count == 0
                    ? "선택한 모드에 검색 결과가 없습니다."
                    : "현재 필터에 표시할 유전자가 없습니다.";
                Widgets.Label(new Rect(8f, 8f, viewRect.width - 16f, 28f), emptyMessage);
            }
            else
            {
                float y = 0f;
                foreach (GeneCategoryGroup group in categoryGroups)
                {
                    bool collapsed = IsGeneCategoryCollapsed(group.Key);
                    int selectedCount = group.Genes.Count(gene => selectedNames.Contains(gene.defName));
                    Rect headerRect = new Rect(0f, y, viewRect.width, GeneCategoryHeaderHeight - 2f);
                    Widgets.DrawBoxSolid(headerRect, new Color(0.13f, 0.25f, 0.31f, 0.96f));
                    string marker = collapsed ? "▶" : "▼";
                    Widgets.Label(new Rect(headerRect.x + 7f, headerRect.y + 1f,
                        Mathf.Max(0f, headerRect.width - 14f), headerRect.height - 2f),
                        marker + "  " + group.Label
                        + "  (선택 " + selectedCount + "/" + group.Genes.Count + ")");
                    if (Widgets.ButtonInvisible(headerRect))
                    {
                        collapsedGeneCategories[group.Key] = !collapsed;
                        geneScrollPosition = Vector2.zero;
                        collapsed = !collapsed;
                    }
                    TooltipHandler.TipRegion(headerRect, "유전자 분류: " + group.Label
                        + "\n검색 결과: " + group.Genes.Count + "개  |  선택: " + selectedCount + "개");
                    y += GeneCategoryHeaderHeight;

                    if (collapsed)
                        continue;

                    foreach (GeneDef gene in group.Genes)
                    {
                        Rect row = new Rect(0f, y, viewRect.width, GeneRowHeight);
                        bool enabled = selectedNames.Contains(gene.defName);
                        string label = (gene.label ?? gene.defName).CapitalizeFirst()
                            + " [" + gene.defName + "]";

                        // Keep the checkbox at the left of the gene name, and reserve a right column for biostats.
                        Widgets.Checkbox(row.x + 2f, row.y + 1f, ref enabled, 24f);
                        if (LillyIcon != null)
                            GUI.DrawTexture(new Rect(row.x + 30f, row.y + 3f, 19f, 19f), LillyIcon);
                        float biostatWidth = Mathf.Min(300f, Mathf.Max(190f, row.width * 0.43f));
                        Rect labelRect = new Rect(row.x + 54f, row.y,
                            Mathf.Max(0f, row.width - 54f - biostatWidth - 8f), row.height);
                        Rect biostatRect = new Rect(labelRect.xMax + 8f, row.y, biostatWidth, row.height);
                        Widgets.Label(labelRect, label);
                        Widgets.Label(biostatRect, FormatGeneBiostats(gene));
                        if (Widgets.ButtonInvisible(labelRect))
                            enabled = !enabled;

                        bool changed = false;
                        if (enabled && selectedNames.Add(gene.defName))
                        {
                            selected.Add(gene.defName);
                            changed = true;
                        }
                        else if (!enabled && selectedNames.Remove(gene.defName))
                        {
                            selected.RemoveAll(name => name == gene.defName);
                            changed = true;
                        }

                        string sourceMod = GetModName(gene);
                        TooltipHandler.TipRegion(row, gene.LabelCap.ToString() + "\n분류: " + group.Label
                            + "\nDefName: " + gene.defName
                            + "\n" + FormatGeneBiostats(gene)
                            + "\nbiostatCpx: " + ReadBiostat(gene, BiostatCpxField)
                            + " | biostatMet: " + ReadBiostat(gene, BiostatMetField)
                            + " | biostatArc: " + ReadBiostat(gene, BiostatArcField)
                            + "\n모드: " + sourceMod
                            + "\nPackageId: " + (gene.modContentPack?.PackageId ?? "Ludeon.Core")
                            + (string.IsNullOrWhiteSpace(gene.description) ? "" : "\n\n" + gene.description));

                        if (changed)
                            mod.SaveAndApply();
                        y += GeneRowHeight;
                    }
                }
            }

            Widgets.EndScrollView();
        }

        private bool DrawSelectionFilter(Rect rect, int filter, string label)
        {
            string buttonLabel = geneSelectionFilter == filter ? "● " + label : label;
            if (!Widgets.ButtonText(rect, buttonLabel) || geneSelectionFilter == filter)
                return false;
            geneSelectionFilter = filter;
            return true;
        }

        private bool MatchesSelectionFilter(bool selected)
        {
            return geneSelectionFilter == FilterAll
                || (geneSelectionFilter == FilterSelected && selected)
                || (geneSelectionFilter == FilterUnselected && !selected);
        }

        private static string FormatGeneBiostats(GeneDef gene)
        {
            return "복잡도 " + ReadBiostat(gene, BiostatCpxField)
                + " · 대사 " + FormatSignedBiostat(ReadBiostat(gene, BiostatMetField))
                + " · 초자연 " + ReadBiostat(gene, BiostatArcField);
        }

        private static string FormatBiostatTotals(IEnumerable<GeneDef> genes)
        {
            long complexityTotal = 0;
            long metabolismTotal = 0;
            long architeTotal = 0;
            foreach (GeneDef gene in genes)
            {
                complexityTotal += ReadBiostat(gene, BiostatCpxField);
                metabolismTotal += ReadBiostat(gene, BiostatMetField);
                architeTotal += ReadBiostat(gene, BiostatArcField);
            }

            return "합계 복잡도 " + complexityTotal
                + " · 대사 효율 " + FormatSignedBiostat(metabolismTotal)
                + " · 초자연적 능력 " + architeTotal;
        }

        private static string FormatSignedBiostat(long value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        private static int ReadBiostat(GeneDef gene, FieldInfo field)
        {
            if (gene == null || field == null)
                return 0;

            object value = field.GetValue(gene);
            return value is int number ? number : 0;
        }

        private static List<GeneCategoryGroup> BuildGeneCategoryGroups(List<GeneDef> genes)
        {
            return genes.GroupBy(gene => gene.displayCategory?.defName ?? "__Uncategorized__", StringComparer.Ordinal)
                .Select(group =>
                {
                    GeneCategoryDef category = group.First().displayCategory;
                    return new GeneCategoryGroup
                    {
                        Key = group.Key,
                        Label = category?.LabelCap.ToString() ?? "기타",
                        DisplayPriority = category?.displayPriorityInXenotype ?? float.MinValue,
                        Genes = group
                            .OrderBy(gene => gene.displayOrderInCategory)
                            .ThenBy(gene => gene.label ?? gene.defName, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(gene => gene.defName, StringComparer.Ordinal)
                            .ToList()
                    };
                })
                .OrderByDescending(group => group.DisplayPriority)
                .ThenBy(group => group.Label, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private bool IsGeneCategoryCollapsed(string categoryKey)
        {
            return collapsedGeneCategories.TryGetValue(categoryKey, out bool collapsed) && collapsed;
        }

        private string GetSelectedModName(List<GeneModGroup> groups)
        {
            GeneModGroup selectedGroup = groups.FirstOrDefault(group => group.Key == selectedModKey);
            return selectedGroup?.Name ?? "검색 결과 없음";
        }

        private static string GetModKey(GeneDef gene)
        {
            return gene.modContentPack?.PackageId ?? "Ludeon.Core";
        }

        private static string GetModName(GeneDef gene)
        {
            return gene.modContentPack?.Name ?? "Core";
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
                || Contains(gene.modContentPack?.PackageId, search)
                || Contains(gene.displayCategory?.LabelCap.ToString(), search)
                || Contains(gene.displayCategory?.defName, search);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
