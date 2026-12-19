using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    /// <summary>
    /// Displays the combined effects declared by the GeneDefs selected for LillyCustomXenotype.
    /// It reads GeneDef data directly and never creates or modifies a pawn.
    /// </summary>
    public sealed class XenotypeGeneStatsWindow : Window
    {
        private sealed class EffectLine
        {
            public string Text;
            public string Tooltip;
        }

        private sealed class EffectSection
        {
            public string Title;
            public List<EffectLine> Lines = new List<EffectLine>();
        }

        private sealed class NumericAggregate
        {
            public float Value;
            public readonly List<string> Sources = new List<string>();
            public readonly List<string> SourceValues = new List<string>();
        }

        private sealed class CapacityAggregate
        {
            public float Offset;
            public float PostFactor = 1f;
            public readonly List<string> Sources = new List<string>();
            public readonly List<string> SpecialValues = new List<string>();
            public readonly List<string> Components = new List<string>();
        }

        private sealed class ChemicalAggregate
        {
            public float AddictionFactor = 1f;
            public float OverdoseFactor = 1f;
            public float ToleranceFactor = 1f;
            public readonly List<string> Sources = new List<string>();
        }

        private readonly LillyCustomGeneMod mod;
        private Vector2 scrollPosition;
        private string lastSelectionSignature;
        private List<EffectSection> sections = new List<EffectSection>();
        private int selectedGeneCount;
        private int unavailableGeneCount;

        private const float SectionHeaderHeight = 27f;
        private const float EntryHeight = 36f;

        public XenotypeGeneStatsWindow(LillyCustomGeneMod mod)
        {
            this.mod = mod;
            doCloseX = true;
            doCloseButton = true;
            draggable = true;
            resizeable = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(1080f, global::Verse.UI.screenWidth - 80f),
            Mathf.Min(820f, global::Verse.UI.screenHeight - 80f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(10f);

            string signature = GetSelectionSignature();
            if (!string.Equals(signature, lastSelectionSignature, StringComparison.Ordinal))
                RebuildEffects();

            Widgets.Label(new Rect(area.x, area.y, area.width - 112f, 26f),
                "LillyCustomXenotype - 선택 유전자 효과");
            Rect refreshRect = new Rect(area.xMax - 106f, area.y, 106f, 25f);
            if (Widgets.ButtonText(refreshRect, "새로고침"))
                RebuildEffects();
            TooltipHandler.TipRegion(refreshRect, "선택 유전자 정의를 다시 읽어 효과 합계를 갱신합니다.");

            string summary = "선택 유전자 " + selectedGeneCount + "개";
            if (unavailableGeneCount > 0)
                summary += "  |  현재 로드되지 않은 유전자 " + unavailableGeneCount + "개 (계산 제외)";
            Widgets.Label(new Rect(area.x, area.y + 28f, area.width, 22f), summary);
            Widgets.Label(new Rect(area.x, area.y + 49f, area.width, 22f),
                "기본폰이나 실제 폰을 사용하지 않습니다. 선택한 GeneDef에 선언된 효과를 항목별로 집계합니다.");

            Rect listRect = new Rect(area.x, area.y + 76f, area.width,
                Mathf.Max(0f, area.height - 76f));
            DrawEffects(listRect);
        }

        private string GetSelectionSignature()
        {
            List<string> names = mod?.Settings?.CustomXenotypeGeneDefNames;
            if (names == null)
                return string.Empty;
            return string.Join("|", names.Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal));
        }

        private void RebuildEffects()
        {
            lastSelectionSignature = GetSelectionSignature();
            sections = new List<EffectSection>();
            selectedGeneCount = 0;
            unavailableGeneCount = 0;

            List<GeneDef> genes = new List<GeneDef>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string defName in mod?.Settings?.CustomXenotypeGeneDefNames
                ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(defName) || !seen.Add(defName))
                    continue;

                GeneDef gene = DefDatabase<GeneDef>.GetNamedSilentFail(defName);
                if (gene == null)
                {
                    unavailableGeneCount++;
                    continue;
                }

                genes.Add(gene);
            }

            selectedGeneCount = genes.Count;
            if (genes.Count == 0)
            {
                AddSection("선택 상태", new List<EffectLine>
                {
                    MakeLine("선택된 유전자가 없습니다.", "유전자 구성창에서 GeneDef를 선택하면 해당 유전자들이 부여하는 효과가 여기에 표시됩니다.")
                });
                return;
            }

            AddStatEffects(genes);
            AddAptitudesAndWork(genes);
            AddCapacityEffects(genes);
            AddDamageEffects(genes);
            AddNeedAndConditionEffects(genes);
            AddTraitAndAbilityEffects(genes);
            AddHealthAndBehaviorEffects(genes);
            AddAgeAndResourceEffects(genes);
            AddSpecialFlags(genes);
            AddAppearanceEffects(genes);
            AddSelectionAndGeneRules(genes);
            AddConditionalAndCustomEffects(genes);
            AddBiostatEffects(genes);

            if (unavailableGeneCount > 0)
            {
                AddSection("계산에서 제외된 유전자", new List<EffectLine>
                {
                    MakeLine(unavailableGeneCount + "개", "선택 목록에는 남아 있지만 현재 로드되지 않은 DefName은 실제 GeneDef를 확인할 수 없어 합계에서 제외했습니다.")
                });
            }
        }

        private void AddStatEffects(List<GeneDef> genes)
        {
            Dictionary<StatDef, NumericAggregate> offsets = new Dictionary<StatDef, NumericAggregate>();
            Dictionary<StatDef, NumericAggregate> factors = new Dictionary<StatDef, NumericAggregate>();

            foreach (GeneDef gene in genes)
            {
                if (gene.statOffsets != null)
                {
                    foreach (StatModifier modifier in gene.statOffsets)
                    {
                        if (modifier?.stat == null || Mathf.Approximately(modifier.value, 0f))
                            continue;
                        AddNumeric(offsets, modifier.stat, modifier.value, gene, false);
                    }
                }

                if (gene.statFactors != null)
                {
                    foreach (StatModifier modifier in gene.statFactors)
                    {
                        if (modifier?.stat == null || Mathf.Approximately(modifier.value, 1f))
                            continue;
                        AddNumeric(factors, modifier.stat, modifier.value, gene, true);
                    }
                }
            }

            List<EffectLine> lines = new List<EffectLine>();
            foreach (KeyValuePair<StatDef, NumericAggregate> pair in offsets
                .OrderBy(x => x.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                lines.Add(MakeLine(pair.Key.LabelCap + " 가산: " + FormatSigned(pair.Value.Value),
                    "여러 유전자의 statOffsets를 합산했습니다.\n" + SourcesAndValues(pair.Value)));
            }
            foreach (KeyValuePair<StatDef, NumericAggregate> pair in factors
                .OrderBy(x => x.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                lines.Add(MakeLine(pair.Key.LabelCap + " 배율: " + FormatMultiplier(pair.Value.Value),
                    "여러 유전자의 statFactors를 곱했습니다.\n" + SourcesAndValues(pair.Value)));
            }

            foreach (GeneDef gene in genes)
            {
                if (gene.conditionalStatAffecters == null)
                    continue;
                foreach (ConditionalStatAffecter condition in gene.conditionalStatAffecters)
                {
                    if (condition == null)
                        continue;

                    string conditionLabel = condition.Label ?? "조건부 효과";
                    if (condition.statOffsets != null)
                    {
                        foreach (StatModifier modifier in condition.statOffsets)
                        {
                            if (modifier?.stat == null || Mathf.Approximately(modifier.value, 0f))
                                continue;
                            lines.Add(MakeLine(modifier.stat.LabelCap + " 조건부 가산: "
                                + FormatSigned(modifier.value) + " (" + conditionLabel + ")",
                                "조건부 효과는 적용 조건이 서로 다를 수 있어 일반 스탯 합계와 분리했습니다.\n출처: "
                                + GeneTitle(gene) + "\n조건: " + conditionLabel));
                        }
                    }
                    if (condition.statFactors != null)
                    {
                        foreach (StatModifier modifier in condition.statFactors)
                        {
                            if (modifier?.stat == null || Mathf.Approximately(modifier.value, 1f))
                                continue;
                            lines.Add(MakeLine(modifier.stat.LabelCap + " 조건부 배율: "
                                + FormatMultiplier(modifier.value) + " (" + conditionLabel + ")",
                                "조건부 효과는 적용 조건이 서로 다를 수 있어 일반 스탯 합계와 분리했습니다.\n출처: "
                                + GeneTitle(gene) + "\n조건: " + conditionLabel));
                        }
                    }
                }
            }

            AddSection("스탯 가산 및 배율", lines);
        }

        private void AddAptitudesAndWork(List<GeneDef> genes)
        {
            Dictionary<SkillDef, NumericAggregate> aptitudes = new Dictionary<SkillDef, NumericAggregate>();
            List<EffectLine> lines = new List<EffectLine>();

            foreach (GeneDef gene in genes)
            {
                if (gene.aptitudes != null)
                {
                    foreach (Aptitude aptitude in gene.aptitudes)
                    {
                        if (aptitude.skill == null || aptitude.level == 0)
                            continue;
                        AddNumeric(aptitudes, aptitude.skill, aptitude.level, gene, false);
                    }
                }

                if (gene.passionMod != null)
                {
                    string mode = gene.passionMod.modType == PassionMod.PassionModType.AddOneLevel
                        ? "열정 1단계 추가"
                        : gene.passionMod.modType == PassionMod.PassionModType.DropAll
                            ? "모든 열정 제거"
                            : gene.passionMod.modType.ToString();
                    string skill = gene.passionMod.skill?.LabelCap.ToString() ?? "지정 기술 없음";
                    lines.Add(MakeLine("열정 변경: " + mode + " / " + skill, null,
                        GeneTitle(gene)));
                }

                if (gene.disabledWorkTags != WorkTags.None)
                {
                    List<string> disabledWorkTypes = DefDatabase<WorkTypeDef>.AllDefsListForReading
                        .Where(work => (gene.disabledWorkTags & work.workTags) != WorkTags.None)
                        .Select(work => (work.labelShort ?? work.label ?? work.defName).CapitalizeFirst())
                        .Distinct()
                        .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    string value = disabledWorkTypes.Count > 0
                        ? string.Join(", ", disabledWorkTypes)
                        : gene.disabledWorkTags.ToString();
                    lines.Add(MakeLine("비활성화 작업: " + value,
                        "GeneDef.disabledWorkTags: " + gene.disabledWorkTags,
                        GeneTitle(gene)));
                }
            }

            foreach (KeyValuePair<SkillDef, NumericAggregate> pair in aptitudes
                .OrderBy(x => x.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                lines.Insert(0, MakeLine(pair.Key.LabelCap + " 적성: " + FormatSigned(pair.Value.Value),
                    "선택된 유전자들의 해당 기술 적성 수치를 합산했습니다.\n" + SourcesAndValues(pair.Value)));
            }

            AddSection("기술 적성 및 작업", lines);
        }

        private void AddCapacityEffects(List<GeneDef> genes)
        {
            Dictionary<PawnCapacityDef, CapacityAggregate> values =
                new Dictionary<PawnCapacityDef, CapacityAggregate>();

            foreach (GeneDef gene in genes)
            {
                if (gene.capMods == null)
                    continue;

                foreach (PawnCapacityModifier modifier in gene.capMods)
                {
                    if (modifier?.capacity == null)
                        continue;
                    if (!values.TryGetValue(modifier.capacity, out CapacityAggregate aggregate))
                    {
                        aggregate = new CapacityAggregate();
                        values.Add(modifier.capacity, aggregate);
                    }

                    aggregate.Offset += modifier.offset;
                    aggregate.PostFactor *= modifier.postFactor;
                    aggregate.Sources.Add(GeneTitle(gene));
                    aggregate.Components.Add(GeneTitle(gene) + ": offset "
                        + FormatSigned(modifier.offset * 100f) + "%, postFactor "
                        + FormatMultiplier(modifier.postFactor));

                    if (!Mathf.Approximately(modifier.setMax, 999f))
                        aggregate.SpecialValues.Add(GeneTitle(gene) + ": 최대값 " + FormatPercent(modifier.setMax));
                    if (modifier.statFactorMod != null)
                        aggregate.SpecialValues.Add(GeneTitle(gene) + ": 추가 배율 스탯 " + modifier.statFactorMod.LabelCap);
                    if (modifier.setMaxCurveOverride != null)
                        aggregate.SpecialValues.Add(GeneTitle(gene) + ": 최대값 곡선 "
                            + FormatCurve(modifier.setMaxCurveOverride));
                    if (modifier.setMaxCurveEvaluateStat != null)
                        aggregate.SpecialValues.Add(GeneTitle(gene) + ": 곡선 평가 스탯 " + modifier.setMaxCurveEvaluateStat.LabelCap);
                }
            }

            List<EffectLine> lines = new List<EffectLine>();
            foreach (KeyValuePair<PawnCapacityDef, CapacityAggregate> pair in values
                .OrderBy(x => x.Key.GetLabelFor().ToString(), StringComparer.OrdinalIgnoreCase))
            {
                List<string> parts = new List<string>();
                if (!Mathf.Approximately(pair.Value.Offset, 0f))
                    parts.Add("가산 " + FormatSigned(pair.Value.Offset * 100f) + "%");
                if (!Mathf.Approximately(pair.Value.PostFactor, 1f))
                    parts.Add("배율 " + FormatMultiplier(pair.Value.PostFactor));
                if (pair.Value.SpecialValues.Count > 0)
                    parts.Add("추가 최대값·곡선 설정 " + pair.Value.SpecialValues.Count + "개");
                if (parts.Count == 0)
                    continue;

                string details = Sources(pair.Value.Sources);
                if (pair.Value.Components.Count > 0)
                    details += "\n" + string.Join("\n", pair.Value.Components);
                if (pair.Value.SpecialValues.Count > 0)
                    details += "\n" + string.Join("\n", pair.Value.SpecialValues);
                lines.Add(MakeLine(pair.Key.GetLabelFor() + ": " + string.Join(" / ", parts), details));
            }

            AddSection("신체 능력 및 기능", lines);
        }

        private void AddDamageEffects(List<GeneDef> genes)
        {
            Dictionary<DamageDef, NumericAggregate> factors = new Dictionary<DamageDef, NumericAggregate>();
            foreach (GeneDef gene in genes)
            {
                if (gene.damageFactors == null)
                    continue;
                foreach (DamageFactor factor in gene.damageFactors)
                {
                    if (factor?.damageDef == null || Mathf.Approximately(factor.factor, 1f))
                        continue;
                    AddNumeric(factors, factor.damageDef, factor.factor, gene, true);
                }
            }

            List<EffectLine> lines = factors
                .OrderBy(x => x.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .Select(pair => MakeLine(pair.Key.LabelCap + ": " + FormatMultiplier(pair.Value.Value),
                    "같은 피해 유형에 적용되는 유전자 배율을 곱했습니다.\n" + SourcesAndValues(pair.Value)))
                .ToList();
            AddSection("피해 유형별 배율", lines);
        }

        private void AddNeedAndConditionEffects(List<GeneDef> genes)
        {
            Dictionary<NeedDef, List<string>> enabledNeeds = new Dictionary<NeedDef, List<string>>();
            Dictionary<NeedDef, List<string>> disabledNeeds = new Dictionary<NeedDef, List<string>>();
            Dictionary<HediffDef, List<string>> immune = new Dictionary<HediffDef, List<string>>();
            Dictionary<HediffDef, List<string>> blocked = new Dictionary<HediffDef, List<string>>();

            foreach (GeneDef gene in genes)
            {
                AddDefSources(enabledNeeds, gene.enablesNeeds, gene);
                AddDefSources(disabledNeeds, gene.disablesNeeds, gene);
                AddDefSources(immune, gene.makeImmuneTo, gene);
                AddDefSources(blocked, gene.hediffGiversCannotGive, gene);
            }

            List<EffectLine> lines = new List<EffectLine>();
            AddDefLines(lines, "욕구 활성화", enabledNeeds);
            AddDefLines(lines, "욕구 비활성화", disabledNeeds);
            AddDefLines(lines, "질병·부상 면역", immune);
            AddDefLines(lines, "상태 발생 차단", blocked);

            HashSet<NeedDef> overlap = new HashSet<NeedDef>(enabledNeeds.Keys);
            overlap.IntersectWith(disabledNeeds.Keys);
            foreach (NeedDef need in overlap)
            {
                lines.Add(MakeLine("효과 충돌: " + need.LabelCap + " (활성화 및 비활성화)",
                    "선택 유전자 중 일부는 이 욕구를 활성화하고 다른 유전자는 비활성화합니다. 실제 동작은 게임의 유전자 처리 순서와 해당 Need 구현에 따라 달라질 수 있습니다.\n활성화: "
                    + Sources(enabledNeeds[need]) + "\n비활성화: " + Sources(disabledNeeds[need])));
            }

            AddSection("욕구, 질병 및 면역", lines);
        }

        private void AddTraitAndAbilityEffects(List<GeneDef> genes)
        {
            Dictionary<AbilityDef, List<string>> abilities = new Dictionary<AbilityDef, List<string>>();
            List<EffectLine> lines = new List<EffectLine>();

            foreach (GeneDef gene in genes)
            {
                AddDefSources(abilities, gene.abilities, gene);

                if (gene.forcedTraits != null)
                {
                    foreach (GeneticTraitData trait in gene.forcedTraits)
                    {
                        if (trait?.def == null)
                            continue;
                        string traitLabel = trait.def.DataAtDegree(trait.degree).label;
                        lines.Add(MakeLine("강제 특성: " + traitLabel + " (" + trait.degree + "단계)",
                            "이 특성을 부여하도록 선언한 유전자입니다.", GeneTitle(gene)));
                    }
                }

                if (gene.suppressedTraits != null)
                {
                    foreach (GeneticTraitData trait in gene.suppressedTraits)
                    {
                        if (trait?.def == null)
                            continue;
                        string traitLabel = trait.def.DataAtDegree(trait.degree).label;
                        lines.Add(MakeLine("억제 특성: " + traitLabel + " (" + trait.degree + "단계)",
                            "이 특성을 억제하도록 선언한 유전자입니다.", GeneTitle(gene)));
                    }
                }
            }

            AddDefLines(lines, "부여 능력", abilities);
            AddSection("특성 및 능력", lines);
        }

        private void AddHealthAndBehaviorEffects(List<GeneDef> genes)
        {
            float painFactor = 1f;
            float painOffset = 0f;
            float foodPoisoningFactor = 1f;
            float socialFightFactor = 1f;
            float aggroBreakFactor = 1f;
            float romanceFactor = 1f;
            float prisonBreakFactor = 1f;
            float lovinFactor = 1f;
            List<string> painSources = new List<string>();
            List<string> foodSources = new List<string>();
            List<string> socialSources = new List<string>();
            List<string> aggroSources = new List<string>();
            List<string> romanceSources = new List<string>();
            List<string> prisonSources = new List<string>();
            List<string> lovinSources = new List<string>();
            Dictionary<ChemicalDef, ChemicalAggregate> chemicals = new Dictionary<ChemicalDef, ChemicalAggregate>();
            List<EffectLine> lines = new List<EffectLine>();

            foreach (GeneDef gene in genes)
            {
                if (!Mathf.Approximately(gene.painFactor, 1f))
                {
                    painFactor *= gene.painFactor;
                    painSources.Add(GeneTitle(gene) + ": painFactor " + FormatMultiplier(gene.painFactor));
                }
                if (!Mathf.Approximately(gene.painOffset, 0f))
                {
                    painOffset += gene.painOffset;
                    painSources.Add(GeneTitle(gene) + ": painOffset " + FormatSigned(gene.painOffset));
                }
                if (!Mathf.Approximately(gene.foodPoisoningChanceFactor, 1f))
                {
                    foodPoisoningFactor *= gene.foodPoisoningChanceFactor;
                    foodSources.Add(GeneTitle(gene) + ": " + FormatMultiplier(gene.foodPoisoningChanceFactor));
                }
                if (!Mathf.Approximately(gene.socialFightChanceFactor, 1f))
                {
                    socialFightFactor *= gene.socialFightChanceFactor;
                    socialSources.Add(GeneTitle(gene) + ": " + FormatMultiplier(gene.socialFightChanceFactor));
                }
                if (!Mathf.Approximately(gene.aggroMentalBreakSelectionChanceFactor, 1f))
                {
                    aggroBreakFactor *= gene.aggroMentalBreakSelectionChanceFactor;
                    aggroSources.Add(GeneTitle(gene) + ": " + FormatMultiplier(gene.aggroMentalBreakSelectionChanceFactor));
                }
                if (!Mathf.Approximately(gene.missingGeneRomanceChanceFactor, 1f))
                {
                    romanceFactor *= gene.missingGeneRomanceChanceFactor;
                    romanceSources.Add(GeneTitle(gene) + ": " + FormatMultiplier(gene.missingGeneRomanceChanceFactor));
                }
                if (!Mathf.Approximately(gene.prisonBreakMTBFactor, 1f))
                {
                    prisonBreakFactor *= gene.prisonBreakMTBFactor;
                    prisonSources.Add(GeneTitle(gene) + ": " + FormatMultiplier(gene.prisonBreakMTBFactor));
                }
                if (!Mathf.Approximately(gene.lovinMTBFactor, 1f))
                {
                    lovinFactor *= gene.lovinMTBFactor;
                    lovinSources.Add(GeneTitle(gene) + ": " + FormatMultiplier(gene.lovinMTBFactor));
                }

                if (gene.chemical != null)
                {
                    if (!chemicals.TryGetValue(gene.chemical, out ChemicalAggregate chemical))
                    {
                        chemical = new ChemicalAggregate();
                        chemicals.Add(gene.chemical, chemical);
                    }
                    chemical.AddictionFactor *= gene.addictionChanceFactor;
                    chemical.OverdoseFactor *= gene.overdoseChanceFactor;
                    chemical.ToleranceFactor *= gene.toleranceBuildupFactor;
                    chemical.Sources.Add(GeneTitle(gene) + ": 중독 "
                        + FormatMultiplier(gene.addictionChanceFactor) + ", 과다복용 "
                        + FormatMultiplier(gene.overdoseChanceFactor) + ", 내성 "
                        + FormatMultiplier(gene.toleranceBuildupFactor));
                }

                if (gene.mentalBreakMtbDays > 0f || gene.mentalBreakDef != null)
                {
                    string value = gene.mentalBreakDef?.LabelCap.ToString() ?? "정신적 붕괴 유형 미지정";
                    if (gene.mentalBreakMtbDays > 0f)
                        value += " / 평균 발생 간격 " + FormatNumber(gene.mentalBreakMtbDays) + "일";
                    lines.Add(MakeLine("정신적 붕괴 효과: " + value,
                        "이 값은 GeneDef에 개별 지정되어 있어 유전자별로 표시합니다.", GeneTitle(gene)));
                }
            }

            if (!Mathf.Approximately(painFactor, 1f) || !Mathf.Approximately(painOffset, 0f))
                lines.Add(MakeLine("고통: " + FormatMultiplier(painFactor)
                    + (Mathf.Approximately(painOffset, 0f) ? "" : " / 가산 " + FormatSigned(painOffset * 100f) + "%"),
                    "고통 배율은 곱하고 고통 가산은 더했습니다.\n" + Sources(painSources)));
            if (!Mathf.Approximately(foodPoisoningFactor, 1f))
                lines.Add(MakeLine("식중독 발생 확률: " + FormatMultiplier(foodPoisoningFactor),
                    "선택된 유전자의 foodPoisoningChanceFactor를 곱했습니다.\n" + Sources(foodSources)));
            if (!Mathf.Approximately(socialFightFactor, 1f))
                lines.Add(MakeLine("사회적 싸움 발생 확률: " + FormatMultiplier(socialFightFactor),
                    Sources(socialSources)));
            if (!Mathf.Approximately(aggroBreakFactor, 1f))
                lines.Add(MakeLine("공격적 정신 붕괴 선택 확률: " + FormatMultiplier(aggroBreakFactor),
                    Sources(aggroSources)));
            if (!Mathf.Approximately(romanceFactor, 1f))
                lines.Add(MakeLine("유전자 누락 관련 연애 확률: " + FormatMultiplier(romanceFactor),
                    Sources(romanceSources)));
            if (!Mathf.Approximately(prisonBreakFactor, 1f))
                lines.Add(MakeLine("탈옥 간격 배율: " + FormatMultiplier(prisonBreakFactor),
                    Sources(prisonSources)));
            if (!Mathf.Approximately(lovinFactor, 1f))
                lines.Add(MakeLine("사랑 나누기 간격 배율: " + FormatMultiplier(lovinFactor),
                    Sources(lovinSources)));

            foreach (KeyValuePair<ChemicalDef, ChemicalAggregate> pair in chemicals
                .OrderBy(x => x.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                ChemicalAggregate value = pair.Value;
                if (!Mathf.Approximately(value.AddictionFactor, 1f))
                    lines.Add(MakeLine(pair.Key.LabelCap + " 중독 확률: " + FormatMultiplier(value.AddictionFactor),
                        Sources(value.Sources)));
                if (!Mathf.Approximately(value.OverdoseFactor, 1f))
                    lines.Add(MakeLine(pair.Key.LabelCap + " 과다복용 확률: " + FormatMultiplier(value.OverdoseFactor),
                        Sources(value.Sources)));
                if (!Mathf.Approximately(value.ToleranceFactor, 1f))
                    lines.Add(MakeLine(pair.Key.LabelCap + " 내성 증가: " + FormatMultiplier(value.ToleranceFactor),
                        Sources(value.Sources)));
            }

            AddMoodThoughtEffects(genes, lines);
            AddSection("건강, 약물 및 행동", lines);
        }

        private void AddMoodThoughtEffects(List<GeneDef> genes, List<EffectLine> lines)
        {
            foreach (ThoughtDef thought in DefDatabase<ThoughtDef>.AllDefsListForReading)
            {
                if (thought.stages == null || thought.stages.Count == 0)
                    continue;

                ThoughtStage stage = thought.stages.FirstOrDefault(x => !Mathf.Approximately(x.baseMoodEffect, 0f));
                if (stage == null)
                    continue;

                foreach (GeneDef gene in genes)
                {
                    bool required = thought.requiredGenes != null && thought.requiredGenes.Contains(gene);
                    bool nullified = thought.nullifyingGenes != null && thought.nullifyingGenes.Contains(gene);
                    if (!required && !nullified)
                        continue;

                    string action = required ? "기분 생각 적용" : "기분 생각 무효화";
                    lines.Add(MakeLine(action + ": " + stage.LabelCap + " (" + FormatSigned(stage.baseMoodEffect) + ")",
                        "ThoughtDef: " + thought.defName + "\n" + (required
                            ? "이 유전자가 해당 생각의 요구 조건입니다."
                            : "이 유전자가 해당 생각을 무효화합니다."),
                        GeneTitle(gene)));
                }
            }
        }

        private void AddAgeAndResourceEffects(List<GeneDef> genes)
        {
            List<EffectLine> lines = new List<EffectLine>();
            foreach (GeneDef gene in genes)
            {
                if (gene.minAgeActive > 0f)
                    lines.Add(MakeLine("발현 시작 나이: " + FormatNumber(gene.minAgeActive) + "세",
                        "이 유전자는 지정 나이 이후 활성화됩니다.", GeneTitle(gene)));

                if (gene.biologicalAgeTickFactorFromAgeCurve != null
                    && gene.biologicalAgeTickFactorFromAgeCurve.PointsCount > 0)
                {
                    StringBuilder curve = new StringBuilder();
                    foreach (var point in gene.biologicalAgeTickFactorFromAgeCurve)
                    {
                        if (curve.Length > 0) curve.Append(" / ");
                        curve.Append(FormatNumber(point.x)).Append("세: ")
                            .Append(FormatMultiplier(point.y));
                    }
                    lines.Add(MakeLine("생물학적 나이 진행 곡선: " + curve,
                        "각 연령 구간의 생물학적 나이 진행 배율입니다. 서로 다른 곡선은 임의로 합치지 않고 유전자별로 표시합니다.",
                        GeneTitle(gene)));
                }

                if (!Mathf.Approximately(gene.resourceLossPerDay, 0f))
                {
                    string resourceName = string.IsNullOrWhiteSpace(gene.resourceLabel)
                        ? "유전자 자원"
                        : gene.resourceLabel;
                    lines.Add(MakeLine(resourceName + " 일일 소모 변화: "
                        + FormatSigned(-gene.resourceLossPerDay * 100f) + "%/일",
                        "resourceLossPerDay 원시값: " + FormatNumber(gene.resourceLossPerDay)
                        + ". 게임 설명은 이 값에 -100을 곱해 일일 변화율로 표시합니다.",
                        GeneTitle(gene)));
                }

                if (gene.waterCellCost.HasValue)
                    lines.Add(MakeLine("물 타일 이동 비용: " + gene.waterCellCost.Value,
                        "GeneDef.waterCellCost", GeneTitle(gene)));
            }

            AddSection("나이 및 자원 효과", lines);
        }

        private void AddSpecialFlags(List<GeneDef> genes)
        {
            List<EffectLine> lines = new List<EffectLine>();
            AddFlag(lines, genes, x => x.ignoreDarkness, "어둠 영향 무시");
            AddFlag(lines, genes, x => x.dislikesSunlight, "햇빛을 싫어함");
            AddFlag(lines, genes, x => x.immuneToToxGasExposure, "독성 가스 노출 면역");
            AddFlag(lines, genes, x => x.immuneToVacuumBurns, "진공 화상 면역");
            AddFlag(lines, genes, x => x.preventPermanentWounds, "영구적인 부상 방지");
            AddFlag(lines, genes, x => x.sterilize, "생식 능력 제거");
            AddFlag(lines, genes, x => x.dontMindRawFood, "날음식 거부감 없음");
            AddFlag(lines, genes, x => x.neverGrayHair, "머리카락이 희어지지 않음");
            AddFlag(lines, genes, x => x.skinIsHairColor, "피부색을 머리카락 색과 연결");
            AddFlag(lines, genes, x => !x.tattoosVisible, "문신 표시 비활성화");
            AddFlag(lines, genes, x => x.womenCanHaveBeards, "여성 수염 허용");

            if (genes.Any(x => string.Equals(x.defName, "LillyCustomGene", StringComparison.Ordinal))
                && mod?.Settings?.ProtectedBodyParts != null)
            {
                List<string> protectedParts = mod.Settings.ProtectedBodyParts
                    .Where(x => x != null && x.Enabled)
                    .Select(x =>
                    {
                        BodyPartDef part = DefDatabase<BodyPartDef>.GetNamedSilentFail(x.DefName);
                        return part?.LabelCap.ToString() ?? x.DefName;
                    })
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (protectedParts.Count > 0)
                    lines.Add(MakeLine("파괴 방지 신체 부위: " + string.Join(", ", protectedParts),
                        "LillyCustomGene에 연결된 이 모드의 별도 설정입니다. 폰에게 LillyCustomGene이 활성 상태일 때 적용됩니다.",
                        "LillyCustomGene"));
            }

            AddSection("특수 면역 및 상태", lines);
        }

        private void AddAppearanceEffects(List<GeneDef> genes)
        {
            List<EffectLine> lines = new List<EffectLine>();
            foreach (GeneDef gene in genes)
            {
                if (gene.hairColorOverride.HasValue)
                    lines.Add(MakeLine("머리카락 색상 재정의: " + gene.hairColorOverride.Value,
                        null, GeneTitle(gene)));
                if (gene.skinColorBase.HasValue)
                    lines.Add(MakeLine("기본 피부색: " + gene.skinColorBase.Value, null, GeneTitle(gene)));
                if (gene.skinColorOverride.HasValue)
                    lines.Add(MakeLine("피부색 재정의: " + gene.skinColorOverride.Value, null, GeneTitle(gene)));
                if (gene.bodyType.HasValue)
                    lines.Add(MakeLine("체형: " + gene.bodyType.Value, null, GeneTitle(gene)));
                if (gene.fur != null)
                    lines.Add(MakeLine("털 종류: " + gene.fur.LabelCap, null, GeneTitle(gene)));
                if (gene.forcedHair != null)
                    lines.Add(MakeLine("강제 머리 모양: " + gene.forcedHair.LabelCap, null, GeneTitle(gene)));
                if (gene.forcedHeadTypes != null && gene.forcedHeadTypes.Count > 0)
                    lines.Add(MakeLine("허용 머리 형태: "
                        + string.Join(", ", gene.forcedHeadTypes.Where(x => x != null).Select(x => x.LabelCap.ToString())),
                        null, GeneTitle(gene)));
                if (gene.hairTagFilter != null)
                    lines.Add(MakeLine("머리카락 태그 제한: " + FormatTagFilter(gene.hairTagFilter), null, GeneTitle(gene)));
                if (gene.beardTagFilter != null)
                    lines.Add(MakeLine("수염 태그 제한: " + FormatTagFilter(gene.beardTagFilter), null, GeneTitle(gene)));
                if (gene.minMelanin >= 0f)
                    lines.Add(MakeLine("최소 멜라닌: " + FormatPercent(gene.minMelanin), null, GeneTitle(gene)));
                if (!Mathf.Approximately(gene.randomBrightnessFactor, 0f))
                    lines.Add(MakeLine("무작위 밝기 보정: " + FormatNumber(gene.randomBrightnessFactor),
                        null, GeneTitle(gene)));
                if (gene.renderNodeProperties != null && gene.renderNodeProperties.Count > 0)
                    lines.Add(MakeLine("추가 렌더링 노드: " + gene.renderNodeProperties.Count + "개",
                        "유전자에 연결된 렌더링 노드 속성이 있습니다. 세부 렌더링은 해당 모드의 렌더 노드 정의에 따릅니다.",
                        GeneTitle(gene)));
                if (gene.soundCall != null)
                    lines.Add(MakeLine("울음소리: " + gene.soundCall.LabelCap, null, GeneTitle(gene)));
                if (gene.soundDeath != null)
                    lines.Add(MakeLine("사망 소리: " + gene.soundDeath.LabelCap, null, GeneTitle(gene)));
                if (gene.soundWounded != null)
                    lines.Add(MakeLine("부상 소리: " + gene.soundWounded.LabelCap, null, GeneTitle(gene)));
                if (gene.deathHistoryEvent != null)
                    lines.Add(MakeLine("사망 기록 이벤트: " + gene.deathHistoryEvent.LabelCap, null, GeneTitle(gene)));
                if (gene.removeOnRedress)
                    lines.Add(MakeLine("의복 재착용 시 유전자 제거", null, GeneTitle(gene)));
                if (!gene.passOnDirectly)
                    lines.Add(MakeLine("유전자 직접 전승 비활성화", null, GeneTitle(gene)));
                if (gene.resourceGizmoThresholds != null && gene.resourceGizmoThresholds.Count > 0)
                    lines.Add(MakeLine("자원 표시 임계값: "
                        + string.Join(", ", gene.resourceGizmoThresholds.Select(FormatNumber)),
                        "유전자 자원 표시 장치에 사용되는 임계값입니다.", GeneTitle(gene)));
                if (!string.IsNullOrWhiteSpace(gene.resourceDescription))
                    lines.Add(MakeLine("자원 설명: " + gene.resourceDescription, null, GeneTitle(gene)));
            }

            AddSection("외형 및 렌더링", lines);
        }

        private void AddSelectionAndGeneRules(List<GeneDef> genes)
        {
            List<EffectLine> lines = new List<EffectLine>();
            foreach (GeneDef gene in genes)
            {
                string source = GeneTitle(gene);
                if (gene.prerequisite != null)
                    lines.Add(MakeLine("필수 선행 유전자: " + GeneTitle(gene.prerequisite),
                        "이 유전자는 지정된 선행 유전자가 있어야 정상적으로 선택될 수 있습니다.", source));
                if (gene.exclusionTags != null && gene.exclusionTags.Count > 0)
                    lines.Add(MakeLine("동시 선택 제외 태그: " + string.Join(", ", gene.exclusionTags),
                        "같은 exclusionTags를 공유하는 유전자와 함께 선택되지 않도록 하는 규칙입니다.", source));
                if (gene.endogeneCategory != EndogeneCategory.None)
                    lines.Add(MakeLine("유전자 유형: " + gene.endogeneCategory,
                        "내인성/이종성 유전자 분류 설정입니다.", source));
                if (!Mathf.Approximately(gene.selectionWeight, 1f))
                    lines.Add(MakeLine("기본 선택 가중치: " + FormatNumber(gene.selectionWeight),
                        "유전자 무작위 선택 가중치입니다. 선택된 유전자 조합의 스탯 수치가 아니라 생성·선택 규칙입니다.", source));
                if (!gene.canGenerateInGeneSet)
                    lines.Add(MakeLine("무작위 유전자 집합 생성 제외",
                        "canGenerateInGeneSet=false", source));
                if (gene.randomChosen)
                    lines.Add(MakeLine("무작위 선택 규칙 강제",
                        "randomChosen=true", source));
                if (!Mathf.Approximately(gene.marketValueFactor, 1f))
                    lines.Add(MakeLine("시장 가치 배율: " + FormatMultiplier(gene.marketValueFactor),
                        "GeneDef.marketValueFactor. 같은 유전자들끼리 임의 합산하지 않고 원본 유전자별로 표시합니다.", source));
                if (!Mathf.Approximately(gene.selectionWeightFactorDarkSkin, 1f))
                    lines.Add(MakeLine("어두운 피부 선택 가중치: " + FormatMultiplier(gene.selectionWeightFactorDarkSkin),
                        "selectionWeightFactorDarkSkin", source));
                if (!Mathf.Approximately(gene.selectionWeightCultist, 1f))
                    lines.Add(MakeLine("컬티스트 선택 가중치: " + FormatMultiplier(gene.selectionWeightCultist),
                        "selectionWeightCultist", source));
                if (gene.symbolPack != null)
                    lines.Add(MakeLine("유전자 심볼 팩: " + gene.symbolPack,
                        "GeneDef.symbolPack", source));

                if (!string.IsNullOrWhiteSpace(gene.labelShortAdj))
                    lines.Add(MakeLine("짧은 수식 이름: " + gene.labelShortAdj, null, source));
                if (gene.displayCategory != null)
                    lines.Add(MakeLine("표시 카테고리: " + gene.displayCategory.LabelCap
                        + " / 정렬 순서 " + FormatNumber(gene.displayOrderInCategory),
                        "GeneDef 목록에서의 표시 분류 및 정렬 설정입니다.", source));
                if (!string.IsNullOrWhiteSpace(gene.iconPath))
                    lines.Add(MakeLine("유전자 아이콘 경로: " + gene.iconPath, null, source));
                if (gene.resourceGizmoType != null)
                    lines.Add(MakeLine("자원 표시 장치 유형: " + gene.resourceGizmoType.FullName,
                        "유전자 자원 표시 장치 클래스입니다.", source));
                if (gene.showGizmoOnWorldView)
                    lines.Add(MakeLine("월드 화면에서 자원 표시 장치 표시", null, source));
                if (gene.showGizmoWhenDrafted)
                    lines.Add(MakeLine("전투 명령 상태에서 자원 표시 장치 표시", null, source));
                if (gene.showGizmoOnMultiSelect)
                    lines.Add(MakeLine("다중 선택 시 자원 표시 장치 표시", null, source));
            }

            AddSection("유전자 분류·생성·표시 규칙", lines);
        }

        private void AddConditionalAndCustomEffects(List<GeneDef> genes)
        {
            List<EffectLine> lines = new List<EffectLine>();
            foreach (GeneDef gene in genes)
            {
                if (!string.IsNullOrWhiteSpace(gene.description))
                    lines.Add(MakeLine(GeneTitle(gene) + " - 유전자 설명 (마우스 오버)",
                        gene.description,
                        "GeneDef.description에 작성된 원본 설명입니다."));

                if (gene.customEffectDescriptions != null)
                {
                    foreach (string description in gene.customEffectDescriptions)
                    {
                        if (!string.IsNullOrWhiteSpace(description))
                            lines.Add(MakeLine("추가 효과 설명: " + description,
                                "모드가 GeneDef에 등록한 사용자 정의 효과 설명입니다.", GeneTitle(gene)));
                    }
                }

                if (gene.geneClass != null && gene.geneClass != typeof(Verse.Gene))
                {
                    lines.Add(MakeLine("전용 C# 유전자 동작: " + gene.geneClass.FullName,
                        "이 유전자는 기본 Gene 클래스가 아닌 별도 클래스를 사용합니다. 해당 클래스가 코드에서 구현하는 동작은 정적 GeneDef 값만으로 완전히 계산할 수 없으므로 원본 설명과 클래스 이름을 함께 표시합니다.\n"
                        + (gene.description ?? string.Empty),
                        GeneTitle(gene)));
                }

            }

            AddSection("조건부 및 모드 전용 효과", lines);
        }

        private void AddBiostatEffects(List<GeneDef> genes)
        {
            long complexity = 0;
            long metabolism = 0;
            long archite = 0;
            List<string> sources = new List<string>();

            foreach (GeneDef gene in genes)
            {
                complexity += gene.biostatCpx;
                metabolism += gene.biostatMet;
                archite += gene.biostatArc;
                if (gene.biostatCpx != 0 || gene.biostatMet != 0 || gene.biostatArc != 0)
                    sources.Add(GeneTitle(gene) + ": 복잡도 " + gene.biostatCpx
                        + ", 대사 " + FormatSigned(gene.biostatMet) + ", 초자연 " + gene.biostatArc);
            }

            List<EffectLine> lines = new List<EffectLine>
            {
                MakeLine("유전자 복잡도 합계: " + complexity, "선택된 GeneDef의 biostatCpx를 합산했습니다.\n" + Sources(sources)),
                MakeLine("대사 효율 합계: " + FormatSigned(metabolism), "선택된 GeneDef의 biostatMet를 합산했습니다.\n" + Sources(sources)),
                MakeLine("초자연적 능력 합계: " + archite, "선택된 GeneDef의 biostatArc를 합산했습니다.\n" + Sources(sources))
            };
            AddSection("생체 통계", lines);
        }

        private void DrawEffects(Rect rect)
        {
            float contentHeight = 8f;
            foreach (EffectSection section in sections)
                contentHeight += SectionHeaderHeight + section.Lines.Count * EntryHeight + 6f;

            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, rect.width - 18f),
                Mathf.Max(rect.height, contentHeight));
            Widgets.BeginScrollView(rect, ref scrollPosition, viewRect);

            float y = 0f;
            foreach (EffectSection section in sections)
            {
                Rect header = new Rect(0f, y, viewRect.width, SectionHeaderHeight - 2f);
                Widgets.DrawBoxSolid(header, new Color(0.12f, 0.25f, 0.30f, 0.96f));
                Widgets.Label(header.ContractedBy(7f), section.Title + "  (" + section.Lines.Count + ")");
                y += SectionHeaderHeight;

                foreach (EffectLine line in section.Lines)
                {
                    Rect row = new Rect(5f, y, viewRect.width - 10f, EntryHeight - 1f);
                    Widgets.Label(row.ContractedBy(5f), line.Text);
                    if (!string.IsNullOrEmpty(line.Tooltip))
                        TooltipHandler.TipRegion(row, line.Tooltip);
                    y += EntryHeight;
                }

                y += 6f;
            }

            Widgets.EndScrollView();
        }

        private void AddSection(string title, List<EffectLine> lines)
        {
            if (lines == null || lines.Count == 0)
                return;
            sections.Add(new EffectSection { Title = title, Lines = lines });
        }

        private static EffectLine MakeLine(string text, string detail = null, string source = null)
        {
            StringBuilder tooltip = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(detail))
                tooltip.Append(detail);
            if (!string.IsNullOrWhiteSpace(source))
            {
                if (tooltip.Length > 0) tooltip.AppendLine();
                tooltip.Append("출처: ").Append(source);
            }
            return new EffectLine { Text = text, Tooltip = tooltip.ToString() };
        }

        private static void AddNumeric<TKey>(Dictionary<TKey, NumericAggregate> target,
            TKey key, float value, GeneDef source, bool multiply) where TKey : class
        {
            if (!target.TryGetValue(key, out NumericAggregate aggregate))
            {
                aggregate = new NumericAggregate { Value = multiply ? 1f : 0f };
                target.Add(key, aggregate);
            }
            if (multiply)
                aggregate.Value *= value;
            else
                aggregate.Value += value;
            aggregate.Sources.Add(GeneTitle(source));
            aggregate.SourceValues.Add(GeneTitle(source) + ": " + FormatNumber(value));
        }

        private static void AddDefSources<TDef>(Dictionary<TDef, List<string>> target,
            IEnumerable<TDef> defs, GeneDef source) where TDef : class
        {
            if (defs == null)
                return;
            foreach (TDef def in defs)
            {
                if (def == null)
                    continue;
                if (!target.TryGetValue(def, out List<string> sources))
                {
                    sources = new List<string>();
                    target.Add(def, sources);
                }
                sources.Add(GeneTitle(source));
            }
        }

        private static void AddDefLines<TDef>(List<EffectLine> lines, string prefix,
            Dictionary<TDef, List<string>> defs) where TDef : Def
        {
            foreach (KeyValuePair<TDef, List<string>> pair in defs
                .OrderBy(x => x.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                lines.Add(MakeLine(prefix + ": " + pair.Key.LabelCap,
                    Sources(pair.Value)));
            }
        }

        private static void AddFlag(List<EffectLine> lines, List<GeneDef> genes,
            Func<GeneDef, bool> predicate, string label)
        {
            List<GeneDef> matches = genes.Where(predicate).ToList();
            if (matches.Count == 0)
                return;
            lines.Add(MakeLine(label, "이 효과를 선언한 유전자 수: " + matches.Count,
                string.Join(", ", matches.Select(GeneTitle))));
        }

        private static string FormatTagFilter(TagFilter filter)
        {
            if (filter == null)
                return "없음";
            string mode = filter.whitelist ? "허용 목록" : "차단 목록";
            string tags = filter.tags == null || filter.tags.Count == 0
                ? "태그 없음"
                : string.Join(", ", filter.tags);
            return mode + ": " + tags;
        }

        private static string GeneTitle(GeneDef gene)
        {
            if (gene == null)
                return "알 수 없는 유전자";
            return (gene.label ?? gene.defName) + " [" + gene.defName + "]";
        }

        private static string SourcesAndValues(NumericAggregate aggregate)
        {
            if (aggregate == null)
                return string.Empty;
            return "유전자별 원시 값:\n" + string.Join("\n", aggregate.SourceValues);
        }

        private static string Sources(IEnumerable<string> sources)
        {
            if (sources == null)
                return string.Empty;
            return "영향 유전자: " + string.Join(", ", sources.Distinct(StringComparer.Ordinal));
        }

        private static string FormatNumber(float value)
        {
            return value.ToString("0.##", CultureInfo.CurrentCulture);
        }

        private static string FormatSigned(float value)
        {
            if (Mathf.Approximately(value, 0f))
                return "0";
            return value > 0f ? "+" + FormatNumber(value) : FormatNumber(value);
        }

        private static string FormatMultiplier(float value)
        {
            return "×" + FormatNumber(value) + " (" + FormatNumber(value * 100f) + "%)";
        }

        private static string FormatPercent(float value)
        {
            return FormatNumber(value * 100f) + "%";
        }

        private static string FormatCurve(SimpleCurve curve)
        {
            if (curve == null || curve.PointsCount == 0)
                return "비어 있음";
            List<string> points = new List<string>();
            foreach (var point in curve)
                points.Add(FormatNumber(point.x) + " → " + FormatPercent(point.y));
            return string.Join(" / ", points);
        }
    }
}
