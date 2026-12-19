using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Lilly.CustomGene.UI
{
    /// <summary>
    /// Compares a normalized, gene-free base human pawn with the current LillyCustomGene effects.
    /// The temporary pawn and cloned GeneDef are never added to the game's DefDatabase or a map.
    /// </summary>
    public sealed class GeneStatsPreviewWindow : Window
    {
        private sealed class StatPreviewRow
        {
            public StatDef Stat;
            public string Category;
            public int CategoryOrder;
            public float BaseValue;
            public float AppliedValue;
        }

        private sealed class CapacityPreviewRow
        {
            public PawnCapacityDef Capacity;
            public float BaseValue;
            public float AppliedValue;
        }

        private const int PreviewRandomSeed = 19871219;
        private const string GeneDefName = "LillyCustomGene";
        private static readonly MethodInfo MemberwiseCloneMethod =
            typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        private Pawn previewPawn;
        private string lastConfigurationSignature;
        private string statusMessage;
        private Vector2 scrollPosition;
        private readonly List<StatPreviewRow> statRows = new List<StatPreviewRow>();
        private readonly List<CapacityPreviewRow> capacityRows = new List<CapacityPreviewRow>();

        public GeneStatsPreviewWindow()
        {
            doCloseX = true;
            doCloseButton = false;
            draggable = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize =>
            new Vector2(Mathf.Min(1080f, global::Verse.UI.screenWidth - 80f),
                Mathf.Min(820f, global::Verse.UI.screenHeight - 80f));

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect area = inRect.ContractedBy(10f);

            Widgets.Label(new Rect(area.x, area.y, area.width - 122f, 26f),
                "기본 가상 림 통계 미리보기");
            Rect refreshRect = new Rect(area.xMax - 118f, area.y, 118f, 26f);
            if (Widgets.ButtonText(refreshRect, "다시 계산"))
                Recalculate(true);

            Widgets.Label(new Rect(area.x, area.y + 29f, area.width, 38f),
                "기준: 기본 인간형 / 30세 성인 남성 / 기술 0 / 특성·배경·장비·부상·유전자 없음");
            Widgets.Label(new Rect(area.x, area.y + 66f, area.width, 34f),
                "현재 맵과 정착민은 사용하지 않습니다. 아래 결과는 기본 림에 현재 LillyCustomGene 설정을 가상 적용한 비교입니다.");

            GeneDef currentGene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            string signature = BuildConfigurationSignature(currentGene);
            if (previewPawn == null || !string.Equals(signature, lastConfigurationSignature, StringComparison.Ordinal))
                Recalculate(false);

            if (!string.IsNullOrEmpty(statusMessage))
            {
                Widgets.Label(new Rect(area.x, area.y + 106f, area.width, 42f), statusMessage);
                return;
            }

            Rect listRect = new Rect(area.x, area.y + 108f, area.width, Mathf.Max(0f, area.height - 108f));
            DrawPreviewTable(listRect);
        }

        private void Recalculate(bool forceRecreate)
        {
            statusMessage = null;
            statRows.Clear();
            capacityRows.Clear();

            if (Current.ProgramState != ProgramState.Playing || Find.World == null)
            {
                statusMessage = "게임 월드를 불러온 상태에서 사용할 수 있습니다. 맵은 필요하지 않습니다.";
                return;
            }

            if (!ModsConfig.BiotechActive)
            {
                statusMessage = "유전자 통계 계산에는 Biotech DLC가 필요합니다.";
                return;
            }

            GeneDef sourceGene = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
            if (sourceGene == null)
            {
                statusMessage = "LillyCustomGene 정의를 찾을 수 없습니다.";
                return;
            }

            try
            {
                if (forceRecreate || previewPawn == null || previewPawn.Destroyed)
                    CreatePreviewPawn();

                if (previewPawn == null)
                {
                    statusMessage = "기본 가상 인간형 림을 생성하지 못했습니다.";
                    return;
                }

                RemoveAllGenes(previewPawn);
                List<StatDef> stats = GetConfiguredStats(sourceGene);
                List<PawnCapacityDef> capacities = GetConfiguredCapacities(sourceGene);

                Dictionary<StatDef, float> baseStats = new Dictionary<StatDef, float>();
                foreach (StatDef stat in stats)
                {
                    try
                    {
                        baseStats[stat] = previewPawn.GetStatValue(stat, true);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[Lilly Custom Gene] Preview could not read base stat "
                            + stat.defName + ": " + ex.Message);
                    }
                }

                Dictionary<PawnCapacityDef, float> baseCapacities =
                    new Dictionary<PawnCapacityDef, float>();
                foreach (PawnCapacityDef capacity in capacities)
                {
                    try
                    {
                        baseCapacities[capacity] = previewPawn.health.capacities.GetLevel(capacity);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[Lilly Custom Gene] Preview could not read base capacity "
                            + capacity.defName + ": " + ex.Message);
                    }
                }

                GeneDef previewGene = CloneGeneDef(sourceGene);
                previewPawn.genes.AddGene(previewGene, true);

                foreach (StatDef stat in stats)
                {
                    if (!baseStats.TryGetValue(stat, out float baseValue))
                        continue;
                    try
                    {
                        float appliedValue = previewPawn.GetStatValue(stat, true);
                        statRows.Add(new StatPreviewRow
                        {
                            Stat = stat,
                            Category = stat.category?.LabelCap.ToString() ?? "기타",
                            CategoryOrder = stat.category?.displayOrder ?? int.MaxValue,
                            BaseValue = baseValue,
                            AppliedValue = appliedValue
                        });
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[Lilly Custom Gene] Preview could not read applied stat "
                            + stat.defName + ": " + ex.Message);
                    }
                }

                foreach (PawnCapacityDef capacity in capacities)
                {
                    if (!baseCapacities.TryGetValue(capacity, out float baseValue))
                        continue;
                    try
                    {
                        float appliedValue = previewPawn.health.capacities.GetLevel(capacity);
                        capacityRows.Add(new CapacityPreviewRow
                        {
                            Capacity = capacity,
                            BaseValue = baseValue,
                            AppliedValue = appliedValue
                        });
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[Lilly Custom Gene] Preview could not read applied capacity "
                            + capacity.defName + ": " + ex.Message);
                    }
                }

                statRows.Sort((a, b) =>
                {
                    int categoryOrder = a.CategoryOrder.CompareTo(b.CategoryOrder);
                    if (categoryOrder != 0) return categoryOrder;
                    int categoryName = string.Compare(a.Category, b.Category, StringComparison.Ordinal);
                    if (categoryName != 0) return categoryName;
                    int displayPriority = b.Stat.displayPriorityInCategory.CompareTo(a.Stat.displayPriorityInCategory);
                    if (displayPriority != 0) return displayPriority;
                    return string.Compare(a.Stat.LabelCap.ToString(), b.Stat.LabelCap.ToString(),
                        StringComparison.Ordinal);
                });
                capacityRows.Sort((a, b) => string.Compare(a.Capacity.GetLabelFor().ToString(),
                    b.Capacity.GetLabelFor().ToString(), StringComparison.Ordinal));

                lastConfigurationSignature = BuildConfigurationSignature(sourceGene);
                statusMessage = null;
            }
            catch (Exception ex)
            {
                Log.Error("[Lilly Custom Gene] Could not calculate virtual pawn stat preview: " + ex);
                statusMessage = "미리보기 계산 중 오류가 발생했습니다. 자세한 내용은 Player.log를 확인하세요.";
            }
        }

        private void CreatePreviewPawn()
        {
            DestroyPreviewPawn();

            Rand.PushState(PreviewRandomSeed);
            try
            {
                PawnGenerationRequest request = new PawnGenerationRequest(
                    PawnKindDefOf.Colonist,
                    null,
                    PawnGenerationContext.NonPlayer,
                    -1,
                    forceGenerateNewPawn: true,
                    allowedDevelopmentalStages: DevelopmentalStage.Adult,
                    allowDead: false,
                    allowDowned: false,
                    canGeneratePawnRelations: false,
                    mustBeCapableOfViolence: false,
                    colonistRelationChanceFactor: 0f,
                    allowFood: false,
                    fixedBiologicalAge: 30f,
                    fixedChronologicalAge: 30f,
                    fixedGender: Gender.Male);

                previewPawn = PawnGenerator.GeneratePawn(request);
            }
            finally
            {
                Rand.PopState();
            }

            if (previewPawn == null)
                return;

            RemoveFromWorldPawns(previewPawn);
            NormalizePreviewPawn(previewPawn);
        }

        private static void NormalizePreviewPawn(Pawn pawn)
        {
            RemoveAllGenes(pawn);

            if (pawn.story != null)
            {
                if (pawn.story.traits != null)
                    pawn.story.traits.allTraits.Clear();

                pawn.story.Childhood = null;
                pawn.story.Adulthood = null;
                pawn.story.bodyType = BodyTypeDefOf.Male;
            }

            if (pawn.skills != null && pawn.skills.skills != null)
            {
                foreach (SkillRecord skill in pawn.skills.skills)
                {
                    skill.Level = 0;
                    skill.passion = Passion.None;
                }
            }

            if (pawn.health != null)
                pawn.health.Reset();

            pawn.apparel?.DestroyAll(DestroyMode.Vanish);
            pawn.equipment?.DestroyAllEquipment(DestroyMode.Vanish);
            pawn.inventory?.DestroyAll(DestroyMode.Vanish);
        }

        private static void RemoveAllGenes(Pawn pawn)
        {
            if (pawn?.genes == null)
                return;

            foreach (Verse.Gene gene in pawn.genes.GenesListForReading.ToList())
                pawn.genes.RemoveGene(gene);
        }

        private static GeneDef CloneGeneDef(GeneDef source)
        {
            if (source == null || MemberwiseCloneMethod == null)
                throw new InvalidOperationException("Could not clone LillyCustomGene for preview.");

            GeneDef clone = (GeneDef)MemberwiseCloneMethod.Invoke(source, null);
            clone.statOffsets = CloneStats(source.statOffsets);
            clone.statFactors = CloneStats(source.statFactors);
            clone.aptitudes = source.aptitudes?.Select(x => new Aptitude(x.skill, x.level)).ToList();
            clone.capMods = source.capMods?.Select(x => new PawnCapacityModifier
            {
                capacity = x.capacity,
                offset = x.offset,
                postFactor = x.postFactor,
                setMax = x.setMax,
                statFactorMod = x.statFactorMod,
                setMaxCurveOverride = x.setMaxCurveOverride,
                setMaxCurveEvaluateStat = x.setMaxCurveEvaluateStat
            }).ToList();
            clone.damageFactors = source.damageFactors?.Select(x =>
                new DamageFactor { damageDef = x.damageDef, factor = x.factor }).ToList();
            clone.enablesNeeds = source.enablesNeeds?.ToList();
            clone.disablesNeeds = source.disablesNeeds?.ToList();
            clone.makeImmuneTo = source.makeImmuneTo?.ToList();
            clone.hediffGiversCannotGive = source.hediffGiversCannotGive?.ToList();
            clone.abilities = source.abilities?.ToList();
            return clone;
        }

        private static List<StatModifier> CloneStats(List<StatModifier> source)
        {
            return source?.Select(x => x == null ? null : new StatModifier
            {
                stat = x.stat,
                value = x.value
            }).ToList();
        }

        private static List<StatDef> GetConfiguredStats(GeneDef gene)
        {
            return (gene.statOffsets ?? new List<StatModifier>())
                .Concat(gene.statFactors ?? new List<StatModifier>())
                .Where(x => x != null && x.stat != null)
                .Select(x => x.stat)
                .Distinct()
                .ToList();
        }

        private static List<PawnCapacityDef> GetConfiguredCapacities(GeneDef gene)
        {
            return (gene.capMods ?? new List<PawnCapacityModifier>())
                .Where(x => x != null && x.capacity != null)
                .Select(x => x.capacity)
                .Distinct()
                .ToList();
        }

        private static string BuildConfigurationSignature(GeneDef gene)
        {
            if (gene == null)
                return "missing";

            StringBuilder builder = new StringBuilder();
            AppendStatSignature(builder, "offset", gene.statOffsets);
            AppendStatSignature(builder, "factor", gene.statFactors);

            if (gene.capMods != null)
            {
                foreach (PawnCapacityModifier modifier in gene.capMods.Where(x => x != null))
                {
                    builder.Append("|cap:")
                        .Append(modifier.capacity?.defName ?? "null").Append(':')
                        .Append(modifier.offset.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                        .Append(modifier.postFactor.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                        .Append(modifier.setMax.ToString(CultureInfo.InvariantCulture)).Append(':')
                        .Append(modifier.statFactorMod?.defName ?? "null");
                }
            }

            return builder.ToString();
        }

        private static void AppendStatSignature(StringBuilder builder, string prefix,
            List<StatModifier> modifiers)
        {
            if (modifiers == null)
                return;

            foreach (StatModifier modifier in modifiers.Where(x => x != null))
            {
                builder.Append('|').Append(prefix).Append(':')
                    .Append(modifier.stat?.defName ?? "null").Append(':')
                    .Append(modifier.value.ToString("R", CultureInfo.InvariantCulture));
            }
        }

        private void DrawPreviewTable(Rect rect)
        {
            Rect headerRect = new Rect(rect.x, rect.y, rect.width, 24f);
            DrawTableRow(headerRect, "통계 항목", "기본 림", "설정 적용", "변화", true);

            float contentHeight = 32f;
            if (statRows.Count > 0)
            {
                string lastCategory = null;
                foreach (StatPreviewRow row in statRows)
                {
                    if (!string.Equals(lastCategory, row.Category, StringComparison.Ordinal))
                    {
                        contentHeight += 29f;
                        lastCategory = row.Category;
                    }
                    contentHeight += 27f;
                }
            }

            if (capacityRows.Count > 0)
                contentHeight += 34f + capacityRows.Count * 27f;

            if (statRows.Count == 0 && capacityRows.Count == 0)
                contentHeight += 42f;

            Rect scrollRect = new Rect(rect.x, rect.y + 26f, rect.width, Mathf.Max(0f, rect.height - 26f));
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 18f),
                Mathf.Max(scrollRect.height, contentHeight));
            Vector2 scroll = scrollPosition;
            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);

            float y = 0f;
            if (statRows.Count > 0)
            {
                string currentCategory = null;
                foreach (StatPreviewRow row in statRows)
                {
                    if (!string.Equals(currentCategory, row.Category, StringComparison.Ordinal))
                    {
                        currentCategory = row.Category;
                        Widgets.DrawBoxSolid(new Rect(0f, y, viewRect.width, 25f),
                            new Color(0.12f, 0.22f, 0.24f, 0.9f));
                        Widgets.Label(new Rect(8f, y + 2f, viewRect.width - 16f, 22f), currentCategory);
                        y += 29f;
                    }

                    string before = row.Stat.Worker.ValueToString(row.BaseValue, true);
                    string after = row.Stat.Worker.ValueToString(row.AppliedValue, true);
                    float delta = row.AppliedValue - row.BaseValue;
                    string change = Mathf.Approximately(delta, 0f)
                        ? "—"
                        : row.Stat.Worker.ValueToString(delta, true);
                    if (delta > 0f && change != "—" && !change.StartsWith("+", StringComparison.Ordinal))
                        change = "+" + change;

                    DrawTableRow(new Rect(0f, y, viewRect.width, 25f),
                        row.Stat.LabelCap.ToString(), before, after, change, false);
                    y += 27f;
                }
            }

            if (capacityRows.Count > 0)
            {
                y += 6f;
                Widgets.DrawBoxSolid(new Rect(0f, y, viewRect.width, 25f),
                    new Color(0.12f, 0.22f, 0.24f, 0.9f));
                Widgets.Label(new Rect(8f, y + 2f, viewRect.width - 16f, 22f), "신체 능력");
                y += 29f;

                foreach (CapacityPreviewRow row in capacityRows)
                {
                    float delta = row.AppliedValue - row.BaseValue;
                    string change = Mathf.Approximately(delta, 0f)
                        ? "—"
                        : (delta > 0f ? "+" : "") + Mathf.RoundToInt(delta * 100f).ToString(CultureInfo.CurrentCulture) + "%p";

                    DrawTableRow(new Rect(0f, y, viewRect.width, 25f),
                        row.Capacity.GetLabelFor().ToString(),
                        FormatPercent(row.BaseValue),
                        FormatPercent(row.AppliedValue),
                        change,
                        false);
                    y += 27f;
                }
            }

            if (statRows.Count == 0 && capacityRows.Count == 0)
                Widgets.Label(new Rect(8f, y + 4f, viewRect.width - 16f, 32f),
                    "미리볼 스탯 가산·배율 또는 신체 능력 설정이 없습니다.");

            Widgets.EndScrollView();
            scrollPosition = scroll;
        }

        private static void DrawTableRow(Rect rect, string label, string baseValue,
            string appliedValue, string change, bool header)
        {
            float labelWidth = rect.width * 0.43f;
            float valueWidth = rect.width * 0.18f;
            float appliedWidth = rect.width * 0.19f;
            float changeWidth = Mathf.Max(0f, rect.width - labelWidth - valueWidth - appliedWidth);
            float x = rect.x;

            if (header)
                Widgets.DrawBoxSolid(rect, new Color(0.16f, 0.18f, 0.2f, 0.95f));

            Widgets.Label(new Rect(x + 6f, rect.y, labelWidth - 10f, rect.height), label);
            x += labelWidth;
            Widgets.Label(new Rect(x + 4f, rect.y, valueWidth - 8f, rect.height), baseValue);
            x += valueWidth;
            Widgets.Label(new Rect(x + 4f, rect.y, appliedWidth - 8f, rect.height), appliedValue);
            x += appliedWidth;
            Widgets.Label(new Rect(x + 4f, rect.y, changeWidth - 8f, rect.height), change);
        }

        private static string FormatPercent(float value)
        {
            return Mathf.RoundToInt(value * 100f).ToString(CultureInfo.CurrentCulture) + "%";
        }

        private void DestroyPreviewPawn()
        {
            Pawn pawn = previewPawn;
            previewPawn = null;
            if (pawn == null)
                return;

            try
            {
                if (Find.World != null)
                {
                    if (Find.WorldPawns.Contains(pawn))
                        Find.WorldPawns.RemovePawn(pawn);

                    // Match PawnGenerator's own discard path so this temporary pawn is
                    // disposed instead of being retained as a free world pawn.
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                }
                else if (!pawn.Destroyed)
                {
                    pawn.Destroy(DestroyMode.Vanish);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Lilly Custom Gene] Could not discard temporary preview pawn cleanly: " + ex.Message);
                if (!pawn.Destroyed)
                    pawn.Destroy(DestroyMode.Vanish);
                RemoveFromWorldPawns(pawn);
            }
        }

        private static void RemoveFromWorldPawns(Pawn pawn)
        {
            if (pawn == null || Find.World == null)
                return;

            try
            {
                if (Find.WorldPawns.Contains(pawn))
                    Find.WorldPawns.RemovePawn(pawn);
            }
            catch (Exception ex)
            {
                Log.Warning("[Lilly Custom Gene] Could not remove temporary preview pawn from world pawns: " + ex.Message);
            }
        }

        public override void PostClose()
        {
            DestroyPreviewPawn();
            base.PostClose();
        }
    }
}
