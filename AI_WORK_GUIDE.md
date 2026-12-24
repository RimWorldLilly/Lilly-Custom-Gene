# AI_WORK_GUIDE.md — Lilly Custom Gene

Before changing this mod, read the RimWorldModBase README:
https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD

## Project identity

- Repository: https://github.com/RimWorldLilly/Lilly-Custom-Gene
- PackageId: Lilly.CustomGene
- Assembly: Lilly.CustomGene.dll
- Target: RimWorld 1.7 / .NET 10
- Gene Def: LillyCustomGene
- Gene category Def: `LillyCustomGeneCategory`; `LillyCustomGene.displayCategory` points to this dedicated `GeneCategoryDef`.
- XenotypeDef belongs to the RimWorld namespace; source files using it must import RimWorld.
- Xenotype Def: LillyCustomXenotype
- Harmony ID: Lilly.CustomGene

## Implemented behavior

- The options page has independent pickers for target pawn races and target xenotypes, plus a separate `LillyCustomXenotype` gene-composition editor.
- The main options page opens a separate '새 월드 시작 유전자형 설정' window. It stores a master enable flag, the default XenotypeDef DefName, and one exclusion/replacement rule per humanlike ThingDef race. Full-configuration presets copy all three pieces of data.
- The main options page has a '새 월드 시작 유전자형 설정' launcher for the dedicated `StartingPawnXenotypeSettingsWindow`, plus a 'LillyCustomXenotype 유전자 구성 편집' launcher for the dedicated `XenotypeGenePickerWindow`, and a '유전자 효과 설정 열기' launcher for the dedicated `GeneEffectSettingsWindow`; the main options page contains presets, targets and reapply controls only.
- The main options page has a '기존 폰에 즉시 반영' button. During a loaded game, it reapplies the current GeneDef configuration, applies selected race/xenotype targets to matching loaded pawns, refreshes existing gene carriers' gene and situational-thought caches, and reports the carrier count.
- Three independent, confirmation-protected reset actions are available: '스탯 초기화' resets every gene-effect option and mood value while preserving race/xenotype targets; '종족 초기화' clears only selected race targets; '유전자형 초기화' clears only selected xenotype targets. All three save and reapply settings.
- The gene-effect editor uses a fixed three-column layout from left to right: stat-category navigation, source-mod list, and selected entries. The category pane remains visible while browsing; selecting a category changes the middle and right panes rather than expanding an accordion. Global search automatically selects the first category containing a match.
- StatDef offset and factor entries in the right pane are grouped by the Def's native StatCategoryDef. Group labels and order come from the loaded game definitions (LabelCap and displayOrder); mod-added StatCategoryDefs are supported without a hard-coded category list. Each group can be independently collapsed, and its header shows enabled/total entries.
- Def-backed effect lists (stats, aptitudes, capacities, damage types, needs, hediffs, body parts and abilities) use checkboxes in the middle pane to select multiple source mods at once; the right pane combines entries from every checked mod. The pane provides '모드 전체 선택' and '모드 전체 해제' controls. Each effect category has its own independent checked-mod set. Core is the initial selection when available, otherwise the first alphabetical provider is selected. Item labels omit DefNames; hover tooltips retain DefName, source mod, PackageId and description. GeneDef numeric/Boolean fields and the mood setting show a single static 'Lilly Custom Gene' entry in the middle pane because those settings do not originate from external Def providers.
- Every category has its own entry scroll position, checked source-mod set and selection filter (All / Selected / Unselected). The two GeneDef field categories use the same filter and bulk controls without a source-mod pane.
- When a source mod is selected, the bulk controls select or clear entries matching the current global search for that mod. In the All Mods view, the same controls apply to all entries matching the current global search across every provider. They do not override the selected/unselected display filter.
- Effect changes are detected during drawing and trigger `SaveAndApply` once after the outer settings scroll view has ended.
- The main options page has a preset-name field with Save and Load controls. Load opens a FloatMenu listing user presets; selecting one replaces the complete settings snapshot, then saves and reapplies it.
- Every gene-effect category subwindow also has its own preset-name field with Save and Load controls. Its files are stored under `Config/Lilly Custom Gene/Presets/Subwindows/<category>/`; loading affects only that category and immediately saves/reapplies the resulting GeneDef configuration. These category presets remain separate from full-configuration presets.
- Presets are versioned XML files under `GenFilePaths.ConfigFolderPath/Lilly Custom Gene/Presets`. They include selected race/xenotype DefNames, the `CustomXenotypeGeneDefNames` list, all numeric/toggle/Boolean effect settings, protected BodyPartDefs and mood-effect settings.
- `GeneSettingsPresetManager` uses RimWorld Scribe for serialization, validates preset version and sanitizes names to prevent path traversal. A preset load rediscovers currently loaded Defs so new entries are appended with defaults while unavailable Defs remain harmlessly stored.
- The final category is now "생체 통계 및 기분 효과". It edits the GeneDef integer fields `biostatCpx`, `biostatMet` and `biostatArc` (defaults 0 / 10 / 0), as well as the gene-linked situational ThoughtDef. The mood toggle enables/disables the thought; its numeric setting is written to the first stage `baseMoodEffect`.
- The mood ThoughtDef uses `requiredGenes=LillyCustomGene`, `validWhileDespawned=true` and Baby/Child/Adult developmental stages. Its custom ThoughtWorker returns inactive when the setting is off or the configured value is zero.
- Applying mood settings clears GeneDef's cached description and invalidates each gene carrier's situational-thought cache, so the gene tooltip and Needs mood thoughts update during play.
- Pawn race targets are discovered from DefDatabase<ThingDef> where ThingDef.race is not null and ThingDef.race.Humanlike is true. Non-humanlike animals and mechanoids are excluded because they do not consistently use the human gene tracker.
- Xenotype targets are discovered from DefDatabase<XenotypeDef>.
- A selected XenotypeDef gets the custom GeneDef appended to its genes list, preserving the original list baseline.
- The PawnGenerator.GeneratePawn(PawnGenerationRequest) postfix applies the custom gene as a xenogene to generated pawns whose pawn.def.defName is selected.
- Existing living pawns are checked when settings are applied and every 250 game ticks by CustomGeneGameComponent, including after loading saved games.
- Duplicate addition is prevented by checking pawn.genes.GenesListForReading.
- `LillyCustomGene` uses the dedicated `LillyCustomGeneCategory` GeneCategoryDef, so it appears in its own xenotype-gene category rather than the uncategorized `기타` fallback.
- The custom gene is not randomly chosen by the game.
- Mod options discover current StatDef, SkillDef, PawnCapacityDef, DamageDef, NeedDef, HediffDef, BodyPartDef and AbilityDef records. NeedDef can be selected for either enablesNeeds or disablesNeeds. The '질병·부상 면역 부여' category writes HediffDefs to GeneDef.makeImmuneTo: it grants immunity to selected conditions; it neither adds those conditions nor removes ones already present. '상태 발생 차단' writes to GeneDef.hediffGiversCannotGive and blocks the selected HediffGiver sources from applying those conditions; it also does not remove existing conditions.
- Public numeric and Boolean instance fields on GeneDef are reflected into editable settings.
- GeneDef changes restore the captured XML baseline, then apply enabled entries. Enabled and disabled NeedDef lists both support checkbox selection and are serialized independently.
- Every mod-owned GeneDef that should not appear under the xenotype picker’s `기타` fallback must reference a valid `GeneCategoryDef` through `displayCategory`. Keep the category Def and its localized label in the mod's Defs/Language folders.

## Source layout

| File | Purpose |
|---|---|
| Source/LillyCustomGeneMod.cs | Mod entry, options page and settings launch buttons |
| Source/Settings/CustomGeneSettings.cs | ModSettings persistence, snapshot copying and dynamic Def/field discovery |
| Source/Settings/GeneSettingsPresetManager.cs | Versioned Scribe XML preset save/load and preset name validation |
| Source/Settings/GeneValueSetting.cs | Serializable numeric, toggle and Boolean field settings |
| Source/Settings/FixedPawnGeneSetting.cs | Per-FixedPawnDef XenotypeDef override and selected extra GeneDef list, serialized by DefName |
| Source/Compatibility/FixedPawnGenerateIntegration.cs | Optional reflection-only Fixed Pawn Generate detection and Harmony integration; no compile-time FPG reference |
| Source/UI/FixedPawnGeneSettingsWindow.cs | Searchable per-FixedPawnDef editor grouped by source mod, with XenotypeDef override and extra GeneDef selection |
| Source/Gene/GeneDefConfigurator.cs | GeneDef baseline, values, target XenotypeDef integration, LillyCustomXenotype composition, mood ThoughtDef configuration and pawn application |
| Source/Gene/ThoughtWorker_CustomGeneMood.cs | Enables/disables the custom gene's permanent mood thought from Mod Settings |
| Source/Patches/PawnGeneratorPatch.cs | Race-target gene injection after pawn generation |
| Source/Patches/StartingPawnXenotypePatch.cs | Optional LillyCustomXenotype default for new-world starting-pawn generation |
| Source/Gene/CustomGeneGameComponent.cs | Periodic check for existing/alternate-path pawns in active games |
| Source/UI/TargetDefPickerWindow.cs | ThingDef race and XenotypeDef target selector |
| Source/UI/XenotypeGenePickerWindow.cs | Two-column LillyCustomXenotype GeneDef picker with left source-mod list and right selected-mod genes |
| Source/UI/GeneEditorWindow.cs | Three-column gene-effect settings UI (category / source mod / selected entries), global search, per-category scroll/filter state, bulk selection controls, mood controls and numeric edit buffers |
| Defs/GeneDefs/CustomGene.xml | The custom GeneDef |
| Defs/GeneCategories/LillyCustomGeneCategory.xml | Dedicated GeneCategoryDef used by LillyCustomGene |
| Languages/Korean/DefInjected/GeneCategoryDef/LillyCustomGeneCategory.xml | Korean label for the dedicated gene category |
| Defs/ThoughtDefs/CustomGeneThoughts.xml | The gene-linked permanent mood ThoughtDef |
| Defs/XenotypeDefs/CustomXenotype.xml | The custom XenotypeDef |

## Important implementation cautions

- Do not move Assembly-CSharp.dll to _Data/Managed; this RimWorld 1.7 setup uses the game-root DLL.
- Do not add UnityEngine.CoreModule.dll; use UnityStubs.dll.
- Keep project and Harmony paths relative. Do not hardcode drive letters. Build.bat only requires the dotnet CLI; do not block SDK 11 when it can target net10.0.
- Keep Build.bat at repository root and point it at the actual project filename.
- Do not claim a successful local build unless compiled against RimWorld 1.7 reference assemblies.
- GeneDefConfigurator snapshots the loaded custom GeneDef values once and restores baseline before every configuration pass.
- ApplyToExistingPawns deliberately adds genes but does not remove them when a target is unchecked. Removing a gene could delete one manually assigned to a pawn.
- Race-targeted genes are added as xenogenes (AddGene(gene, true)). XenotypeDef targets use the game's native XenotypeDef gene application behavior.
- Reflected numeric fields are public float and int instance fields; reflected Boolean fields have a separate use-override switch and value switch.
- The mood ThoughtDef is defined in Defs/ThoughtDefs/CustomGeneThoughts.xml and is gated by Biotech. Keep its defName synchronized with GeneDefConfigurator.MoodThoughtDefName and its requiredGenes entry synchronized with the custom GeneDef.
- The biostat settings are dedicated integer ModSettings fields, applied directly to the public GeneDef integer fields after restoring the original GeneDef baseline. Their defaults match `CustomGene.xml` (0 / 10 / 0). Do not also expose these fields in `NumericGeneFields`; `EnsureDefaults` migrates enabled legacy generic entries and removes the three keys from that list.
- The mood option writes the configured value directly to ThoughtStage.baseMoodEffect (not MoodMultiplier), so GeneDef.DescriptionFull can display the actual value. Disabled/zero values set the stage to 0 and the custom ThoughtWorker returns Inactive to avoid a visible "+0" thought.
- Preset snapshots are deep-copied; do not share mutable list entries between live settings and the serialized snapshot.
- Dynamic Def lists initialize once per process after core Defs become available. The discovery-complete flag is intentionally not saved, so each game launch discovers new Defs contributed by the active mod list.
- Gene tracker recalculation is requested through the game's internal Notify_GenesChanged method after settings changes. The periodic pawn scan only checks for missing genes and does not repeatedly force cache recalculation. Some appearance, age activation and other external caches may still need pawn regeneration or a game reload to fully refresh.

## Validation checklist

1. Build with repository Build.bat.
2. Confirm LillyCustomGene and LillyCustomXenotype load with Biotech enabled.
3. Select a non-human pawn race, generate a pawn of that race, and verify the custom gene appears under xenogenes.
4. Select a XenotypeDef and generate/assign a pawn with that xenotype; verify the custom gene appears exactly once.
5. Edit one StatDef offset, one aptitude and one GeneDef scalar; verify only enabled fields change.
6. Toggle options off and verify the original XML baseline is restored after SaveAndApply.
7. Verify that no gene is injected when Biotech is inactive.

## Recent UI layout

- `TargetDefPickerWindow` reserves a 40-pixel footer for the built-in bottom close button. Do not extend its checkbox scroll rectangle into this footer.
- Gene effect configuration is opened from Mod Options in its own scrollable `GeneEffectSettingsWindow`.
- The editor's three columns are ordered left-to-right as '스텟 카테고리' → '모드 목록' → '선택 항목'. The left category list is always visible; Def-backed categories show the provider mods in the middle and only the chosen provider's rows on the right.
- GeneDef numeric/Boolean fields and the combined biostat/mood category use 'Lilly Custom Gene' as the sole middle-column entry, keeping the three-column layout consistent even when the data is not supplied by other mods.

## Search helper maintenance note

- `GeneEffectSettingsUI.IsVisible` performs its own case-insensitive checks through `Contains`; do not reintroduce calls to a removed `IsSearchMatch` helper.

## Target picker group heading style

- In `TargetDefPickerWindow`, each source-mod group title uses a dark teal background, a narrow cyan accent stripe and light text. Do not add a textual `출처 모드` prefix; selectable Def rows remain in the default style below the colored title.


## Gene-effect list browsing and Hediff semantics

- Def-backed lists use a middle source-mod checkbox list and a right single-column entry list, beside the fixed left category navigation pane. The initial checked provider defaults to Core when present, otherwise the first alphabetical mod. The middle pane has '모드 전체 선택' and '모드 전체 해제' actions.
- The filter buttons are independent per category: 전체, 선택됨, 미선택. Each category retains its own entry and mod-selector scroll positions.
- Bulk select/clear applies to the current source mod, or to all source mods when '모든 모드' is selected, and is limited to current global search results. The selected/unselected filter affects display only, not the scope of bulk changes.
- In the '질병·부상 면역 부여' category, checked HediffDefs are added to GeneDef.makeImmuneTo. This grants immunity; it does not apply the Hediff and does not remove an existing Hediff.
- In the '상태 발생 차단' category, checked HediffDefs are added to GeneDef.hediffGiversCannotGive. This blocks those conditions from being generated by HediffGiver sources; it does not remove existing Hediffs.
- In the '신체 부위 파괴 면역' category, checked BodyPartDefs are stored as `ProtectedBodyParts`. A Harmony postfix on `HediffSet.GetPartHealth` returns a minimum of 1 for those parts only when the pawn has an active `LillyCustomGene`. This prevents ordinary injury damage from causing the part to be converted into `Hediff_MissingPart`. Injuries still accumulate; existing missing parts and surgery/direct removal are not restored or blocked.


## Three-column gene-effect work-area height

- The three-column work area is sized dynamically from the remaining height of the dedicated window after the title, search and help rows.
- Keep an 8-pixel bottom inset; do not reintroduce a fixed pixel height or the old full-width accordion height calculation.
- The left category list, middle source-mod list and right selected-entry list each use their own scroll view, so the full available window height can be used without an outer scroll view.


## Independent reset controls

- `CustomGeneSettings.ResetEffectSettingsToDefaults()` resets every effect list, all three biostat values (0 / 10 / 0), and mood settings while preserving both target-selection lists. It then rediscovers loaded Defs so the lists remain populated with defaults.
- The '스탯 초기화' button is in the gene-effect editor header. It resets StatDef offsets/factors, aptitudes, capacities, damage factors, generic GeneDef numeric/Boolean overrides, the three biostat values, needs, Hediff immunity/prevention, abilities and mood configuration.
- '종족 초기화' clears only `SelectedRaceDefNames`; '유전자형 초기화' clears only `SelectedXenotypeDefNames`.
- Every reset asks for confirmation and saves/reapplies immediately. Existing `LillyCustomGene` instances on pawns are deliberately not removed. Resetting the settings does not delete preset files.


## Manual immediate reapplication and UI reset state

- '기존 폰에 즉시 반영' calls `GeneDefConfigurator.ReapplyAndRefreshExistingPawns()`. It requires an active loaded game with Biotech enabled, reapplies the live GeneDef configuration and refreshes gene/situational-thought caches through the existing `ApplyToExistingPawns(true)` flow.
- The same application pass adds LillyCustomGene to currently loaded pawns matching selected race/xenotype targets if they do not have it yet. The button reports the resulting number of living gene carriers.
- `GeneEffectSettingsUI.ResetViewState()` clears transient category scroll positions, mod selections, filters, search text and numeric edit buffers when effect settings are reset.


## Dedicated gene-effect window and row layout

- The Mod Options page launches `GeneEffectSettingsWindow` with the existing `GeneEffectSettingsUI` instance. Do not draw effect categories inline in the Mod Options page.
- The dedicated window passes its full contracted content rectangle directly to GeneEffectSettingsUI.Draw; the editor saves/applies edits after drawing.
- The three-column work area automatically fills the remaining vertical space below the title/search/help rows, leaving only an 8-pixel bottom inset. Do not add a fixed height or an outer scroll view that leaves unused space below the columns.
- Each of the left category pane, middle source-mod pane and right entry pane retains its own independent scroll view.
- Reusing the editor instance preserves search, selected category, per-category filters, each category's checked source-mod set and scroll positions when the window is reopened.
- Both numeric/value lists and toggle lists use `Mathf.Clamp(width * 0.31f, 216f, 304f)` for the middle source-mod pane (double the former width limits).
- Effect-row selection checkboxes must be drawn explicitly at the left edge using `Widgets.Checkbox`; text labels begin to their right. Avoid `Widgets.CheckboxLabeled` for these rows because its checkbox is positioned at the far right edge of the supplied Rect.


## Checkbox placement in effect rows

- In numeric Def lists and toggle Def lists, draw a standalone checkbox at the left edge using `Widgets.Checkbox`, then draw the entry name in a separate label rect beginning 30 pixels to the right.
- Make the label rect clickable with `Widgets.ButtonInvisible` so clicking the name still toggles the selection.
- Keep numeric entry fields aligned at the right; never use `Widgets.CheckboxLabeled` for these long Def rows because it draws the checkbox at the far right of the supplied rectangle.


## All Mods bulk selection

- In both numeric Def lists and toggle Def lists, bulk select/clear controls are available for every source scope, including `AllModsKey` ('모든 모드').
- For a single source mod, controls affect search-matching entries from that mod only. For '모든 모드', they affect all entries matching the current global search across every source mod.
- The Selected/Unselected filter is a display filter only; bulk actions still use the full current search-matching scope. Do not reintroduce the previous null action for All Mods.


## Protected body part destruction

- `ProtectedBodyParts` is a separate, preset-aware `List<GeneToggleSetting>` discovered from `DefDatabase<BodyPartDef>`. It is exposed in the effect editor as '신체 부위 파괴 면역', with the standard source-mod selector, search, filters and bulk controls.
- `GeneDefConfigurator.ApplyAll()` refreshes a HashSet of enabled BodyPartDef names. This avoids repeatedly scanning the setting list during health calculations.
- `HediffSet_ProtectedBodyPartPatch` postfixes `HediffSet.GetPartHealth`. For an active LillyCustomGene carrier and a selected BodyPartDef, a zero health result is clamped to 1 so `HediffSet.AddDirect` does not add a new `Hediff_MissingPart` from injury damage.
- The patch checks `PartIsMissing` first; it does not make an already missing part appear present. Surgical and direct missing-part additions are not blocked. Damage and injuries still apply and can still impair/kill the pawn by other means.
- The setting is disabled by default for all BodyPartDefs; users explicitly choose which parts to protect.


## Checkbox and numeric input row order

- Across the gene-effect editor, place every selection checkbox and numeric value input before its item/field name.
- Def-backed numeric effect rows and GeneDef numeric field rows use checkbox → numeric TextField → item name from left to right. The label remains clickable where the row supports selection toggling.
- The mood-effect value TextField must appear before the '기분 효과 수치' label.
- GeneDef Boolean rows place both controls before the field name: override checkbox → value checkbox → True/False indicator → field name. Never place the value checkbox at the far right after the field name.
- Gene toggle lists and the Xenotype gene picker keep their checkbox before the name; do not move these controls to the right edge.


## Three-column gene-effect editor layout

- The three panes are ordered left-to-right: '스텟 카테고리' → '모드 목록' → '선택 항목'.
- `GeneEffectSettingsUI.DrawCategorySelector` renders the left navigation list; selecting a row changes the current category and does not collapse or hide the category list.
- `DrawCategoryBody` renders the selected category in the remaining width. Def-backed list methods draw their source-mod selector in the middle and the filtered entry list on the right.
- `DrawBuiltInModColumn` displays the sole 'Lilly Custom Gene' provider for GeneDef numeric fields, GeneDef Boolean fields and the combined biostat/mood settings, preserving the same three-pane arrangement when no external Def provider exists.
- The three-column work area uses the height remaining in the window after the top controls, with an 8-pixel bottom inset; do not add a fixed height or the old `Categories.Length * HeaderHeight` accordion height calculation back.
- Search continues to select the first category with matches. Each category preserves its own mod selection, filter and entry scroll position; the left category pane has its own scroll state.


## Custom gene icon

- `Defs/GeneDefs/CustomGene.xml` uses the vanilla Biotech Deathless gene icon through `<iconPath>UI/Icons/Genes/Gene_Deathless</iconPath>`.
- Keep the icon path pointed at the vanilla Deathless gene texture; do not copy the copyrighted game texture into this repository.

## LillyCustomXenotype gene composition

- `CustomGeneSettings.CustomXenotypeGeneDefNames` stores the complete selected GeneDef DefName list for `LillyCustomXenotype`. It is Scribe-persisted and included in preset snapshot copy/load.
- The list defaults to the XML baseline gene `LillyCustomGene`. The one-time `customXenotypeGenesInitialized` migration flag seeds that default when loading older ModSettings or preset files that do not contain the new field; an intentionally empty saved list remains empty.
- `XenotypeGenePickerWindow` is launched separately from the existing target-Xenotype picker. It uses two vertical panes: the left pane lists `모든 모드` plus source mods, and the right pane lists genes for the selected source. The global search filters both panes by GeneDef label, DefName, description, source mod and PackageId. Mod selection and gene lists scroll independently; bulk select/clear affects only the visible search matches in the current source scope.
- Each GeneDef row displays `biostatCpx` (complexity), `biostatMet` (metabolic efficiency) and `biostatArc` (archite / user-facing "초자연적 능력") in a dedicated right-hand text column. Read the values from each GeneDef, not from the configurable LillyCustomGene settings.
- The top picker status row (`전체 유전자 | 검색 결과 | 선택 n개`) displays totals for all currently selected, loaded GeneDefs immediately after the selected count. This is the only location for aggregate totals. Category headers continue to show only their selected/total counts. Totals are raw sums; positive metabolic values include a plus sign. Unavailable DefNames remain counted separately but are excluded from sums because their GeneDefs are not loaded.
- `GeneDefConfigurator.ApplyAll()` first restores/updates target-Xenotype baselines through `ApplyXenotypeTargets`, then replaces only `LillyCustomXenotype.genes` with the selected, currently resolvable GeneDefs from `CustomXenotypeGeneDefNames`. Unavailable DefNames are retained in settings so a temporarily disabled mod does not erase the selection.
- This composition editor is independent from `SelectedXenotypeDefNames`, which still controls automatic addition of `LillyCustomGene` to other XenotypeDefs. Resetting target xenotypes or gene effects does not clear the custom xenotype's chosen composition.
- The selected composition affects newly generated pawns using `LillyCustomXenotype`. It does not retrofit genes onto already existing pawns; do not imply otherwise in UI text.

## LillyCustomXenotype picker two-column layout

- Keep the source-mod selector on the left and the GeneDef list on the right. Do not render mod headers in the right-hand gene list; the selected source mod is already identified by the left pane.
- The left pane includes `모든 모드` as the initial selection, followed by each source mod with selected/total counts. Group identity uses PackageId, not display name alone, so same-name mods remain distinct.
- The search field is global and filters both source-mod rows and right-hand gene rows. Search by mod name or PackageId makes the matching mod's genes visible; search by gene label, DefName or description narrows gene rows.
- Keep independent scroll positions for the left source list and right GeneDef list. Switching the selected source resets only the right list scroll.
- Bulk select/clear applies to the currently visible search results in the selected source scope (`모든 모드` or one source mod). Preserve selected DefNames from disabled/unloaded mods in settings.


## StatDef category grouping

- Only the StatDef-backed '스탯 가산' and '스탯 배율' lists use this inner grouping. Keep the outer three-column layout and source-mod selector unchanged.
- Group keys use StatDef.category.defName; display labels use StatCategoryDef.LabelCap and groups are ordered by StatCategoryDef.displayOrder. This automatically includes categories introduced by other loaded mods.
- Entries inside a group are ordered by descending StatDef.displayPriorityInCategory, then label and DefName.
- If a StatDef has no category, put it in the fallback '기타' group. Search matches both the stat label/DefName/mod/description and its category label/DefName.
- Each effect type (offset or factor) keeps its own independent expanded/collapsed state by category key. Category headers show enabled/total matching entries; the global All/Selected/Unselected filter continues to affect only displayed rows.
- Keep existing checkbox → numeric field → stat name row order, click-to-toggle label behavior, numeric buffers, tooltip details, bulk selection scope and SaveAndApply flow. No persistent settings schema change is needed.

## Independent effect subwindow presets

- Category IDs 0-13 map to the stable folders `StatOffsets`, `StatFactors`, `Aptitudes`, `CapacityOffsets`, `DamageFactors`, `NumericGeneFields`, `BooleanGeneFields`, `EnabledNeeds`, `DisabledNeeds`, `ImmuneHediffs`, `PreventHediffs`, `Abilities`, `ProtectedBodyParts` and `MoodEffect`. Category 13 is labelled "생체 통계 및 기분 효과"; retain the legacy `MoodEffect` folder so old subwindow presets remain available. Its snapshot stores three biostat values and both mood fields. Keep this order synchronized with `GeneEffectSettingsUI.Categories`.
- `GeneSettingsPresetManager.GetCategoryPresetNames`, `TrySaveCategory` and `TryLoadCategory` manage XML files under `Config/Lilly Custom Gene/Presets/Subwindows/<folder>/`. Do not mix these files with root-level whole-configuration presets.
- A category snapshot contains only the corresponding list or mood scalar fields. Numeric lists retain both Enabled and Value; Boolean gene fields retain UseOverride and Value; toggle lists retain Enabled.
- Loading a category preset merges entries by DefName/field key into the existing settings list. It updates only matching entries and appends saved entries that are not currently present, while retaining current entries omitted by an older preset. New definitions from currently loaded mods therefore retain their default/current settings.
- After a preset load, clear that category's numeric edit buffers before calling `LillyCustomGeneMod.SaveAndApply()` so stale text-field buffers cannot overwrite loaded values on the next GUI frame.
- The existing full-configuration preset behavior and file format remain unchanged.

## LillyCustomXenotype blue header text sizing

- Keep the source-mod selected row height at 32 px and gene-category blue header height at 34 px. The category blue background is drawn inside the full allocated header height.
- Do not use `Rect.ContractedBy(7f)` for the text label vertically: it reduces a 32 px row to an approximately 18 px label box and clips glyphs. In both `DrawModRow` and the gene-category header, inset the label horizontally only and preserve almost the full row height.
- When changing either header height, keep the mod list row layout/content height and gene-category scroll content height driven by the same constants so scrolling and hit areas stay aligned.

## LillyCustomXenotype gene picker checkbox placement

- In `XenotypeGenePickerWindow.DrawGeneList`, every gene row places its checkbox at the far left and the gene label to its right. Use `Widgets.Checkbox` at `row.x + 2f`, then place the label from `row.x + 32f` onward.
- Keep the gene label clickable with `Widgets.ButtonInvisible(labelRect)` so clicking the text toggles the same selection state. Do not use `Widgets.CheckboxLabeled` for these rows because it positions the checkbox at the far right of the supplied rectangle.
- Preserve the row tooltip, selected DefName list synchronization, per-change `SaveAndApply`, search scope and bulk select/clear behavior.

## LillyCustomXenotype gene category groups

- `GeneDef.displayCategory` is the native `GeneCategoryDef` that RimWorld uses to organize xenotype genes. Group the selected source's visible genes by `displayCategory.defName`; do not hard-code vanilla categories.
- Render each category as a clickable header with selected/visible counts. Headers toggle collapsed state independently and default to expanded.
- Sort category headers by descending `GeneCategoryDef.displayPriorityInXenotype`, matching `GeneUtility.SortGeneDefs`; sort genes inside each category by ascending `GeneDef.displayOrderInCategory`, then label and DefName.
- Search must also match `GeneCategoryDef.LabelCap` and its DefName, so a category search reveals all genes within that category.
- Preserve the gene row checkbox at the left (row.x + 2), label from row.x + 32, and label click-to-toggle behavior. Reserve a separate right-side column for the three biostat values so long gene names cannot overlap them. Keep per-gene tooltips, selected DefName synchronization, per-change SaveAndApply and the existing mod filter / bulk controls.
- Keep category totals based only on the selected genes within that category's currently displayed search/source scope. Keep the status-row total across all loaded selected genes, independent of current search or selected source mod. Use a wider integer accumulator for sums to avoid overflow and keep missing/unavailable GeneDefs out of totals.
- The right pane combines entries from every checked source mod in the left provider list. Gene category headers do not change the left source-mod checkbox grouping.

## LillyCustomXenotype selected-gene effects overview

- `XenotypeGenePickerWindow` places a '통계 보기' button in the top-right header. It opens `XenotypeGeneStatsWindow` with the current `CustomXenotypeGeneDefNames` selection.
- This window is definition-only. Never create a `Pawn`, call `PawnGenerator`, use a base-pawn baseline, or modify any registered `GeneDef` / real pawn while displaying this overview.
- Rebuild the report from every distinct selected DefName that currently resolves in `DefDatabase<GeneDef>`. Preserve unavailable names in settings, count them separately and omit them from effect aggregation.
- StatDef `statOffsets` and skill `aptitudes` are additive. `statFactors` and `damageFactors` for the same target are multiplicative. Keep conditional stat affecters separate by their own condition label and source gene; never merge them into unconditional totals.
- Group capacity modifiers by `PawnCapacityDef`: sum offsets and multiply post-factors. Keep `setMax`, `statFactorMod` and curve override/evaluation-stat values individually inspectable per source instead of pretending they have one simple sum.
- Aggregate same-chemical addiction, overdose and tolerance factors multiplicatively. Aggregate pain factors multiplicatively and pain offsets additively. Aggregate applicable food-poisoning, social-fight, aggro mental-break, missing-gene romance, prison-break and lovin factors multiplicatively; keep mental-break Def/MTB-day pairs and biological-age curves per gene.
- Include enabled/disabled Needs, `makeImmuneTo`, `hediffGiversCannotGive`, Abilities, forced/suppressed traits, disabled work tags, passion mods, mood thoughts, custom effect descriptions, resource effects, age effects, special immunity/behavior flags, and appearance/render/audio fields declared by RimWorld 1.7 `GeneDef`.
- Include the configured protected BodyPartDefs from `CustomGeneSettings.ProtectedBodyParts` only when selected genes contain `LillyCustomGene`; this is a mod-side Harmony effect, not a native `GeneDef` field.
- Each displayed row's tooltip identifies source GeneDefs and relevant raw values. Include `GeneDef.description` and `customEffectDescriptions` as references for custom or explanatory behavior. Do not read `GeneDef.DescriptionFull` here because its getter populates the registered Def's description cache.
- A gene whose `geneClass` is not `Verse.Gene` must be identified as custom code. Its runtime behavior cannot be guaranteed by static field aggregation; do not claim otherwise.
- Also expose the remaining GeneDef selection/presentation fields: prerequisite, exclusionTags, endogeneCategory, randomChosen, selectionWeight, canGenerateInGeneSet, marketValueFactor, selectionWeightFactorDarkSkin, selectionWeightCultist, symbolPack, labelShortAdj, displayCategory/order, iconPath, resourceGizmoType and the three gizmo visibility flags. Keep per-gene fields separate where no meaningful cross-gene aggregate exists.
- Numeric aggregate tooltips must show both the source GeneDefs and each contributing raw value. Capacity rows must retain every contributing offset/postFactor component and any setMax/curve/stat-factor override details.
- The report is an effect-definition summary, not a final pawn-stat simulation. Other genes, gene activity conditions, age, health, traits, external patches and custom C# implementations can change actual gameplay outcomes.
- The existing `GeneStatsPreviewWindow` remains a separate feature in the generic LillyCustomGene effect editor. It still creates its own normalized temporary base pawn for comparing LillyCustomGene settings; do not reuse it from the LillyCustomXenotype picker or confuse its baseline output with this definition-only summary.

## Base human pawn stat preview for the LillyCustomGene effect editor

- The gene-effect editor header opens `GeneStatsPreviewWindow` through the '통계 미리보기' button.
- The preview is independent of map pawns and colony state. It generates a temporary human Colonist-kind pawn with `PawnGenerationRequest` and fixed 30-year-old male settings, using a fixed `Rand.PushState` seed so the game's random sequence is restored after generation.
- Normalize the generated pawn before taking baseline values: remove every generated gene (including any added by pawn-generation patches), clear traits and backstories, reset every skill to level 0 / no passion, reset health, and destroy apparel, equipment and inventory. No map is used.
- Measure baseline StatDef values and PawnCapacityDef levels while the preview pawn has zero genes. Clone the current global `LillyCustomGene` with `MemberwiseClone`, deep-copy the mutable effect lists, and attach only that clone to the temporary pawn for the projected values. Never mutate the registered GeneDef to calculate the preview.
- The first preview version covers the GeneDef's configured `statOffsets`, `statFactors`, and `capMods` only. Stats are grouped with native `StatCategoryDef` labels and display order. Do not imply that abilities, needs, traits, hediff immunity, aptitudes, mood effects, or other effect types are reflected yet.
- The preview window compares the current GeneDef effect signature on draw and recomputes when it changes; the manual refresh button forces a recalculation. Closing the window removes the temporary pawn from WorldPawns if necessary and passes it to `WorldPawns.PassToWorld(..., PawnDiscardDecideMode.Discard)`, matching PawnGenerator's discard path so it does not remain as a free world pawn.
- Keep all temporary generation, cloned definitions and pawn references isolated from real pawns and DefDatabase. Do not add the preview pawn to a map or save it.


## Gene-effect category selection highlight

- In `GeneEffectSettingsUI.DrawCategorySelector`, draw category rows manually rather than relying on the default `Widgets.ButtonText` background.
- The selected category must be visually unmistakable: saturated teal row background, a 4-pixel cyan accent bar on the left, a diamond marker before its label and bright text.
- Non-selected rows use a subdued dark background and light-gray text; hovered rows use a separate neutral highlight via `Mouse.IsOver(row)`.
- Use `Widgets.ButtonInvisible(row)` for click handling so the custom background and label remain visible. Preserve independent scroll, category counts, tooltip and search auto-selection behavior.


## Multi-select source-mod pane

- Def-backed effect categories use `selectedModsByCategory` to retain a separate `HashSet<string>` of checked source-mod names per effect category. Do not return to the former single `selectedModByCategory` string state.
- `DrawModSelector` renders one checkbox per listed provider mod, plus '모드 전체 선택' and '모드 전체 해제' buttons. The initial selection is Core when present, otherwise the first alphabetical provider; an intentionally empty selection must remain empty.
- The right pane must combine entries from all checked providers. Its existing item-level search, All/Selected/Unselected filter, and '검색 항목 선택/해제' bulk actions operate only on that combined checked-mod scope.
- Selecting or clearing source mods resets the entry scroll for that category. The source-mod scroll remains independent.


## RimWorld 1.7 preview pawn generation API fixes

- `PawnGenerationRequest` in RimWorld 1.7 uses the exact named argument `developmentalStages`; do not use `allowedDevelopmentalStages` or the removed `newborn` argument. Generate the preview pawn with `DevelopmentalStage.Adult`.
- In this project, `Lilly.CustomGene.Gene` is also a namespace. Refer to the game's gene instance type explicitly as `Verse.Gene` in the preview window to avoid namespace/type resolution ambiguity.
- `PawnDiscardDecideMode` is in `RimWorld.Planet`; import that namespace (or qualify the enum) when calling `Find.WorldPawns.PassToWorld`.


## Optional Fixed Pawn Generate integration

- Fixed Pawn Generate is optional. Do not add its assembly as a compile-time reference or add it as a required mod dependency. Detect `FixedPawnGenerate.FixedPawnDef` and `FixedPawnGenerate.FixedPawnUtility` by reflection after Def loading.
- Enumerate only resolved entries from `DefDatabase<FixedPawnDef>.AllDefsListForReading`; abstract XML parent templates such as `PrecurePawnBase` are not included in that database. Inherited concrete child FixedPawnDefs are the editable targets.
- `FixedPawnGeneSettingsWindow` uses four vertical panes: left FixedPawnDef entries grouped under collapsible source-mod headers; middle-left GeneDef provider mods with an '전체 모드 표시' row; middle-right GeneDef checkboxes for the selected provider scope; far-right XenotypeDef selector with search and a '변경 안함' restore-original action. In the all-mods view, the GeneDef pane retains source-mod headers; in a single-mod view it shows only that provider's rows. Individual toggles and search-result bulk actions edit only the selected FixedPawnDef's `GeneDefNames`. Left source-mod headers remain collapsible even while the pawn search is active.
- The four-column layout keeps GeneDef selection and XenotypeDef selection independent. Choosing a XenotypeDef sets `OverrideXenotype=true` and stores its DefName; choosing `변경 안함` sets `OverrideXenotype=false` and leaves the original FixedPawnDef xenotype/custom xenotype intact. Do not interpret `변경 안함` as an empty/cleared xenotype. The far-right pane lists loaded XenotypeDefs, supports search by label/DefName/source mod/PackageId, and maintains an independent scroll position.
- Install Harmony postfixes dynamically on `FixedPawnUtility.ModifyRequest` and `FixedPawnUtility.ModifyPawn`. In the request postfix, use positional argument `__0` by ref and `__1` for the FixedPawnDef object. Apply an enabled XenotypeDef override to `PawnGenerationRequest.ForcedXenotype` and clear `ForcedCustomXenotype`; an empty saved XenotypeDefName explicitly clears both.
- In the ModifyPawn postfix, use `__0` for Pawn and `__1` for FixedPawnDef. Add selected GeneDefs as xenogenes only after Fixed Pawn Generate's own processing, then match its `forcedGenes` behavior by setting other genes in the same endogene category to be overridden by the selected gene.
- Persist selections by FixedPawnDef DefName, XenotypeDef DefName and GeneDef DefName in `CustomGeneSettings`. Deep-copy these entries in `CopyFrom` so full-configuration presets also include the optional FPG choices.
- These settings affect newly generated FPG pawns. Do not claim that a cached unique pawn is regenerated after settings change; `FixedPawnUtility.ModifyRequest` can return the already cached pawn before generation.


## Fixed Pawn Generate four-pane syntax repair

- `FixedPawnGeneSettingsWindow.DrawSourceModRow` must remain a complete method: after calculating `countText`, draw its label and tooltip, then close the method before declaring `DrawGeneChecklist`.
- The GeneDef checklist renderer is `DrawGeneChecklist`; do not leave any former inline renderer fragments after `DrawXenotypeSelector`. The latter must end with `Widgets.EndScrollView()` and its own closing brace before `DrawGeneCheckboxRow`.
- Keep the four panes in order: FixedPawnDef list, GeneDef provider mods, GeneDef checklist, XenotypeDef selector. The XenotypeDef pane's `변경 안함` option sets `OverrideXenotype=false` so original `xenotype` / `customXenotype` values are preserved.


## Reapplying Fixed Pawn Generate stored pawns

- The existing Mod Options button '기존 폰에 즉시 반영' runs GeneDefConfigurator.ReapplyAndRefreshExistingPawns() and then FixedPawnGenerateIntegration.ReapplyStoredPawns(out failedCount) when FPG is loaded.
- Enumerate existing FPG pawns from the optional FixedPawnUtility.Manager object's private spawnedPawns dictionary via reflection. Snapshot the dictionary before applying changes; do not call GenerateFixedPawnWithDef or replace Pawn objects.
- For each tracked pawn with a FixedPawnGeneSetting: if OverrideXenotype is enabled, apply the selected XenotypeDef through Pawn_GeneTracker.SetXenotype (or clear xenogenes for a legacy empty selection). If RestoreOriginalXenotype is enabled, restore the FixedPawnDef's original XenotypeDef or resolve/apply its named CustomXenotype. If the FixedPawnDef had no explicit xenotype, leave the pawn's naturally generated xenotype unchanged.
- RestoreOriginalXenotype is separate from OverrideXenotype so a setting created only for extra genes does not unexpectedly reset a pawn's xenotype. Selecting '변경 안함' sets OverrideXenotype=false and RestoreOriginalXenotype=true; selecting a XenotypeDef sets the latter false.
- Add the currently selected GeneDefs after any XenotypeDef replacement, using the same ApplyConfiguredGenes helper for generation and reapplication. Adding is idempotent and uses xenogenes.
- Do not remove unchecked GeneDefs from existing pawns: the mod cannot reliably distinguish genes previously added by this setting from genes independently granted by Fixed Pawn Generate, another mod, or gameplay. Changing a XenotypeDef itself replaces the pawn's xenogenes while preserving endogenes.
- Do not reapply FPG equipment, inventory, skills, traits, hediffs, appearance, names, relations, faction or custom worker behavior. The button changes only xenotype/gene state and current gene configuration caches.
- Custom Xenotype restoration uses reflection against CharacterCardUtility.CustomXenotypesForReading, Pawn_GeneTracker.SetXenotypeDirect, ClearXenogenes, xenotypeName and iconDef. Resolve the custom definition and required members before clearing existing xenogenes; if the game API cannot be resolved, leave the pawn unchanged and log a warning.


## About.xml feature overview

- Keep the About.xml description in Korean and understandable to players who do not know Def or C# terminology. Organize it by: added content, application targets, LillyCustomXenotype composition, all 14 gene-effect categories (including the combined biostat/mood category), immunity/prevention/body-part caveats, statistic preview limitations, full and per-category presets, independent reset groups, existing-pawn reapplication, optional Fixed Pawn Generate integration and compatibility.
- Explain separately that race targets apply LillyCustomGene to generated and existing matching humanlike pawns, XenotypeDef targets add the gene to the selected xenotype and matching existing pawns, and LillyCustomXenotype's chosen gene composition affects newly generated pawns of that xenotype.
- The '기존 폰에 즉시 반영' button refreshes existing LillyCustomGene carriers and, when FPG is loaded, updates tracked FPG pawns in place with the configured XenotypeDef/original XenotypeDef or custom xenotype and selected extra genes. It does not regenerate FPG equipment, skills, traits, names, relations or other pawn data. It does not delete unchecked extra genes from existing pawns.
- Keep the preview limitation explicit: only configured StatDef offsets/factors and PawnCapacityDef values are compared. It is not a complete simulation of every gene effect.
- When adding or removing user-facing behavior, update this About.xml feature guide, README.md, CHANGELOG.txt and this handoff note together.



## New-world starting-pawn xenotype settings window and request handling

- `CustomGeneSettings.AutoSetStartingPawnXenotype` is default-off. `StartingPawnDefaultXenotypeDefName` defaults to `LillyCustomXenotype`; `StartingPawnRaceRules` stores one `StartingPawnXenotypeRaceRule` per humanlike `ThingDef`, with either `UseReplacement=false` (leave the game's original starting xenotype) or `UseReplacement=true` plus a replacement XenotypeDef DefName. All values are Scribe-persisted and deep-copied by `CopyFrom`, so complete presets include them.
- `StartingPawnXenotypeSettingsWindow` edits the enable toggle, default XenotypeDef and race exception rows. Each race row uses two side-by-side `Widgets.RadioButtonLabeled` controls for '기본값 제외' and '유전자형 대체'; show the replacement XenotypeDef selector only when replacement mode is selected. The main Mod Options page only opens this dedicated window.
- `StartingPawnXenotypePatch.cs` postfixes `StartingPawnUtility.DefaultStartingPawnRequest` and `StartingPawnUtility.GetGenerationRequest(int)`. It only modifies `PawnGenerationContext.PlayerStarter` requests whose xenotype is the vanilla Baseline or a value previously assigned by this feature. It resolves the requested race from `request.KindDef.race` and ignores non-humanlike races.
- A race rule with `UseReplacement=false` restores the vanilla starting xenotype (Baseliner) and skips automatic assignment. A replacement rule uses its configured loaded XenotypeDef; a race without a rule uses the configured default. A missing Def leaves the request unchanged.
- The earlier getter-only behavior could leave an auto-assigned XenotypeDef cached in `StartingAndOptionalPawnGenerationRequests` even after the option was unchecked. `GetGenerationRequest` now re-evaluates those cached requests against the current setting and normalizes old auto-managed values back to Baseliner before applying the current rule. This is evaluated at read/generation time, not only when the default request is first created.
- When an indexed request is read again, `SyncAlreadyGeneratedStartingPawn` also checks the already displayed pawn at that index. If its current XenotypeDef is Baseliner or one of this feature's auto-managed types, it applies the request's newly resolved XenotypeDef through `pawn.genes.SetXenotype`. This brings a previously generated automatic starting pawn back in line after the setting is switched off or its race rule changes. Explicit selections remain protected by the index tracker.
- Explicit choices made through `CharacterCardUtility.SetupGenerationRequest` are tracked by starting-pawn index and never overwritten. Tracking follows `StartingPawnUtility.ReorderRequests` and clears when `ClearAllStartingPawns` resets the list. Other `SetGenerationRequest` changes, such as developmental-stage edits, are not marked as explicit xenotype choices.
- The patch does not target general `PawnGenerator.GeneratePawn` calls, so ordinary colonists, enemies and world pawns are unaffected. Biotech and a loaded selected XenotypeDef are required for the override.


## Selection filters and shared Lilly icon

- Keep the same display filter labels wherever a selectable list has a meaningful selected/unselected state: `전체`, `선택`, `선택 안함`.
- `XenotypeGenePickerWindow`: filter GeneDef rows after text search and active source-mod selection. Category counts and scroll content use filtered rows. Search-result bulk select/clear continues to affect the full text-search + mod-scope set, irrespective of display filter.
- `FixedPawnGeneSettingsWindow`: filter the per-FixedPawnDef extra GeneDef list and XenotypeDef choice list independently. Treat `변경 안함` as a virtual item that is selected when `OverrideXenotype=false`, and unselected when `OverrideXenotype=true`.
- `TargetDefPickerWindow`: filter target humanlike ThingDef and XenotypeDef checkbox rows. Bulk actions apply to the full text-search result set, independently of the filter.
- `GeneEditorWindow` already contains per-category selection filters; use the consistent labels above.
- Do not add selected/unselected filters to navigation-only panes, such as the selected source-mod pane or currently focused FixedPawnDef, because these aren't checkbox selections.
- Include the exact template asset at `Textures/Lilly_64.png`. Use `ContentFinder<Texture2D>.Get("Lilly_64", false)` for in-window glyphs; `ContentFinder` resolves the implicit `Textures/` root, so do not prefix the lookup string with another `Textures/` folder.
- `About.xml` sets `<modIconPath>Lilly_64</modIconPath>` so `ModMetaData.Icon` supplies the icon to the Mod Settings list.
- The custom `LillyCustomGene` and `LillyCustomXenotype` defs use `iconPath=Lilly_64`. Draw the same icon in this mod's gene and race/XenotypeDef selection lists. Do not globally rewrite icon fields on other mods' Defs; draw the common icon only in this mod's own UI.
