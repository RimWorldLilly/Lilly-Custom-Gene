using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.CustomGene.Compatibility;
using Lilly.CustomGene.Settings;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    public sealed class FixedPawnGeneSettingsWindow : Window
    {
        private const string AllModsKey = "__ALL_MODS__";
        private const float ModHeaderHeight = 24f;
        private const float RowHeight = 25f;
        private static readonly Color ModHeaderBackground = new Color(0.15f, 0.28f, 0.35f, 0.96f);
        private static readonly Color ModHeaderAccent = new Color(0.35f, 0.72f, 0.78f, 1f);
        private static readonly Color SelectedRowBackground = new Color(0.16f, 0.33f, 0.37f, 0.9f);
        private static readonly Color PaneBackground = new Color(0.08f, 0.09f, 0.1f, 0.45f);

        private sealed class GeneModSource
        {
            public string Key;
            public string Label;
            public List<GeneDef> Genes;
        }

        private readonly LillyCustomGeneMod mod;
        private readonly List<Def> fixedPawnDefs;
        private readonly List<GeneDef> geneDefs;
        private readonly List<XenotypeDef> xenotypeDefs;
        private readonly List<GeneModSource> geneModSources;
        private readonly Dictionary<string, bool> collapsedPawnMods =
            new Dictionary<string, bool>(StringComparer.Ordinal);

        private Def selectedFixedPawnDef;
        private string selectedGeneModKey = AllModsKey;
        private string pawnSearch = "";
        private string modSearch = "";
        private string geneSearch = "";
        private Vector2 pawnScrollPosition;
        private Vector2 modScrollPosition;
        private Vector2 geneScrollPosition;

        public FixedPawnGeneSettingsWindow(LillyCustomGeneMod mod)
        {
            this.mod = mod;
            FixedPawnGenerateIntegration.TryInitialize();
            fixedPawnDefs = FixedPawnGenerateIntegration.GetFixedPawnDefs()
                .OrderBy(GetModLabel, StringComparer.OrdinalIgnoreCase)
                .ThenBy(GetModKey, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.defName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            geneDefs = DefDatabase<GeneDef>.AllDefsListForReading.ToList();
            xenotypeDefs = DefDatabase<XenotypeDef>.AllDefsListForReading.ToList();
            geneModSources = geneDefs
                .GroupBy(GetModKey, StringComparer.Ordinal)
                .Select(group => new GeneModSource
                {
                    Key = group.Key,
                    Label = GetModLabel(group.First()),
                    Genes = group.OrderBy(x => x.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x.defName, StringComparer.Ordinal).ToList()
                })
                .OrderBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();
            selectedFixedPawnDef = fixedPawnDefs.FirstOrDefault();

            doCloseX = true;
            doCloseButton = false;
            draggable = false;
            resizeable = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(1320f, global::Verse.UI.screenWidth - 60f),
            Mathf.Min(840f, global::Verse.UI.screenHeight - 60f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(9f);
            Widgets.Label(new Rect(area.x, area.y, area.width, 25f),
                "Fixed Pawn Generate 개별 폰 유전자 설정");
            Widgets.Label(new Rect(area.x, area.y + 24f, area.width, 34f),
                "좌측에서 고정 폰을 선택하고, 가운데에서 유전자 모드를 선택하면 우측에 해당 모드의 유전자가 표시됩니다.");

            float contentY = area.y + 61f;
            float contentHeight = area.height - 105f;
            const float gap = 8f;
            float usableWidth = area.width - gap * 2f;
            float leftWidth = usableWidth * 0.30f;
            float middleWidth = usableWidth * 0.22f;
            float rightWidth = usableWidth - leftWidth - middleWidth;

            Rect leftRect = new Rect(area.x, contentY, leftWidth, contentHeight);
            Rect middleRect = new Rect(leftRect.xMax + gap, contentY, middleWidth, contentHeight);
            Rect rightRect = new Rect(middleRect.xMax + gap, contentY, rightWidth, contentHeight);

            DrawFixedPawnSelector(leftRect);
            DrawGeneModSelector(middleRect);
            DrawSelectedPawnSettings(rightRect);

            Widgets.Label(new Rect(area.x, area.yMax - 34f, area.width, 26f),
                "주의: 이미 생성되어 Fixed Pawn Generate가 보관 중인 고유 폰은 자동 재생성되지 않습니다. 변경 사항은 다음 생성부터 반영됩니다.");
        }

        private void DrawFixedPawnSelector(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PaneBackground);
            Rect inner = rect.ContractedBy(7f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 23f),
                "고정 폰 목록 (" + fixedPawnDefs.Count + ")");
            Rect searchRect = new Rect(inner.x, inner.y + 25f, inner.width, 25f);
            pawnSearch = Widgets.TextField(searchRect, pawnSearch);
            TooltipHandler.TipRegion(searchRect, "DefName, 표시 이름, PawnKind, 모드 이름 또는 PackageId 검색");

            List<Def> visible = fixedPawnDefs.Where(MatchesPawnSearch).ToList();
            Widgets.Label(new Rect(inner.x, inner.y + 52f, inner.width, 20f),
                "검색 결과 " + visible.Count + "개");

            List<IGrouping<string, Def>> groups = visible
                .GroupBy(GetModKey, StringComparer.Ordinal).ToList();
            float contentHeight = 0f;
            foreach (IGrouping<string, Def> group in groups)
            {
                contentHeight += ModHeaderHeight;
                if (IsPawnModExpanded(group.Key))
                    contentHeight += group.Count() * RowHeight;
            }

            Rect scrollRect = new Rect(inner.x, inner.y + 75f, inner.width, inner.height - 75f);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 18f),
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref pawnScrollPosition, viewRect);

            float y = 0f;
            foreach (IGrouping<string, Def> group in groups)
            {
                Def first = group.First();
                Rect header = new Rect(0f, y, viewRect.width, ModHeaderHeight);
                bool expanded = IsPawnModExpanded(group.Key);
                DrawModHeader(header, GetModLabel(first), expanded, group.Count());
                if (Widgets.ButtonInvisible(header))
                    collapsedPawnMods[group.Key] = expanded;
                y += ModHeaderHeight;

                if (!expanded)
                    continue;

                foreach (Def fixedPawnDef in group)
                {
                    Rect row = new Rect(0f, y, viewRect.width, RowHeight);
                    bool selected = selectedFixedPawnDef == fixedPawnDef;
                    if (selected)
                        Widgets.DrawBoxSolid(row, SelectedRowBackground);

                    if (Widgets.ButtonInvisible(row))
                    {
                        selectedFixedPawnDef = fixedPawnDef;
                        geneScrollPosition = Vector2.zero;
                    }

                    string pawnKindName = FixedPawnGenerateIntegration.GetPawnKind(fixedPawnDef)?.defName;
                    string label = string.IsNullOrWhiteSpace(fixedPawnDef.label)
                        ? fixedPawnDef.defName
                        : fixedPawnDef.LabelCap.ToString();
                    Widgets.Label(new Rect(row.x + 7f, row.y + 1f,
                        row.width - 12f, row.height - 2f),
                        label + (string.IsNullOrEmpty(pawnKindName) ? "" : " [" + pawnKindName + "]"));
                    TooltipHandler.TipRegion(row,
                        "DefName: " + fixedPawnDef.defName + "\n모드: " + GetModLabel(fixedPawnDef)
                        + "\nPackageId: " + GetModKey(fixedPawnDef)
                        + "\nPawnKind: " + (pawnKindName ?? "미지정"));
                    y += RowHeight;
                }
            }

            Widgets.EndScrollView();
        }

        private bool IsPawnModExpanded(string modKey)
        {
            return !collapsedPawnMods.TryGetValue(modKey, out bool collapsed) || !collapsed;
        }

        private void DrawGeneModSelector(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PaneBackground);
            Rect inner = rect.ContractedBy(7f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 23f),
                "유전자 제공 모드 (" + geneModSources.Count + ")");
            Rect searchRect = new Rect(inner.x, inner.y + 25f, inner.width, 25f);
            modSearch = Widgets.TextField(searchRect, modSearch);
            TooltipHandler.TipRegion(searchRect, "모드 이름 또는 PackageId 검색");
            Widgets.Label(new Rect(inner.x, inner.y + 52f, inner.width, 20f),
                "전체 또는 특정 모드 선택");

            List<GeneModSource> visibleSources = geneModSources.Where(MatchesModSearch).ToList();
            Rect scrollRect = new Rect(inner.x, inner.y + 75f, inner.width, inner.height - 75f);
            float contentHeight = RowHeight * (visibleSources.Count + 1);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 18f),
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref modScrollPosition, viewRect);

            float y = 0f;
            DrawSourceModRow(new Rect(0f, y, viewRect.width, RowHeight),
                AllModsKey, "전체 모드 표시", geneDefs.Count,
                GetSelectedGeneCount(geneDefs), selectedGeneModKey == AllModsKey);
            y += RowHeight;

            foreach (GeneModSource source in visibleSources)
            {
                DrawSourceModRow(new Rect(0f, y, viewRect.width, RowHeight),
                    source.Key, source.Label, source.Genes.Count,
                    GetSelectedGeneCount(source.Genes), selectedGeneModKey == source.Key);
                y += RowHeight;
            }

            Widgets.EndScrollView();
        }

        private void DrawSourceModRow(Rect row, string modKey, string label,
            int totalCount, int selectedCount, bool selected)
        {
            if (selected)
                Widgets.DrawBoxSolid(row, SelectedRowBackground);
            else if (Mouse.IsOver(row))
                Widgets.DrawBoxSolid(row, new Color(0.3f, 0.34f, 0.36f, 0.3f));

            if (Widgets.ButtonInvisible(row))
            {
                selectedGeneModKey = modKey;
                geneScrollPosition = Vector2.zero;
            }

            string countText = selectedCount > 0
                ? " (" + selectedCount + "/" + totalCount + ")"
                : " (" + totalCount + ")";
            Widgets.Label(new Rect(row.x + 7f, row.y + 1f,
                row.width - 12f, row.height - 2f), label + countText);
            TooltipHandler.TipRegion(row, label + "\nPackageId: " + modKey
                + "\n유전자 " + totalCount + "개 / 현재 폰 선택 " + selectedCount + "개");
        }

        private void DrawSelectedPawnSettings(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PaneBackground);
            Rect inner = rect.ContractedBy(8f);

            if (selectedFixedPawnDef == null)
            {
                Widgets.Label(new Rect(inner.x, inner.y, inner.width, 40f),
                    "Fixed Pawn Generate에서 사용 가능한 FixedPawnDef를 찾지 못했습니다.");
                return;
            }

            FixedPawnGeneSetting setting = mod.Settings.GetFixedPawnGeneSetting(
                selectedFixedPawnDef.defName, false);
            XenotypeDef originalXenotype = FixedPawnGenerateIntegration.GetOriginalXenotype(selectedFixedPawnDef);
            string originalCustomXenotype = FixedPawnGenerateIntegration.GetOriginalCustomXenotypeName(selectedFixedPawnDef);
            PawnKindDef pawnKind = FixedPawnGenerateIntegration.GetPawnKind(selectedFixedPawnDef);

            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 27f),
                selectedFixedPawnDef.defName);
            Widgets.Label(new Rect(inner.x, inner.y + 25f, inner.width, 24f),
                "PawnKind: " + (pawnKind?.defName ?? "미지정")
                + "    |    모드: " + GetModLabel(selectedFixedPawnDef));

            float y = inner.y + 54f;
            Widgets.DrawLineHorizontal(inner.x, y, inner.width);
            y += 8f;

            bool useXenotypeOverride = setting?.OverrideXenotype ?? false;
            bool previousOverride = useXenotypeOverride;
            Widgets.CheckboxLabeled(new Rect(inner.x, y, inner.width, 27f),
                "이 FixedPawnDef의 유전자형 덮어쓰기", ref useXenotypeOverride);
            if (useXenotypeOverride != previousOverride)
            {
                FixedPawnGeneSetting changed = mod.Settings.GetFixedPawnGeneSetting(
                    selectedFixedPawnDef.defName, true);
                changed.OverrideXenotype = useXenotypeOverride;
                if (useXenotypeOverride && changed.XenotypeDefName == null)
                    changed.XenotypeDefName = originalXenotype?.defName ?? "";
                mod.SaveSettingsOnly();
            }
            y += 29f;

            string selectedXenotypeName = setting?.XenotypeDefName;
            string selectedXenotypeLabel = string.IsNullOrWhiteSpace(selectedXenotypeName)
                ? "없음 (FixedPawnDef의 기존 유전자형/커스텀 유전자형 해제)"
                : DefDatabase<XenotypeDef>.GetNamedSilentFail(selectedXenotypeName)?.LabelCap.ToString()
                    ?? selectedXenotypeName;

            Rect xenotypeButton = new Rect(inner.x, y, inner.width, 28f);
            if (Widgets.ButtonText(xenotypeButton,
                useXenotypeOverride
                    ? "유전자형 선택: " + selectedXenotypeLabel
                    : "유전자형: 원본 Def 설정 사용"))
            {
                if (useXenotypeOverride)
                    OpenXenotypeMenu();
                else
                    Messages.Message("먼저 '유전자형 덮어쓰기'를 체크하세요.",
                        MessageTypeDefOf.RejectInput, false);
            }
            TooltipHandler.TipRegion(xenotypeButton,
                "덮어쓰기를 켜면 FixedPawnDef의 xenotype 및 customXenotype보다 이 선택이 우선합니다.");
            y += 32f;

            if (!useXenotypeOverride)
            {
                string originalLabel = originalXenotype?.LabelCap.ToString()
                    ?? (string.IsNullOrWhiteSpace(originalCustomXenotype)
                        ? "지정되지 않음"
                        : "커스텀: " + originalCustomXenotype);
                Widgets.Label(new Rect(inner.x + 4f, y, inner.width - 8f, 22f),
                    "원본 Def 유전자형: " + originalLabel);
            }
            else if (!ModsConfig.BiotechActive)
            {
                Widgets.Label(new Rect(inner.x + 4f, y, inner.width - 8f, 22f),
                    "유전자형 설정을 적용하려면 Biotech DLC가 필요합니다.");
            }
            y += 25f;

            Widgets.DrawLineHorizontal(inner.x, y, inner.width);
            y += 7f;

            int selectedGeneCount = setting?.GeneDefNames?.Count(name =>
                DefDatabase<GeneDef>.GetNamedSilentFail(name) != null) ?? 0;
            string sourceName = selectedGeneModKey == AllModsKey
                ? "전체 모드 표시"
                : geneModSources.FirstOrDefault(x => x.Key == selectedGeneModKey)?.Label ?? "선택 모드";
            Widgets.Label(new Rect(inner.x, y, inner.width, 24f),
                "추가 유전자 (Xenogene으로 부여)  |  " + sourceName
                + "  |  전체 선택 " + selectedGeneCount + "개");
            y += 25f;

            if (!ModsConfig.BiotechActive)
            {
                Widgets.Label(new Rect(inner.x, y, inner.width, 40f),
                    "추가 유전자 설정에는 Biotech DLC가 필요합니다.");
                return;
            }

            Rect searchRect = new Rect(inner.x, y, inner.width, 25f);
            geneSearch = Widgets.TextField(searchRect, geneSearch);
            TooltipHandler.TipRegion(searchRect, "유전자 이름, DefName, 설명, 모드 이름 또는 PackageId 검색");
            y += 28f;

            List<GeneDef> visibleGenes = GetVisibleGenes();
            Widgets.Label(new Rect(inner.x, y, inner.width, 20f),
                "검색 결과 " + visibleGenes.Count + "개");
            y += 21f;

            float buttonGap = 6f;
            float buttonWidth = (inner.width - buttonGap) / 2f;
            if (Widgets.ButtonText(new Rect(inner.x, y, buttonWidth, 24f), "검색 결과 모두 선택"))
            {
                FixedPawnGeneSetting changed = mod.Settings.GetFixedPawnGeneSetting(
                    selectedFixedPawnDef.defName, true);
                foreach (GeneDef gene in visibleGenes)
                    if (!changed.GeneDefNames.Contains(gene.defName))
                        changed.GeneDefNames.Add(gene.defName);
                mod.SaveSettingsOnly();
            }
            if (Widgets.ButtonText(new Rect(inner.x + buttonWidth + buttonGap, y,
                buttonWidth, 24f), "검색 결과 모두 해제"))
            {
                HashSet<string> visibleNames = new HashSet<string>(
                    visibleGenes.Select(g => g.defName), StringComparer.Ordinal);
                FixedPawnGeneSetting changed = mod.Settings.GetFixedPawnGeneSetting(
                    selectedFixedPawnDef.defName, true);
                changed.GeneDefNames.RemoveAll(visibleNames.Contains);
                mod.SaveSettingsOnly();
            }
            y += 28f;

            bool showModHeaders = selectedGeneModKey == AllModsKey;
            List<IGrouping<string, GeneDef>> geneGroups = showModHeaders
                ? visibleGenes.GroupBy(GetModKey, StringComparer.Ordinal).ToList()
                : new List<IGrouping<string, GeneDef>>();
            float geneContentHeight = visibleGenes.Count * RowHeight
                + (showModHeaders ? geneGroups.Count * ModHeaderHeight : 0f);
            Rect geneScrollRect = new Rect(inner.x, y, inner.width, inner.yMax - y);
            Rect geneViewRect = new Rect(0f, 0f, Mathf.Max(0f, geneScrollRect.width - 18f),
                Mathf.Max(geneScrollRect.height, geneContentHeight));
            Widgets.BeginScrollView(geneScrollRect, ref geneScrollPosition, geneViewRect);

            float geneY = 0f;
            if (showModHeaders)
            {
                foreach (IGrouping<string, GeneDef> group in geneGroups)
                {
                    DrawModHeader(new Rect(0f, geneY, geneViewRect.width, ModHeaderHeight),
                        GetModLabel(group.First()), true, group.Count());
                    geneY += ModHeaderHeight;
                    foreach (GeneDef gene in group)
                        DrawGeneCheckboxRow(gene, geneViewRect.width, ref geneY);
                }
            }
            else
            {
                foreach (GeneDef gene in visibleGenes)
                    DrawGeneCheckboxRow(gene, geneViewRect.width, ref geneY);
            }

            Widgets.EndScrollView();
        }

        private void DrawGeneCheckboxRow(GeneDef gene, float viewWidth, ref float geneY)
        {
            Rect row = new Rect(0f, geneY, viewWidth, RowHeight);
            FixedPawnGeneSetting currentSetting = mod.Settings.GetFixedPawnGeneSetting(
                selectedFixedPawnDef.defName, false);
            bool enabled = currentSetting?.GeneDefNames?.Contains(gene.defName) ?? false;
            bool before = enabled;
            Widgets.Checkbox(row.x + 2f, row.y + 1f, ref enabled, 24f);
            Rect labelRect = new Rect(row.x + 31f, row.y, row.width - 35f, row.height);
            if (Widgets.ButtonInvisible(labelRect))
                enabled = !enabled;

            Widgets.Label(labelRect, gene.LabelCap.ToString() + "  [" + gene.defName + "]");
            TooltipHandler.TipRegion(row,
                "DefName: " + gene.defName + "\\n모드: " + GetModLabel(gene)
                + "\\nPackageId: " + GetModKey(gene)
                + "\\n설명: " + gene.description);

            if (enabled != before)
            {
                FixedPawnGeneSetting changed = mod.Settings.GetFixedPawnGeneSetting(
                    selectedFixedPawnDef.defName, true);
                if (enabled)
                {
                    if (!changed.GeneDefNames.Contains(gene.defName))
                        changed.GeneDefNames.Add(gene.defName);
                }
                else
                {
                    changed.GeneDefNames.RemoveAll(name => name == gene.defName);
                }
                mod.SaveSettingsOnly();
            }

            geneY += RowHeight;
        }

        private List<GeneDef> GetVisibleGenes()
        {
            IEnumerable<GeneDef> query = geneDefs;
            if (selectedGeneModKey != AllModsKey)
                query = query.Where(x => string.Equals(GetModKey(x), selectedGeneModKey, StringComparison.Ordinal));

            return query.Where(MatchesGeneSearch)
                .OrderBy(GetModLabel, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.defName, StringComparer.Ordinal)
                .ToList();
        }

        private int GetSelectedGeneCount(IEnumerable<GeneDef> genes)
        {
            if (selectedFixedPawnDef == null)
                return 0;

            HashSet<string> selected = new HashSet<string>(
                mod.Settings.GetFixedPawnGeneSetting(selectedFixedPawnDef.defName, false)?.GeneDefNames
                    ?? new List<string>(), StringComparer.Ordinal);
            return genes.Count(x => selected.Contains(x.defName));
        }

        private void OpenXenotypeMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption("유전자형 없음 (원본/커스텀 유전자형 해제)", () =>
                    SetXenotypeOverride(""))
            };

            foreach (XenotypeDef xenotype in xenotypeDefs
                .OrderBy(x => x.modContentPack?.Name ?? "Core", StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                XenotypeDef captured = xenotype;
                options.Add(new FloatMenuOption(
                    captured.LabelCap.ToString() + " [" + captured.defName + "]",
                    () => SetXenotypeOverride(captured.defName)));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SetXenotypeOverride(string xenotypeDefName)
        {
            FixedPawnGeneSetting setting = mod.Settings.GetFixedPawnGeneSetting(
                selectedFixedPawnDef.defName, true);
            setting.OverrideXenotype = true;
            setting.XenotypeDefName = xenotypeDefName ?? "";
            mod.SaveSettingsOnly();
        }

        private bool MatchesPawnSearch(Def def)
        {
            string search = pawnSearch?.Trim() ?? "";
            if (search.Length == 0)
                return true;

            PawnKindDef kind = FixedPawnGenerateIntegration.GetPawnKind(def);
            return Contains(def.defName, search)
                || Contains(def.label, search)
                || Contains(kind?.defName, search)
                || Contains(kind?.label, search)
                || Contains(GetModLabel(def), search)
                || Contains(GetModKey(def), search);
        }

        private bool MatchesModSearch(GeneModSource source)
        {
            string search = modSearch?.Trim() ?? "";
            return search.Length == 0
                || Contains(source.Label, search)
                || Contains(source.Key, search);
        }

        private bool MatchesGeneSearch(GeneDef gene)
        {
            string search = geneSearch?.Trim() ?? "";
            if (search.Length == 0)
                return true;

            return Contains(gene.defName, search)
                || Contains(gene.label, search)
                || Contains(gene.description, search)
                || Contains(GetModLabel(gene), search)
                || Contains(GetModKey(gene), search);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetModKey(Def def)
        {
            return def?.modContentPack?.PackageId ?? "Ludeon.Core";
        }

        private static string GetModLabel(Def def)
        {
            return def?.modContentPack?.Name ?? "Core";
        }

        private static void DrawModHeader(Rect rect, string modName, bool expanded, int itemCount)
        {
            Widgets.DrawBoxSolid(rect, ModHeaderBackground);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 4f, rect.height), ModHeaderAccent);

            Color previous = GUI.color;
            GUI.color = new Color(0.88f, 0.96f, 0.98f, 1f);
            string marker = expanded ? "▼ " : "▶ ";
            Widgets.Label(new Rect(rect.x + 10f, rect.y + 1f,
                rect.width - 14f, rect.height - 2f),
                marker + modName + " (" + itemCount + ")");
            GUI.color = previous;
        }

        public override void PreClose()
        {
            mod.SaveSettingsOnly();
            base.PreClose();
        }
    }
}