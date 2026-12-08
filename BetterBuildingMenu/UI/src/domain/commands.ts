/**
 * Every command the UI sends, one builder per trigger. C#'s names and argument
 * types come from sharedContracts.generated.ts, so a builder that no longer
 * matches its registration fails the typecheck.
 */
import type { GroupDimensionId, MetricRangeId, SortColumn, TriggerArgs } from "./sharedContracts.generated";
import { joinEntityIndices, type VanillaToolbarState } from "./filters/vanillaToolbarSelection";
import type { ToolbarContentState } from "./filters/assetPackSelection";

type TriggerName = keyof TriggerArgs;

type TriggerCommand<K extends TriggerName> = { method: K; args: Readonly<TriggerArgs[K]> };

/** A command to the mod's C# side: a trigger it registers and the arguments that trigger reads. */
export type Command = { [K in TriggerName]: TriggerCommand<K> }[TriggerName];

function createTriggerCommand<K extends TriggerName>(method: K, ...args: TriggerArgs[K]): TriggerCommand<K> {
  return { method, args };
}

// --- Placing ----------------------------------------------------------------

/** Arms the prefab tool with this prefab; C# resolves the id through its index. */
export const setCurrentPrefabCommand = (prefabId: number): Command => createTriggerCommand("SetCurrentPrefab", prefabId);

// --- Search and the catalog window -------------------------------------------

export const searchChangedCommand = (value: string): Command => createTriggerCommand("SearchChanged", value);
/** Widens a search that found nothing here to the whole catalog. */
export const searchEverythingCommand = (): Command => createTriggerCommand("SearchEverything");
// Names the limit wanted, so a request sent twice (a double click, the scroll
// poll firing again before the answer lands) grows the window once. The backend
// still owns the step and the ceiling and clamps the request to both.
export const loadMoreCatalogCommand = (requestedLimit: number): Command =>
  createTriggerCommand("LoadMoreBuildingCatalog", requestedLimit);

// --- Order and grouping -----------------------------------------------------

export const setSortColumnCommand = (column: SortColumn): Command => createTriggerCommand("SetBuildingCatalogSortColumn", column);
export const setSortDescendingCommand = (descending: boolean): Command =>
  createTriggerCommand("SetBuildingCatalogSortDescending", descending);
export const setBuildingCatalogGroupByCommand = (dimension: GroupDimensionId): Command =>
  createTriggerCommand("SetBuildingCatalogGroupBy", dimension);
/** The second grouping, kept for the open menu. */
export const setBuildingCatalogThenByCommand = (dimension: GroupDimensionId): Command =>
  createTriggerCommand("SetBuildingCatalogThenBy", dimension);

// --- Filters ----------------------------------------------------------------

export const toggleAssetMenuFacetCommand = (facetId: string, optionId: string): Command =>
  createTriggerCommand("ToggleAssetMenuFacet", facetId, optionId);
export const setBuildingCatalogMetricRangeCommand = (id: MetricRangeId, minText: string, maxText: string): Command =>
  createTriggerCommand("SetBuildingCatalogMetricRange", id, minText, maxText);
export const clearBuildingCatalogMetricRangesCommand = (): Command => createTriggerCommand("ClearBuildingCatalogMetricRanges");
export const clearAssetMenuFiltersCommand = (): Command => createTriggerCommand("ClearAssetMenuFilters");

// --- The menu and its strip -------------------------------------------------

export const setAssetMenuCategoryCommand = (category: string): Command => createTriggerCommand("SetAssetMenuCategory", category);
export const setAssetMenuStripTabCommand = (tab: string): Command => createTriggerCommand("SetAssetMenuStripTab", tab);
export const setAssetMenuSchoolTierCommand = (tier: number): Command => createTriggerCommand("SetAssetMenuSchoolTier", tier);
export const clearAssetMenuScopeCommand = (): Command => createTriggerCommand("ClearAssetMenuScope");
/** Puts the menu back the way it opens. */
export const resetAssetMenuCommand = (): Command => createTriggerCommand("ResetAssetMenu");

// --- The asset menu's size and view -----------------------------------------

/** A height to draw now; C# keeps it once the drag commits. */
export const setAssetMenuHeightCommand = (height: number): Command => createTriggerCommand("SetAssetMenuHeight", height);
export const commitAssetMenuHeightCommand = (): Command => createTriggerCommand("CommitAssetMenuHeight");
/** A width to draw now; C# keeps it once the drag commits. */
export const setAssetMenuCatalogWidthCommand = (width: number): Command => createTriggerCommand("SetAssetMenuCatalogWidth", width);
export const commitAssetMenuCatalogWidthCommand = (): Command => createTriggerCommand("CommitAssetMenuCatalogWidth");
export const setControlPaneShownCommand = (shown: boolean): Command => createTriggerCommand("SetControlPaneShown", shown);
/** The view the player picked, or "" for none, which C# keeps for the next session. */
export const setAssetMenuViewModeCommand = (viewMode: string): Command => createTriggerCommand("SetAssetMenuViewMode", viewMode);

// --- The game's toolbar, forwarded ------------------------------------------

/** Hands a toolbar menu selection to the backend, which resolves its preset. */
export const vanillaMenuSelectedCommand = (entityIndex: number): Command => createTriggerCommand("VanillaMenuSelected", entityIndex);

/** Tells the backend the toolbar dropped its menu, so the asset menu should go too. */
export const vanillaMenuDeselectedCommand = (): Command => createTriggerCommand("VanillaMenuDeselected");

/**
 * Sent just before the game's Base game, Mods or pack toggle, with the Content state
 * that toggle leaves. The toggle re-arms from a binding a BBM arm never updates: it
 * arms the open category's first asset when none is armed, and swaps a card BBM
 * armed. The backend keeps the menu open through it; it takes the state now because
 * the game's bindings reach it only a frame or more later. See ContentToggleGuard.
 */
export const guardToolbarContentToggleCommand = (after: Readonly<ToolbarContentState>): Command =>
  createTriggerCommand("GuardToolbarContentToggle", joinEntityIndices(after.packs), after.vanillaSelected, after.modsSelected);

/**
 * Sent right after the game's toggle, in the same handler: the backend disarms what
 * the toggle armed where nothing was, and puts back the card BBM had armed where the
 * new state still shows it, before the game's next frame.
 */
export const settleToolbarContentToggleCommand = (): Command => createTriggerCommand("SettleToolbarContentToggle");

/** Hands the game's filter row to the backend, which applies vanilla's own rule to it. */
export const setVanillaToolbarSelectionCommand = (state: VanillaToolbarState): Command =>
  createTriggerCommand(
    "SetVanillaToolbarSelection",
    joinEntityIndices(state.themes),
    joinEntityIndices(state.packs),
    state.vanillaSelected,
    state.modsSelected,
  );

/**
 * Hands the backend the packs the game's Pack row lists now, comma-joined, and whether the
 * toolbar category holds base-game and mod assets. Apart from the selection: the row decides
 * which packs the rail offers and which ticks it marks, not what is filtered.
 */
export const setToolbarPackRowCommand = (joined: string, hasVanillaAssets: boolean, hasModAssets: boolean): Command =>
  createTriggerCommand("SetToolbarPackRow", joined, hasVanillaAssets, hasModAssets);

// --- The game's own triggers ------------------------------------------------
// The game registers these, not this mod's C#, so they are named here rather than generated.

/** The binding group of the game's toolbar. */
export const TOOLBAR_TRIGGER_GROUP = "toolbar";
/** Drops the toolbar's open menu and the asset selected in it. */
export const CLEAR_ASSET_SELECTION_TRIGGER = "clearAssetSelection";
/** The filter row's Vanilla toggle; takes its new state. */
export const SET_VANILLA_SELECTED_TRIGGER = "setVanillaSelected";
/** The filter row's Mods toggle; takes its new state. */
export const SET_MODS_SELECTED_TRIGGER = "setModsSelected";
/** The filter row's pack selection; takes the selected packs' entities. */
export const SET_SELECTED_ASSET_PACKS_TRIGGER = "setSelectedAssetPacks";
