using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Lilly.CustomGene.Gene;
using Lilly.CustomGene.Compatibility;
using Lilly.CustomGene.Settings;
using Lilly.CustomGene.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene
{
    public sealed class LillyCustomGeneMod : Mod
    {
        public const string HarmonyId = "Lilly.CustomGene";
        private static bool harmonyPatched;
        private Vector2 scrollPosition;
        private readonly GeneEffectSettingsUI effectSettingsUI;
        private string presetName = "";

        public static LillyCustomGeneMod Instance { get; private set; }
        public CustomGeneSettings Settings { get; }

        public LillyCustomGeneMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<CustomGeneSettings>();
            Settings.EnsureDefaults();
            effectSettingsUI = new GeneEffectSettingsUI(this);

            if (!harmonyPatched)
            {
                new Harmony(HarmonyId).PatchAll(typeof(LillyCustomGeneMod).Assembly);
                harmonyPatched = true;
            }

            LongEventHandler.ExecuteWhenFinished(() =>
            {
                FixedPawnGenerateIntegration.TryInitialize();
                GeneDefConfigurator.ApplyAll();
            });
        }

        public override string SettingsCategory() => "Lilly Custom Gene";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Settings.EnsureDefaults();
            Rect area = inRect.ContractedBy(6f);

            float topHeight = 48f + 34f + 38f + 30f + 38f + 34f + 34f + 38f + 38f + 12f;
            float bottomHeight = 76f;
            float requiredHeight = topHeight + bottomHeight;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, area.width - 20f),
                Mathf.Max(area.height, requiredHeight));
            Widgets.BeginScrollView(area, ref scrollPosition, viewRect);

            float y = 0f;
            Widgets.Label(new Rect(0f, y, viewRect.width, 42f),
                "커스텀 유전자를 종족(ThingDef) 또는 유전자형(XenotypeDef)에 자동으로 추가하고 효과를 편집합니다.");
            y += 48f;

            const float presetLabelWidth = 56f;
            const float presetSaveWidth = 78f;
            const float presetLoadWidth = 92f;
            const float presetGap = 6f;
            float presetInputWidth = Mathf.Max(80f,
                viewRect.width - presetLabelWidth - presetSaveWidth - presetLoadWidth - presetGap * 2f);
            Widgets.Label(new Rect(0f, y + 3f, presetLabelWidth, 26f), "프리셋");
            presetName = Widgets.TextField(
                new Rect(presetLabelWidth, y, presetInputWidth, 28f), presetName);
            if (Widgets.ButtonText(new Rect(presetLabelWidth + presetInputWidth + presetGap,
                y, presetSaveWidth, 28f), "저장"))
            {
                if (GeneSettingsPresetManager.TrySave(Settings, presetName,
                    out string savedName, out string saveError))
                {
                    presetName = savedName;
                    Messages.Message("프리셋을 저장했습니다: " + savedName,
                        MessageTypeDefOf.TaskCompletion, false);
                }
                else
                {
                    Messages.Message(saveError, MessageTypeDefOf.RejectInput, false);
                }
            }

            float loadX = presetLabelWidth + presetInputWidth + presetGap + presetSaveWidth + presetGap;
            if (Widgets.ButtonText(new Rect(loadX, y, presetLoadWidth, 28f), "불러오기"))
                OpenPresetMenu();
            TooltipHandler.TipRegion(new Rect(presetLabelWidth, y, presetInputWidth, 28f),
                "프리셋 파일 이름입니다. 같은 이름으로 저장하면 기존 프리셋을 덮어씁니다.");
            y += 34f;

            const float targetColumnGap = 8f;
            const float targetResetWidth = 104f;
            const float targetButtonGap = 4f;
            float targetColumnWidth = (viewRect.width - targetColumnGap) / 2f;
            float pickerButtonWidth = Mathf.Max(80f, targetColumnWidth - targetResetWidth - targetButtonGap);
            float secondColumnX = targetColumnWidth + targetColumnGap;

            if (Widgets.ButtonText(new Rect(0f, y, pickerButtonWidth, 32f), "대상 종족 선택"))
                Find.WindowStack.Add(new TargetDefPickerWindow(this, false));
            if (Widgets.ButtonText(new Rect(pickerButtonWidth + targetButtonGap, y, targetResetWidth, 32f), "종족 초기화"))
                ConfirmRaceTargetReset();

            if (Widgets.ButtonText(new Rect(secondColumnX, y, pickerButtonWidth, 32f), "대상 유전자형 선택"))
                Find.WindowStack.Add(new TargetDefPickerWindow(this, true));
            if (Widgets.ButtonText(new Rect(secondColumnX + pickerButtonWidth + targetButtonGap,
                y, targetResetWidth, 32f), "유전자형 초기화"))
                ConfirmXenotypeTargetReset();
            y += 38f;

            int raceCount = Settings.SelectedRaceDefNames.Count(name =>
                DefDatabase<ThingDef>.GetNamedSilentFail(name)?.race?.Humanlike == true);
            int xenotypeCount = Settings.SelectedXenotypeDefNames.Count(name =>
                DefDatabase<XenotypeDef>.GetNamedSilentFail(name) != null);
            Widgets.Label(new Rect(0f, y, viewRect.width, 25f),
                "선택 종족: " + raceCount + "개  |  선택 유전자형: " + xenotypeCount + "개");
            y += 30f;

            int customXenotypeGeneCount = Settings.CustomXenotypeGeneDefNames.Count(name =>
                DefDatabase<GeneDef>.GetNamedSilentFail(name) != null);
            if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 32f),
                "LillyCustomXenotype 유전자 구성 편집 (" + customXenotypeGeneCount + "개)"))
            {
                if (ModsConfig.BiotechActive
                    && DefDatabase<XenotypeDef>.GetNamedSilentFail("LillyCustomXenotype") != null)
                    Find.WindowStack.Add(new XenotypeGenePickerWindow(this));
                else
                    Messages.Message("Biotech가 활성화되어 있고 LillyCustomXenotype을 찾을 수 있어야 합니다.",
                        MessageTypeDefOf.RejectInput, false);
            }
            TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 32f),
                "LillyCustomXenotype에 포함할 유전자를 모드별로 선택합니다. 구성 변경은 새로 생성되는 해당 유전자형 폰부터 적용됩니다.");
            y += 38f;

            bool previousStartingPawnOption = Settings.AutoSetStartingPawnXenotype;
            Widgets.CheckboxLabeled(
                new Rect(0f, y, viewRect.width, 28f),
                "새 월드 시작 폰의 기본 유전자형을 LillyCustomXenotype으로 설정",
                ref Settings.AutoSetStartingPawnXenotype);
            if (previousStartingPawnOption != Settings.AutoSetStartingPawnXenotype)
                SaveSettingsOnly();
            TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 28f),
                "켜면 새 월드의 시작 폰 생성 및 무작위 다시 생성에 LillyCustomXenotype을 기본값으로 사용합니다. 캐릭터 카드에서 다른 유전자형을 직접 선택하면 그 선택은 유지됩니다. Biotech와 LillyCustomXenotype Def가 필요하며 일반 정착민·적대 폰 생성에는 적용하지 않습니다.");
            y += 34f;

            if (FixedPawnGenerateIntegration.IsAvailable)
            {
                int fixedPawnCount = FixedPawnGenerateIntegration.GetFixedPawnDefs().Count;
                if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 32f),
                    "Fixed Pawn Generate 개별 유전자 설정 (" + fixedPawnCount + "개)"))
                    Find.WindowStack.Add(new FixedPawnGeneSettingsWindow(this));
                TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 32f),
                    "Fixed Pawn Generate의 각 FixedPawnDef마다 유전자형을 덮어쓰고, 추가 GeneDef를 Xenogene으로 부여합니다.");
            }
            else
            {
                Widgets.Label(new Rect(0f, y + 4f, viewRect.width, 28f),
                    "Fixed Pawn Generate 모드가 로드되면 개별 고정 폰 유전자 설정을 사용할 수 있습니다.");
            }
            y += 38f;

            if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 28f), "기존 폰에 즉시 반영"))
            {
                int refreshedCount = GeneDefConfigurator.ReapplyAndRefreshExistingPawns();
                if (refreshedCount < 0)
                {
                    Messages.Message("게임을 불러온 상태에서 사용할 수 있습니다.",
                        MessageTypeDefOf.RejectInput, false);
                }
                else
                {
                    int fixedPawnUpdated = 0;
                    int fixedPawnFailed = 0;
                    bool hasFixedPawnGenerate = FixedPawnGenerateIntegration.IsAvailable;
                    if (hasFixedPawnGenerate)
                        fixedPawnUpdated = FixedPawnGenerateIntegration.ReapplyStoredPawns(out fixedPawnFailed);

                    string message = "LillyCustomGene 보유 폰 " + refreshedCount
                        + "명에게 현재 설정을 다시 적용했습니다.";
                    if (hasFixedPawnGenerate)
                        message += " Fixed Pawn Generate 보관 폰 " + fixedPawnUpdated
                            + "명도 갱신했습니다.";
                    if (fixedPawnFailed > 0)
                        message += " 실패 " + fixedPawnFailed + "명 (자세한 내용은 로그 확인).";

                    Messages.Message(message, MessageTypeDefOf.TaskCompletion, false);
                }
            }
            TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 28f),
                "현재 GeneDef 설정과 기존 LillyCustomGene 보유 폰의 캐시·기분 생각을 갱신합니다. Fixed Pawn Generate가 로드되어 있으면 보관 중인 폰에도 해당 FixedPawnDef의 유전자형 및 체크된 추가 유전자를 다시 적용합니다. 기존 장비·기술·특성·관계는 재생성하지 않습니다.");
            y += 34f;

            if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 32f), "유전자 효과 설정 열기"))
                Find.WindowStack.Add(new GeneEffectSettingsWindow(this, effectSettingsUI));
            TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 32f),
                "스탯, 능력치, 욕구, 질병·부상 면역, 상태 발생 차단, 능력 및 기본 기분 효과를 별도 창에서 편집합니다.");
            y += 38f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 38f),
                "선택 종족은 새 폰 생성 시 유전자를 Xenogene으로 추가하고, 선택한 유전자형은 해당 XenotypeDef에 추가합니다. 설정 변경은 자동 저장 및 적용됩니다.");
            y += 42f;
            Widgets.Label(new Rect(0f, y, viewRect.width, 32f),
                "효과 항목은 현재 로드된 모드의 Def를 기준으로 검색됩니다. 모드 목록을 변경했다면 게임을 재시작하세요.");

            Widgets.EndScrollView();
        }

        private void OpenPresetMenu()
        {
            List<string> names = GeneSettingsPresetManager.GetPresetNames(out string error);
            if (!string.IsNullOrEmpty(error))
            {
                Messages.Message(error, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (names.Count == 0)
            {
                Messages.Message("저장된 프리셋이 없습니다.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<FloatMenuOption> options = names.Select(name =>
                new FloatMenuOption(name, () =>
                {
                    if (GeneSettingsPresetManager.TryLoad(name, Settings, out string loadError))
                    {
                        presetName = name;
                        SaveAndApply();
                        Messages.Message("프리셋을 불러왔습니다: " + name,
                            MessageTypeDefOf.TaskCompletion, false);
                    }
                    else
                    {
                        Messages.Message(loadError, MessageTypeDefOf.RejectInput, false);
                    }
                })).ToList();

            Find.WindowStack.Add(new FloatMenu(options));
        }

        public void ConfirmEffectSettingsReset()
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "모든 유전자 효과 설정을 기본값으로 초기화합니다.\n"
                + "스탯, 능력치, 욕구, 질병·부상 면역, 상태 발생 차단, 능력 및 기분 효과가 초기화됩니다.\n"
                + "대상 종족과 유전자형 선택은 유지됩니다. 이미 폰에게 추가된 LillyCustomGene은 제거하지 않습니다.\n\n"
                + "계속하시겠습니까?",
                ResetEffectSettings,
                true));
        }

        private void ResetEffectSettings()
        {
            Settings.ResetEffectSettingsToDefaults();
            effectSettingsUI.ResetViewState();
            SaveAndApply();
            Messages.Message("유전자 효과 설정을 기본값으로 초기화했습니다.",
                MessageTypeDefOf.TaskCompletion, false);
        }

        private void ConfirmRaceTargetReset()
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "대상 종족 선택만 초기화합니다. 유전자 효과와 대상 유전자형은 유지됩니다.\n"
                + "이미 폰에게 추가된 LillyCustomGene은 제거하지 않습니다.\n\n계속하시겠습니까?",
                ResetRaceTargets,
                true));
        }

        private void ResetRaceTargets()
        {
            Settings.SelectedRaceDefNames.Clear();
            SaveAndApply();
            Messages.Message("대상 종족 선택을 초기화했습니다.",
                MessageTypeDefOf.TaskCompletion, false);
        }

        private void ConfirmXenotypeTargetReset()
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "대상 유전자형 선택만 초기화합니다. 유전자 효과와 대상 종족은 유지됩니다.\n"
                + "이미 폰에게 추가된 LillyCustomGene은 제거하지 않습니다.\n\n계속하시겠습니까?",
                ResetXenotypeTargets,
                true));
        }

        private void ResetXenotypeTargets()
        {
            Settings.SelectedXenotypeDefNames.Clear();
            SaveAndApply();
            Messages.Message("대상 유전자형 선택을 초기화했습니다.",
                MessageTypeDefOf.TaskCompletion, false);
        }

        public void SaveSettingsOnly()
        {
            Settings.EnsureDefaults();
            WriteSettings();
        }

        public void SaveAndApply()
        {
            SaveSettingsOnly();
            GeneDefConfigurator.ApplyAll();
        }
    }
}
