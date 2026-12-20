using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.CustomGene.Settings;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    public sealed class StartingPawnXenotypeSettingsWindow : Window
    {
        private readonly LillyCustomGeneMod mod;
        private Vector2 ruleScrollPosition;
        private string searchText = "";
        private static readonly Color HeaderBackground = new Color(0.13f, 0.23f, 0.31f, 0.98f);
        private static readonly Color HeaderAccent = new Color(0.32f, 0.68f, 0.76f, 1f);

        public StartingPawnXenotypeSettingsWindow(LillyCustomGeneMod mod)
        {
            this.mod = mod;
            doCloseX = true;
            doCloseButton = true;
            draggable = false;
            resizeable = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(1040f, global::Verse.UI.screenWidth - 60f),
            Mathf.Min(740f, global::Verse.UI.screenHeight - 60f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(8f);
            float y = area.y;
            Widgets.Label(new Rect(area.x, y, area.width, 30f), "새 월드 시작 유전자형 설정");
            y += 34f;

            bool enabled = mod.Settings.AutoSetStartingPawnXenotype;
            Rect enabledRect = new Rect(area.x, y, area.width, 30f);
            Widgets.CheckboxLabeled(enabledRect, "시작 폰에 자동 적용", ref enabled);
            if (enabled != mod.Settings.AutoSetStartingPawnXenotype)
            {
                mod.Settings.AutoSetStartingPawnXenotype = enabled;
                mod.SaveSettingsOnly();
            }
            TooltipHandler.TipRegion(enabledRect,
                "켜면 새 월드 시작 폰 생성과 무작위 재생성에 기본 유전자형을 사용합니다. 끄면 이전 버전이 시작 폰 요청에 저장해 둔 자동 유전자형도 게임 기본값으로 되돌립니다.");
            y += 34f;

            Widgets.Label(new Rect(area.x, y + 3f, 150f, 26f), "기본 유전자형");
            Rect defaultButton = new Rect(area.x + 155f, y, area.width - 155f, 30f);
            XenotypeDef defaultXenotype = DefDatabase<XenotypeDef>.GetNamedSilentFail(
                mod.Settings.StartingPawnDefaultXenotypeDefName);
            string defaultLabel = defaultXenotype != null
                ? defaultXenotype.LabelCap.ToString()
                : (mod.Settings.StartingPawnDefaultXenotypeDefName ?? "LillyCustomXenotype") + " (찾을 수 없음)";
            if (Widgets.ButtonText(defaultButton, defaultLabel))
                OpenXenotypeMenu(x => mod.Settings.StartingPawnDefaultXenotypeDefName = x.defName);
            TooltipHandler.TipRegion(defaultButton,
                "인종형별 예외 규칙이 없는 인간형 시작 폰에게 적용할 기본 XenotypeDef입니다.");
            y += 40f;

            DrawSectionHeader(new Rect(area.x, y, area.width, 28f), "인종형별 예외 규칙");
            y += 32f;
            Widgets.Label(new Rect(area.x, y, area.width, 24f),
                "등록한 인종형에는 기본 유전자형 대신 아래 규칙을 적용합니다.");
            y += 28f;

            const float addButtonWidth = 132f;
            Rect searchRect = new Rect(area.x, y, area.width - addButtonWidth - 8f, 28f);
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "인종형 이름, DefName 또는 출처 모드 검색");
            Rect addButton = new Rect(searchRect.xMax + 8f, y, addButtonWidth, 28f);
            if (Widgets.ButtonText(addButton, "인종형 추가"))
                OpenRaceMenu();
            y += 34f;

            float tableWidth = area.width;
            float raceWidth = tableWidth * 0.29f;
            float modeWidth = tableWidth * 0.37f;
            float replacementWidth = tableWidth * 0.26f;
            float removeWidth = tableWidth - raceWidth - modeWidth - replacementWidth;
            DrawTableHeader(new Rect(area.x, y, tableWidth, 28f), raceWidth, modeWidth, replacementWidth, removeWidth);
            y += 30f;

            float footerTop = area.yMax - 57f;
            Rect scrollRect = new Rect(area.x, y, area.width, Mathf.Max(60f, footerTop - y));
            List<StartingPawnXenotypeRaceRule> visibleRules = mod.Settings.StartingPawnRaceRules
                .Where(rule => MatchesRule(rule, searchText))
                .OrderBy(rule => DefDatabase<ThingDef>.GetNamedSilentFail(rule.RaceDefName)?.label ?? rule.RaceDefName,
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(rule => rule.RaceDefName, StringComparer.Ordinal)
                .ToList();
            Rect viewRect = new Rect(0f, 0f, scrollRect.width - 18f,
                Mathf.Max(scrollRect.height, visibleRules.Count * 34f));
            Widgets.BeginScrollView(scrollRect, ref ruleScrollPosition, viewRect);
            float rowY = 0f;
            foreach (StartingPawnXenotypeRaceRule rule in visibleRules)
            {
                DrawRuleRow(new Rect(0f, rowY, viewRect.width, 32f), rule,
                    raceWidth, modeWidth, replacementWidth, removeWidth);
                rowY += 34f;
            }
            if (visibleRules.Count == 0)
            {
                string message = mod.Settings.StartingPawnRaceRules.Count == 0
                    ? "등록된 예외 규칙이 없습니다. '인종형 추가'로 예외를 등록하세요."
                    : "검색 조건에 맞는 예외 규칙이 없습니다.";
                Widgets.Label(new Rect(8f, 4f, viewRect.width - 16f, 26f), message);
            }
            Widgets.EndScrollView();

            Rect footer = new Rect(area.x, footerTop, area.width, 46f);
            Widgets.DrawBoxSolid(footer, new Color(0.08f, 0.12f, 0.16f, 0.92f));
            Widgets.Label(new Rect(footer.x + 8f, footer.y + 4f, footer.width - 16f, 38f),
                "제외: 게임 기본 유전자형을 사용합니다.  대체: 해당 인종형에 지정한 유전자형을 사용합니다.  일반 폰 생성에는 적용되지 않습니다.");
        }

        private void DrawRuleRow(Rect row, StartingPawnXenotypeRaceRule rule,
            float raceWidth, float modeWidth, float replacementWidth, float removeWidth)
        {
            ThingDef race = DefDatabase<ThingDef>.GetNamedSilentFail(rule.RaceDefName);
            string raceLabel = race != null ? race.LabelCap.ToString() : rule.RaceDefName + " (찾을 수 없음)";
            Rect raceRect = new Rect(row.x + 5f, row.y, raceWidth - 10f, row.height);
            Widgets.Label(raceRect, raceLabel);
            if (race != null)
                TooltipHandler.TipRegion(raceRect, "DefName: " + race.defName
                    + "\n모드: " + (race.modContentPack?.Name ?? "Core")
                    + "\nPackageId: " + (race.modContentPack?.PackageId ?? "Ludeon.Core"));

            float x = row.x + raceWidth;
            float radioGap = 4f;
            float radioWidth = (modeWidth - 12f) / 2f;
            Rect excludeRect = new Rect(x + 4f, row.y + 2f, radioWidth, row.height - 4f);
            Rect replaceRect = new Rect(excludeRect.xMax + radioGap, row.y + 2f, radioWidth, row.height - 4f);
            if (Widgets.RadioButtonLabeled(excludeRect, "기본값 제외", !rule.UseReplacement)
                && rule.UseReplacement)
            {
                rule.UseReplacement = false;
                mod.SaveSettingsOnly();
            }
            TooltipHandler.TipRegion(excludeRect,
                "이 인종형은 기본 유전자형 자동 적용에서 제외하고 게임 기본 유전자형을 사용합니다.");

            if (Widgets.RadioButtonLabeled(replaceRect, "유전자형 대체", rule.UseReplacement)
                && !rule.UseReplacement)
            {
                rule.UseReplacement = true;
                if (string.IsNullOrWhiteSpace(rule.ReplacementXenotypeDefName))
                    rule.ReplacementXenotypeDefName = mod.Settings.StartingPawnDefaultXenotypeDefName;
                mod.SaveSettingsOnly();
            }
            TooltipHandler.TipRegion(replaceRect,
                "이 인종형에 별도로 선택한 대체 유전자형을 적용합니다.");

            x += modeWidth;
            Rect replacementRect = new Rect(x + 4f, row.y + 2f, replacementWidth - 8f, row.height - 4f);
            if (rule.UseReplacement)
            {
                XenotypeDef replacement = DefDatabase<XenotypeDef>.GetNamedSilentFail(rule.ReplacementXenotypeDefName);
                string label = replacement != null
                    ? replacement.LabelCap.ToString()
                    : (rule.ReplacementXenotypeDefName ?? "유전자형 선택") + " (찾을 수 없음)";
                if (Widgets.ButtonText(replacementRect, label))
                    OpenXenotypeMenu(xenotype => rule.ReplacementXenotypeDefName = xenotype.defName);
            }
            else
            {
                GUI.color = Color.gray;
                Widgets.Label(replacementRect, "—");
                GUI.color = Color.white;
            }

            x += replacementWidth;
            Rect removeRect = new Rect(x + 3f, row.y + 2f, removeWidth - 6f, row.height - 4f);
            if (Widgets.ButtonText(removeRect, "삭제"))
            {
                mod.Settings.StartingPawnRaceRules.Remove(rule);
                mod.SaveSettingsOnly();
            }
        }

        private void OpenRaceMenu()
        {
            var existing = new HashSet<string>(
                mod.Settings.StartingPawnRaceRules.Select(x => x.RaceDefName), StringComparer.Ordinal);
            List<ThingDef> races = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(x => x.race?.Humanlike == true && !existing.Contains(x.defName))
                .OrderBy(x => x.modContentPack?.Name ?? "Core", StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.defName, StringComparer.Ordinal)
                .ToList();
            if (races.Count == 0)
            {
                Messages.Message("추가할 인간형 인종형이 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<FloatMenuOption> options = races.Select(race =>
                new FloatMenuOption((race.label ?? race.defName).CapitalizeFirst()
                    + " [" + race.defName + "] — " + (race.modContentPack?.Name ?? "Core"),
                    () =>
                    {
                        mod.Settings.StartingPawnRaceRules.Add(new StartingPawnXenotypeRaceRule(race.defName));
                        mod.SaveSettingsOnly();
                    })).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void OpenXenotypeMenu(Action<XenotypeDef> selected)
        {
            List<XenotypeDef> defs = DefDatabase<XenotypeDef>.AllDefsListForReading
                .OrderByDescending(x => x.displayPriority)
                .ThenBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.defName, StringComparer.Ordinal)
                .ToList();
            if (defs.Count == 0)
            {
                Messages.Message("로드된 유전자형이 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<FloatMenuOption> options = defs.Select(x =>
                new FloatMenuOption(x.LabelCap, () =>
                {
                    selected(x);
                    mod.SaveSettingsOnly();
                }, x.Icon, XenotypeDef.IconColor)).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void DrawSectionHeader(Rect rect, string label)
        {
            Widgets.DrawBoxSolid(rect, HeaderBackground);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 4f, rect.height), HeaderAccent);
            Widgets.Label(new Rect(rect.x + 10f, rect.y + 2f, rect.width - 14f, rect.height - 4f), label);
        }

        private static void DrawTableHeader(Rect rect,
            float raceWidth, float modeWidth, float replacementWidth, float removeWidth)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.15f, 0.18f, 0.22f, 1f));
            float x = rect.x;
            Widgets.Label(new Rect(x + 7f, rect.y + 2f, raceWidth - 10f, rect.height - 4f), "인종형");
            x += raceWidth;
            Widgets.Label(new Rect(x + 7f, rect.y + 2f, modeWidth - 10f, rect.height - 4f), "처리 방식");
            x += modeWidth;
            Widgets.Label(new Rect(x + 7f, rect.y + 2f, replacementWidth - 10f, rect.height - 4f), "대체 유전자형");
            x += replacementWidth;
            Widgets.Label(new Rect(x + 4f, rect.y + 2f, removeWidth - 8f, rect.height - 4f), "삭제");
        }

        private static bool MatchesRule(StartingPawnXenotypeRaceRule rule, string search)
        {
            if (string.IsNullOrWhiteSpace(search)) return true;
            string value = search.Trim();
            ThingDef race = DefDatabase<ThingDef>.GetNamedSilentFail(rule.RaceDefName);
            return Contains(rule.RaceDefName, value) || Contains(race?.label, value)
                || Contains(race?.modContentPack?.Name, value)
                || Contains(race?.modContentPack?.PackageId, value);
        }

        private static bool Contains(string value, string search) =>
            !string.IsNullOrEmpty(value) && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        public override void PreClose()
        {
            base.PreClose();
            mod.SaveSettingsOnly();
        }
    }
}
