using System.Linq;
using HarmonyLib;
using Lilly.CustomGene.Gene;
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

        public static LillyCustomGeneMod Instance { get; private set; }
        public CustomGeneSettings Settings { get; }

        public LillyCustomGeneMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<CustomGeneSettings>();
            Settings.EnsureDefaults();

            if (!harmonyPatched)
            {
                new Harmony(HarmonyId).PatchAll(typeof(LillyCustomGeneMod).Assembly);
                harmonyPatched = true;
            }

            LongEventHandler.ExecuteWhenFinished(GeneDefConfigurator.ApplyAll);
        }

        public override string SettingsCategory() => "Lilly Custom Gene";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Settings.EnsureDefaults();
            Rect area = inRect.ContractedBy(6f);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, area.width - 20f),
                Mathf.Max(area.height, 260f));
            Widgets.BeginScrollView(area, ref scrollPosition, viewRect);

            float y = 0f;
            Widgets.Label(new Rect(0f, y, viewRect.width, 42f),
                "커스텀 유전자를 종족(ThingDef) 또는 유전자형(XenotypeDef)에 자동으로 추가하고 효과를 편집합니다.");
            y += 48f;

            float gap = 8f;
            float buttonWidth = (viewRect.width - gap) / 2f;
            if (Widgets.ButtonText(new Rect(0f, y, buttonWidth, 32f), "대상 종족 선택"))
                Find.WindowStack.Add(new TargetDefPickerWindow(this, false));
            if (Widgets.ButtonText(new Rect(buttonWidth + gap, y, buttonWidth, 32f), "대상 유전자형 선택"))
                Find.WindowStack.Add(new TargetDefPickerWindow(this, true));
            y += 38f;

            int raceCount = Settings.SelectedRaceDefNames.Count(name =>
                DefDatabase<ThingDef>.GetNamedSilentFail(name)?.race?.Humanlike == true);
            int xenotypeCount = Settings.SelectedXenotypeDefNames.Count(name =>
                DefDatabase<XenotypeDef>.GetNamedSilentFail(name) != null);
            Widgets.Label(new Rect(0f, y, viewRect.width, 25f),
                "선택 종족: " + raceCount + "개  |  선택 유전자형: " + xenotypeCount + "개");
            y += 30f;

            if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 34f), "커스텀 유전자 효과 설정"))
                Find.WindowStack.Add(new GeneEditorWindow(this));
            y += 40f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 66f),
                "선택 종족은 새 폰 생성 시 유전자를 Xenogene으로 추가합니다. 선택한 유전자형은 해당 XenotypeDef의 유전자 목록에 추가합니다. 중복 유전자는 추가하지 않습니다. 설정 적용 시 현재 살아 있는 폰에도 추가를 시도합니다.");
            Widgets.Label(new Rect(0f, y + 70f, viewRect.width, 38f),
                "유전자 편집 항목은 현재 로드된 모드의 Def를 검색해 구성합니다. 모드 목록을 변경했다면 게임을 재시작해 항목을 다시 검색하세요.");
            Widgets.EndScrollView();
        }

        public void SaveAndApply()
        {
            Settings.EnsureDefaults();
            WriteSettings();
            GeneDefConfigurator.ApplyAll();
        }
    }
}
