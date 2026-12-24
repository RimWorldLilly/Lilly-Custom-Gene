# Lilly Custom Gene

RimWorld 1.7 mod for configuring one custom gene through the in-game mod options.

## Features

- Adds one custom GeneDef: `LillyCustomGene`, assigned to its own `Lilly Custom Gene` (`릴리 커스텀 유전자`) gene category instead of the uncategorized/other group.
- Adds one custom XenotypeDef: LillyCustomXenotype, with an in-game gene-composition editor for selecting GeneDefs from every loaded mod.
- Adds editable GeneDef biostat settings for `biostatCpx`, `biostatMet` and `biostatArc` in the combined '생체 통계 및 기분 효과' category. Defaults match the XML values: 0 / 10 / 0.
- Adds a permanent gene-linked mood thought for LillyCustomGene in that same category; it can be enabled/disabled and its base mood effect value can be edited without restarting.
- Select any loaded humanlike pawn race (ThingDef with race != null and race.Humanlike) as an automatic gene target.
- Select any loaded XenotypeDef as an automatic gene target.
- Configure new-world starting-pawn xenotypes in a dedicated window: choose a default XenotypeDef (defaults to `LillyCustomXenotype`), then add per-humanlike-race rules to exclude that default or replace it with another XenotypeDef. The option is limited to starting-pawn generation/random regeneration; explicit character-card selections remain respected, and ordinary colonist, enemy and world-pawn generation is unaffected.
- When Fixed Pawn Generate is loaded, open an optional per-FixedPawnDef editor to select additional GeneDefs as xenogenes and choose a XenotypeDef from a dedicated fourth pane. The xenotype pane includes '변경 안함' to preserve the original FixedPawnDef xenotype/custom xenotype. The integration is reflection-based and does not make Fixed Pawn Generate a hard dependency.
- Select and persist the complete GeneDef list for LillyCustomXenotype in a searchable two-column window with source mods on the left and the selected mod's genes on the right. Gene rows are grouped under collapsible native GeneCategoryDef headers in the game's xenotype display order. Each gene row displays its complexity, metabolic efficiency and archite (초자연적 능력) values. The top status row places the summed biostat totals immediately after the selected gene count. Category headers continue to show only their selected/total counts. Checkboxes appear before gene names, and clicking a gene name also toggles its checkbox. Search includes category names, and bulk select/clear applies to visible search results in the selected source scope. The selected composition is applied to the XenotypeDef for newly generated pawns; existing pawns are not retroactively changed.
- Adds a top-right '통계 보기' action to the LillyCustomXenotype composer. It reads every selected GeneDef directly (no base pawn or live pawn), aggregates additive stats, multiplicative factors, capacities, damage factors and biostats, and lists gene-driven needs, immunities, traits, abilities, work restrictions, health/chemical/behavior effects, age curves, appearance and special effects. Hover rows to see source genes and detailed values; conditional effects and custom C# gene classes are kept distinct rather than falsely merged. It also reports prerequisites, exclusion tags, endogene category, generation/selection weights, market-value modifiers, gene icons/categories and resource gizmo rules per gene; values that are not safely additive or multiplicative remain separate. Numeric tooltips include each contributing gene's raw value.
- Race targets receive the gene as a xenogene after pawn generation.
- Xenotype targets receive the gene in their XenotypeDef.genes list.
- Prevents duplicate addition to pawns.
- Discovers loaded definitions for stat offsets/factors, skill aptitudes, pawn capacity offsets, damage factors, enabled/disabled needs, Hediff immunity, HediffGiver prevention, protected body parts and abilities.
- Groups StatDef offset/factor entries by their native StatCategoryDef in the right pane, using the game's category labels and display order. Mod-added stat categories are discovered automatically and each group can be collapsed independently.
- The '질병·부상 면역 부여' option grants immunity to selected conditions; it neither applies them nor removes existing conditions. '상태 발생 차단' prevents selected HediffGiver sources from applying conditions, but does not remove conditions already present.
- Reflects supported public numeric and Boolean fields on GeneDef. The three dedicated biostat fields are excluded from the generic numeric list to avoid duplicate controls.
- Supports enabling and disabling NeedDef entries independently, with both lists persisted in ModSettings.
- Saves configuration through RimWorld ModSettings.
- Supports named XML presets for backing up, sharing and restoring the complete configuration, including the selected genes in LillyCustomXenotype.
- Adds independent named presets to every gene-effect subwindow. Each category saves and loads only its own selections and numeric values; the existing full-configuration preset remains separate.
- Provides a manual '기존 폰에 즉시 반영' button to reapply GeneDef settings and refresh existing LillyCustomGene carriers and their caches during a loaded game.
- Provides a '신체 부위 파괴 면역' effect category: select BodyPartDefs that must not become missing from injury damage on active LillyCustomGene carriers. Injuries still apply; already missing parts and surgical/direct removal are not restored or blocked.
- Provides independent reset buttons for gene effects, target races and target xenotypes. Each reset affects only its own settings group and requires confirmation.
- Opens the gene-effect editor in a dedicated window from Mod Options, with a three-column layout from left to right: stat category navigation → source-mod list → selected entries. The three columns expand to fill the available window height; each column scrolls independently. The source-mod pane uses independent checkboxes, supports selecting multiple mods together, and provides mod-wide select/clear buttons. The right list combines entries from all checked mods; numeric rows remain checkbox → value input → name.
- Provides category filters for all/selected/unselected entries and bulk select/clear for the current search results within the checked source mods.
- Saves and reapplies effect changes automatically when settings are toggled or numeric values are edited.
- The three biostat values are saved in ModSettings, full-configuration presets and the combined category preset. The existing category preset folder remains `MoodEffect` so previously saved subwindow presets remain discoverable.
- The mood effect uses a requiredGenes ThoughtDef, so it is active only while LillyCustomGene is active on the pawn. Its option toggle removes the thought cleanly rather than leaving a zero-value entry.

## Compatibility

- RimWorld 1.7
- Biotech is required for gene functionality.
- Harmony 3.0 is used for pawn-generation patches. Fixed Pawn Generate support is optional and is detected at runtime; no Fixed Pawn Generate assembly reference is required to build or run without it. Build.bat checks for the dotnet CLI and lets the installed SDK select a compatible toolchain for the net10.0 target.

## Build

Run Build.bat from the mod root. It expects .NET SDK 10, Assembly-CSharp.dll and UnityStubs.dll in the RimWorld installation root, and Harmony 3.0 at the standard Workshop location. Paths are relative; no personal drive path is embedded.

## Important behavior

- Race-based application affects newly generated pawns. A lightweight GameComponent scan also handles pawns in loaded saves and pawns created through alternate generation paths.
- The optional starting-pawn xenotype window resolves the setting when each indexed starting-pawn request is read. Turning the option off normalizes prior auto-assigned requests and synchronizes an already generated automatic starting pawn to the game's starting xenotype when its request is read again; manually selected requests and pawns remain unchanged. Per-race exclusions use the vanilla starting xenotype, while replacement rules use their configured XenotypeDef.
- Xenotype selection edits loaded XenotypeDef.genes lists and also applies the gene to existing matching pawns. A GameComponent scan checks existing living pawns during play.
- Unselecting a target prevents future automatic application. It does not remove genes already added to existing pawns.
- The custom gene is not randomly selected by the game (selectionWeight=0, canGenerateInGeneSet=false).
- Definition options are discovered after core Defs load. Restart after changing the active mod list to refresh available options. Existing pawns are checked every 250 game ticks.

User presets are stored in `Config/Lilly Custom Gene/Presets`. Full-configuration presets are stored at the root and include targets plus all settings. Each effect subwindow has an independent preset folder under `Subwindows`, and loading one changes only that category. Saving an existing name overwrites that preset.

See AI_WORK_GUIDE.md for implementation details and handoff notes. The Fixed Pawn Generate four-pane editor's source-mod row method boundaries and gene-list renderer were repaired in v1.9.87 after a compile-time syntax error.


## LillyCustomXenotype selected gene effects

- The gene-composition window's top-right '통계 보기' button opens a separate scrollable overview of the effects supplied by the currently selected GeneDefs.
- This window never generates a pawn, uses a base-pawn baseline, or changes a real pawn. It reads the selected GeneDef definitions directly.
- Stat offsets and skill aptitudes are summed by target; factors for the same StatDef, DamageDef, chemical or other multiplicative value are multiplied. Capacity offsets/factors are grouped, while set-max and curve overrides remain separately identifiable.
- Conditional stat modifiers are shown per condition and source gene rather than merged with unconditional values. Needs, Hediff immunities, blocked HediffGivers, abilities, forced/suppressed traits, disabled work tags, special flags and appearance changes are listed with their source GeneDefs.
- The overview also includes the GeneDef's pain, food-poisoning, chemical, social/mental-break, lovin, resource, biological-age, mood-thought, biostat and custom-effect-description fields. If LillyCustomGene is selected, enabled protected body parts configured by this mod are included too.
- Hover each row to inspect the source GeneDefs, raw values and detailed set-max/curve information. Unloaded selected DefNames are counted separately and omitted from aggregation. Genes with custom C# classes or custom effect descriptions are identified; their code-defined behavior cannot always be reduced to a numeric total.
- The aggregation is a definition-level summary, not a simulation of a particular pawn's final stats. Conditions, gene activity state, other pawn traits/health, external patches and code-defined effects may affect gameplay results.

## Base pawn stat preview

- The separate gene-effect editor still includes a '통계 미리보기' window for comparing a normalized base human pawn with the current LillyCustomGene stat effects.
- The preview creates a temporary 30-year-old male humanlike pawn without using any pawn from the current map or colony. It clears generated genes, traits, backstories, skills, apparel, equipment, inventory and health conditions; all skills are reset to level 0 with no passion.
- The baseline is measured while the temporary pawn has no genes. The currently configured LillyCustomGene is then copied into a temporary GeneDef instance and attached only to that preview pawn to calculate the projected result. The game's registered GeneDef and real pawns are not modified by the preview.
- The preview currently reports configured StatDef offsets/factors and PawnCapacityDef changes, grouped by native stat category. Other gene-effect types are not included in this first version.
- The temporary pawn is not placed on a map. When the preview window closes, it is passed through RimWorld's discard path and removed from WorldPawns rather than being retained as a free world pawn. Recalculation uses a fixed random seed and does not consume the game's random sequence.


- In the gene-effect editor, all selection checkboxes and numeric value inputs are placed before their item names. Boolean GeneDef rows place both the override checkbox and the actual Boolean value checkbox before the field name; the mood-effect numeric input also precedes its label.


- The left gene-effect category navigation clearly distinguishes the active category with a saturated teal background, cyan accent bar, diamond marker and brighter label. Hovered rows use a separate subdued highlight.


- The source-mod pane in the gene-effect editor remembers an independent multi-selection for each effect category. Use '모드 전체 선택' and '모드 전체 해제' to control all currently listed providers; the right pane combines entries from every checked provider.


- Fixed the base-pawn stat preview to use RimWorld 1.7's exact `PawnGenerationRequest.developmentalStages` constructor parameter (not `allowedDevelopmentalStages`), while retaining the `DevelopmentalStage.Adult` value.


## Fixed Pawn Generate integration

- When Fixed Pawn Generate is loaded, the Mod Options page exposes a four-column editor for resolved (non-abstract) FixedPawnDef entries: collapsible FixedPawnDef source-mod groups; GeneDef source mods with an '전체 모드 표시' entry; the selected source's GeneDef checklist; and a dedicated XenotypeDef selector. The xenotype selector includes '변경 안함', which disables the override and preserves the original FixedPawnDef xenotype/custom xenotype.
- Each FixedPawnDef retains independent searchable multi-selection of additional GeneDefs to add as xenogenes and an independent XenotypeDef selection. Selecting a XenotypeDef replaces the original xenotype; selecting '변경 안함' restores the original FixedPawnDef behavior.
- The middle column's '전체 모드 표시' shows genes from every loaded provider, grouped by source-mod headers in the right pane. Search-result select/clear and individual checkboxes affect only the visible source scope; each FixedPawnDef retains its own selected GeneDef list.
- Xenotype overrides are applied to Fixed Pawn Generate's PawnGenerationRequest after its own request setup. Extra genes are applied after Fixed Pawn Generate's own forcedGenes processing.
- Settings are stored by FixedPawnDef / GeneDef / XenotypeDef DefName and included in complete configuration presets. Abstract XML parent templates such as `PrecurePawnBase` are not listed; their concrete inherited child defs are.
- Changes affect newly generated Fixed Pawn Generate pawns. Already generated unique pawns may be returned from Fixed Pawn Generate's cache and are not regenerated automatically.


- The existing '기존 폰에 즉시 반영' button also updates already tracked Fixed Pawn Generate pawns in place: it applies the selected XenotypeDef, or restores the original FixedPawnDef XenotypeDef/custom xenotype after explicitly choosing '변경 안함', then adds currently checked extra genes. It does not regenerate the pawn or reapply unrelated FPG data such as equipment, skills, traits, relations or identity. Unchecking an extra gene does not remove it from an existing pawn because its origin cannot be distinguished safely from genes granted by other mods.


## In-game feature guide

The mod's About.xml now contains the complete player-facing Korean overview, including race and xenotype targets, custom xenotype composition, every gene-effect category, preview limitations, presets and reset actions, existing-pawn reapplication, optional Fixed Pawn Generate support and compatibility notes.


## Selection filters

Selectable lists that have a real selected/unselected state use the same filters: **전체 / 선택 / 선택 안함**.

- The `LillyCustomXenotype` composition window filters the GeneDef list after the current text search and selected source-mod scope.
- The optional Fixed Pawn Generate editor filters both its extra-xenogene checklist and its XenotypeDef choice list. The virtual `변경 안함` row follows the same selected/unselected filter.
- The target race and target XenotypeDef windows filter their checkbox lists.
- The gene-effect editor already provides these filters for each effect category with selectable entries.

Bulk select/clear actions apply to the complete current text-search/source-mod result set, independently of the display filter. Changing a filter never changes saved selections.

## Shared Lilly icon

- The exact shared image from `RimWorldModBase/Textures/Lilly_64.png` is included at `Textures/Lilly_64.png`.
- `About.xml` uses `modIconPath=Lilly_64` for the Mod Settings list icon.
- The custom `LillyCustomGene` GeneDef and `LillyCustomXenotype` XenotypeDef use `iconPath=Lilly_64`.
- The mod's gene and race selection lists draw the same local Lilly icon next to entries. No other mod's ThingDef or GeneDef is modified globally.
