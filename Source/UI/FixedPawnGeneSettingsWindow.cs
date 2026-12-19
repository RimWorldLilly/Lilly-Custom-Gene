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
    /// <summary>
    /// Selects XenotypeDefs and additional GeneDefs for individual loaded FixedPawnDefs.
    /// Abstract XML parent templates are not shown because Fixed Pawn Generate's DefDatabase
    /// exposes only resolved, concrete FixedPawnDef definitions.
    /// </summary>
    public sealed class FixedPawnGeneSettingsWindow : Window
    {
        private const float ModHeaderHeight = 23f;
        private const float RowHeight = 25f;
        private static readonly Color ModHeaderBackground = new Color(0.15f, 0.28f, 0.35f, 0.96f);
        private static readonly Color ModHeaderAccent = new Color(0.35f, 0.72f, 0.78f, 1f);
        private static readonly Color SelectedRowBackground = new Color(0.16f, 0.33f, 0.37f, 0.9f);

        private readonly LillyCustomGeneMod mod;
        private readonly List<Def> fixedPawnDefs;
        private readonly List<GeneDef> geneDefs;
        private readonly List<XenotypeDef> xenotypeDefs;
        private Def selectedFixedPawnDef;
        private string pawnSearch = "";
        private string geneSearch = "";
        private Vector2 pawnScrollPosition;
        private Vector2 geneScrollPosition;

        public FixedPawnGeneSettingsWindow(LillyCustomGeneMod mod)
        {
            this.mod = mod;
            FixedPawnGenerateIntegration.TryInitialize();
            fixedPawnDefs = FixedPawnGenerateIntegration.GetFixedPawnDefs();
            geneDefs = DefDatabase<GeneDef>.AllDefsListForReading.ToList();
            xenotypeDefs = DefDatabase<XenotypeDef>.AllDefsListForReading.ToList();
            selectedFixedPawnDef = fixedPawnDefs.FirstOrDefault();

            doCloseX = true;
            doCloseButton = false;
            draggable = false;
            resizeable = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(1180f, global::Verse.UI.screenWidth - 60f),
            Mathf.Min(820f, global::Verse.UI.screenHeight - 60f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(9f);
            Widgets.Label(new Rect(area.x, area.y, area.width, 26f),
                "Fixed Pawn Generate 개별 폰 유전자 설정");
            Widgets.Label(new Rect(area.x, area.y + 25f, area.width, 35f),
                "왼쪽에서 FixedPawnDef를 선택한 뒤, 오른쪽에서 해당 폰의 유전자형과 추가 유전자를 설정합니다. 설정은 새로 생성되는 고정 폰에 적용됩니다.");

            float contentY = area.y + 63f;
            float contentHeight = area.height - 108f;
            float leftWidth = area.width * 0.34f;
            Rect leftRect = new Rect(area.x, contentY, leftWidth, contentHeight);
            Rect rightRect = new Rect(leftRect.xMax + 10f, contentY,
                area.width - leftWidth - 10f, contentHeight);

            DrawFixedPawnSelector(leftRect);
            DrawSelectedPawnSettings(rightRect);

            Widgets.Label(new Rect(area.x, area.yMax - 36f, area.width, 28f),
                "주의: 이미 생성되어 Fixed Pawn Generate가 보관 중인 고유 폰은 자동 재생성되지 않습니다. 변경 사항은 다음 생성부터 반영됩니다.");
        }

        private void DrawFixedPawnSelector(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.08f, 0.09f, 0.1f, 0.45f));
            Rect inner = rect.ContractedBy(7f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f),
                "FixedPawnDef 목록 (" + fixedPawnDefs.Count + ")");
            Rect searchRect = new Rect(inner.x, inner.y + 26f, inner.width, 26f);
            pawnSearch = Widgets.TextField(searchRect, pawnSearch);
            TooltipHandler.TipRegion(searchRect, "DefName, 표시 이름, PawnKind, 모드 이름 또는 PackageId 검색");

            List<Def> visible = fixedPawnDefs.Where(MatchesPawnSearch).ToList();
            Widgets.Label(new Rect(inner.x, inner.y + 54f, inner.width, 22f),
                "검색 결과 " + visible.Count + "개");

            Rect scrollRect = new Rect(inner.x, inner.y + 80f, inner.width,
                inner.height - 80f);
            int groupCount = visible.Select(GetModName).Distinct(StringComparer.Ordinal).Count();
            float contentHeight = visible.Count * RowHeight + groupCount * ModHeaderHeight;
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 18f,
                Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref pawnScrollPosition, viewRect);

            float y = 0f;
            string previousMod = null;
            foreach (Def fixedPawnDef in visible)
            {
                string modName = GetModName(fixedPawnDef);
                if (!string.Equals(previousMod, modName, StringComparison.Ordinal))
                {
                    DrawModHeader(new Rect(0f, y, viewRect.width, ModHeaderHeight), modName);
                    y += ModHeaderHeight;
                    previousMod = modName;
                }

                Rect row = new Rect(0f, y, viewRect.width, RowHeight);
                bool selected = selectedFixedPawnDef == fixedPawnDef;
                if (selected)
                    Widgets.DrawBoxSolid(row, SelectedRowBackground);
                if (Widgets.ButtonInvisible(row))
                {
                    selectedFixedPawnDef = fixedPawnDef;
                    geneScrollPosition = Vector2.zero;
                    geneSearch = "";
                }

                string pawnKindName = FixedPawnGenerateIntegration.GetPawnKind(fixedPawnDef)?.defName;
                string label = string.IsNullOrWhiteSpace(fixedPawnDef.label)
                    ? fixedPawnDef.defName
                    : fixedPawnDef.LabelCap.ToString();
                Widgets.Label(new Rect(row.x + 7f, row.y + 1f, row.width - 12f, row.height - 2f),
                    label + (string.IsNullOrEmpty(pawnKindName) ? "" : "  [" + pawnKindName + "]"));
                TooltipHandler.TipRegion(row,
                    "DefName: " + fixedPawnDef.defName + "\n모드: " + modName
                    + "\nPawnKind: " + (pawnKindName ?? "미지정"));
                y += RowHeight;
            }

            Widgets.EndScrollView();
        }

        private void DrawSelectedPawnSettings(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.08f, 0.09f, 0.1f, 0.45f));
            Rect inner = rect.ContractedBy(8f);

            if (selectedFixedPawnDef == null)
            {
                Widgets.Label(new Rect(inner.x, inner.y, inner.width, 40f),
                    fixedPawnDefs.Count == 0
                        ? "Fixed Pawn Generate에서 사용 가능한 FixedPawnDef를 찾지 못했습니다."
                        : "왼쪽에서 FixedPawnDef를 선택하세요.");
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
                + "    |    모드: " + GetModName(selectedFixedPawnDef));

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
            Widgets.Label(new Rect(inner.x, y, inner.width, 24f),
                "추가 유전자 (Xenogene으로 부여)  |  선택 " + selectedGeneCount + "개");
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

            List<GeneDef> visibleGenes = geneDefs.Where(MatchesGeneSearch)
                .OrderBy(GetModName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.defName, StringComparer.Ordinal)
                .ToList();
            Widgets.Label(new Rect(inner.x, y, inner.width, 20f),
                "검색 결과 " + visibleGenes.Count + "개");
            y += 21f;

            if (Widgets.ButtonText(new Rect(inner.x, y, 112f, 24f), "검색 결과 모두 선택"))
            {
                FixedPawnGeneSetting changed = mod.Settings.GetFixedPawnGeneSetting(
                    selectedFixedPawnDef.defName, true);
                foreach (GeneDef gene in visibleGenes)
                    if (!changed.GeneDefNames.Contains(gene.defName))
                        changed.GeneDefNames.Add(gene.defName);
                mod.SaveSettingsOnly();
            }
            if (Widgets.ButtonText(new Rect(inner.x + 118f, y, 112f, 24f), "검색 결과 모두 해제"))
            {
                HashSet<string> visibleNames = new HashSet<string>(
                    visibleGenes.Select(g => g.defName), StringComparer.Ordinal);
                FixedPawnGeneSetting changed = mod.Settings.GetFixedPawnGeneSetting(
                    selectedFixedPawnDef.defName, true);
                changed.GeneDefNames.RemoveAll(visibleNames.Contains);
                mod.SaveSettingsOnly();
            }
            y += 28f;

            Rect geneScrollRect = new Rect(inner.x, y, inner.width, inner.yMax - y);
            int groupCount = visibleGenes.Select(GetModName).Distinct(StringComparer.Ordinal).Count();
            float contentHeight = visibleGenes.Count * RowHeight + groupCount * ModHeaderHeight;
            Rect geneViewRect = new Rect(0f, 0f, geneScrollRect.width - 18f,
                Mathf.Max(geneScrollRect.height, contentHeight));
            Widgets.BeginScrollView(geneScrollRect, ref geneScrollPosition, geneViewRect);

            float geneY = 0f;
            string previousGeneMod = null;
            foreach (GeneDef gene in visibleGenes)
            {
                string modName = GetModName(gene);
                if (!string.Equals(previousGeneMod, modName, StringComparison.Ordinal))
                {
                    DrawModHeader(new Rect(0f, geneY, geneViewRect.width, ModHeaderHeight), modName);
                    geneY += ModHeaderHeight;
                    previousGeneMod = modName;
                }

                Rect row = new Rect(0f, geneY, geneViewRect.width, RowHeight);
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
                    "DefName: " + gene.defName + "\n모드: " + modName
                    + "\n설명: " + gene.description);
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

            Widgets.EndScrollView();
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
                || Contains(GetModName(def), search)
                || Contains(def.modContentPack?.PackageId, search);
        }

        private bool MatchesGeneSearch(GeneDef gene)
        {
            string search = geneSearch?.Trim() ?? "";
            if (search.Length == 0)
                return true;

            return Contains(gene.defName, search)
                || Contains(gene.label, search)
                || Contains(gene.description, search)
                || Contains(GetModName(gene), search)
                || Contains(gene.modContentPack?.PackageId, search);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetModName(Def def)
        {
            return def?.modContentPack?.Name ?? "Core";
        }

        private static void DrawModHeader(Rect rect, string modName)
        {
            Widgets.DrawBoxSolid(rect, ModHeaderBackground);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 4f, rect.height), ModHeaderAccent);

            Color previous = GUI.color;
            GUI.color = new Color(0.88f, 0.96f, 0.98f, 1f);
            Widgets.Label(new Rect(rect.x + 10f, rect.y + 1f, rect.width - 14f, rect.height - 2f),
                modName);
            GUI.color = previous;
        }

        public override void PreClose()
        {
            mod.SaveSettingsOnly();
            base.PreClose();
        }
    }
}