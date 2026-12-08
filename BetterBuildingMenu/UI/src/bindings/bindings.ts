import { bindValue, trigger } from "cs2/api";
import mod from "../../mod.json";
import type { BuildingCatalogEntry, BuildingCatalogPage } from "domain/catalog/buildingCatalog";
import { nextSortState } from "domain/catalog/buildingCatalogContracts";
import type { SortColumn, SortState } from "domain/catalog/buildingCatalogContracts";
import type { AssetMenuFacetState } from "domain/filters/buildingCatalogFacets";
import type { AssetMenuMetricRangeState } from "domain/filters/assetMenuFilterSummary";
import { setSortColumnCommand, setSortDescendingCommand, type Command } from "domain/commands";
import type { OwnedAssetMenu } from "domain/menu/menuOwnership";
import type { MenuBranchCount, MenuCategoryTabs } from "domain/menu/menuProgression";
import { ASSET_MENU_CATALOG_DEFAULT, ASSET_MENU_DEFAULT_HEIGHT, ASSET_MENU_MAX_WIDTH } from "domain/sharedContracts.generated";
import { bindGameValue, GAME_BINDINGS } from "game/gameBindings";
import type { ToolbarEntity } from "domain/menu/toolbarEntity";
import { UPSTREAM_FINDIT_GROUP, UPSTREAM_SHOW_PANEL } from "domain/menu/upstreamFindIt";
import type { MenuCategoryCount, VanillaMenuCategory } from "domain/menu/vanillaMenuCategories";

/*
 * Every binding the UI reads, declared once with one fallback. A second
 * declaration is a second subscription and a chance to disagree about the
 * value shown before C# first publishes.
 */

// --- The catalog ------------------------------------------------------------

export type BuildingCatalogPageStatus = "indexing" | "ready" | "empty";
export type BuildingCatalogBindingPage = BuildingCatalogPage & { status?: BuildingCatalogPageStatus };

export const BuildingCatalog$ = bindValue<BuildingCatalogBindingPage | null>(mod.id, "BuildingCatalog", null);
export const CurrentSearch$ = bindValue<string>(mod.id, "CurrentSearch", "");
export const IsSearchLoading$ = bindValue<boolean>(mod.id, "IsSearchLoading", false);
export const BuildingCatalogMatchesElsewhere$ = bindValue<number>(mod.id, "BuildingCatalogMatchesElsewhere", 0);
// The order and the grouping live in the backend query, which outlives every
// component, so reading them back keeps each remount honest.
export const BuildingCatalogSortColumn$ = bindValue<SortColumn>(mod.id, "BuildingCatalogSortColumn", "Name");
export const BuildingCatalogSortDescending$ = bindValue<boolean>(mod.id, "BuildingCatalogSortDescending", false);
export const BuildingCatalogGroupBy$ = bindValue<string>(mod.id, "BuildingCatalogGroupBy", "menuCategory");
export const AssetMenuGroupDimensions$ = bindValue<string[]>(mod.id, "AssetMenuGroupDimensions", []);
// The level under the first grouping's groups as C# resolved it for this menu: the menu's
// own pick, or its default. "none", or a dimension id.
export const BuildingCatalogThenBy$ = bindValue<string>(mod.id, "BuildingCatalogThenBy", "none");
export const AssetMenuFacets$ = bindValue<AssetMenuFacetState | null>(mod.id, "AssetMenuFacets", null);
export const BuildingCatalogMetricRanges$ = bindValue<AssetMenuMetricRangeState | null>(mod.id, "BuildingCatalogMetricRanges", null);
/** The spread each metric has in the current view, in the selection's shape. */
export const BuildingCatalogMetricBounds$ = bindValue<AssetMenuMetricRangeState | null>(mod.id, "BuildingCatalogMetricBounds", null);
/** The table's metric columns some row in view has a figure for, by AssetMenuMetric id (cm-fc7x). Null, every column, until C# says. */
export const BuildingCatalogTableColumns$ = bindValue<string[] | null>(mod.id, "BuildingCatalogTableColumns", null);
/** The prefab the game has armed, drawn so the screen says what is about to be placed. */
export const ActivePrefabId$ = bindValue<number>(mod.id, "ActivePrefabId", 0);
export const AssetMenuMilestones$ = bindValue<string[]>(mod.id, "AssetMenuMilestones", []);
/** The game's own binding (MilestoneUISystem): the milestone the city has reached. */
export const AchievedMilestone$ = bindGameValue<number>(GAME_BINDINGS.achievedMilestone, 0);

// --- The menu and its strip -------------------------------------------------

export const AssetMenu$ = bindValue<string>(mod.id, "AssetMenu", "");
export const AssetMenuCategories$ = bindValue<VanillaMenuCategory[]>(mod.id, "AssetMenuCategories", []);
export const AssetMenuCategory$ = bindValue<string>(mod.id, "AssetMenuCategory", "");
export const AssetMenuCategoryCounts$ = bindValue<MenuCategoryCount[]>(mod.id, "AssetMenuCategoryCounts", []);
export const AssetMenuSchoolTier$ = bindValue<number>(mod.id, "AssetMenuSchoolTier", -1);
export const AssetMenuSchoolTierCounts$ = bindValue<MenuBranchCount[]>(mod.id, "AssetMenuSchoolTierCounts", []);
export const AssetMenuStripTabs$ = bindValue<MenuBranchCount[]>(mod.id, "AssetMenuStripTabs", []);
export const AssetMenuStripTab$ = bindValue<string[]>(mod.id, "AssetMenuStripTab", []);
// What a milestone has just unlocked, marked "new" for one visit to its menu (C#'s UnlockMarks):
// the prefab ids, the shown menu's categories that hold one, and its school-level and branch
// tabs that hold one (C#'s CatalogView.TabsHolding).
export const AssetMenuNewUnlocks$ = bindValue<number[]>(mod.id, "AssetMenuNewUnlocks", []);
export const AssetMenuNewUnlockCategories$ = bindValue<string[]>(mod.id, "AssetMenuNewUnlockCategories", []);
export const AssetMenuNewUnlockTabs$ = bindValue<string[]>(mod.id, "AssetMenuNewUnlockTabs", []);
export const AssetMenuExpandedCategories$ = bindValue<MenuCategoryTabs[]>(mod.id, "AssetMenuExpandedCategories", []);

// --- The asset menu ---------------------------------------------------------

// C#'s value from the start: before its first push, a 0 would draw the band at its floor.
export const AssetMenuWidth$ = bindValue<number>(mod.id, "AssetMenuWidth", ASSET_MENU_MAX_WIDTH);
/** The asset menu height the player last dragged to; see BuildingMenuUISystem.AssetMenuSize. */
export const AssetMenuHeight$ = bindValue<number>(mod.id, "AssetMenuHeight", ASSET_MENU_DEFAULT_HEIGHT);
/** The build menu's width the player chose, or fill; see BuildingMenuUISystem.AssetMenuSize. */
export const AssetMenuCatalogWidth$ = bindValue<number>(mod.id, "AssetMenuCatalogWidth", ASSET_MENU_CATALOG_DEFAULT);
/** Whether the control pane is shown beside the build menu. */
export const ControlPaneShown$ = bindValue<boolean>(mod.id, "ControlPaneShown", true);
/** The view the player last picked, kept across sessions; "" while none is. See BuildingMenuUISystem.SetAssetMenuViewMode. */
export const AssetMenuViewMode$ = bindValue<string>(mod.id, "AssetMenuViewMode", "");
export const AssetMenuTileSize$ = bindValue<number>(mod.id, "AssetMenuTileSize", 72);
/** True while the toolbar's open menu is one the asset menu takes over. */
export const OwnsCurrentMenu$ = bindValue<boolean>(mod.id, "OwnsCurrentMenu", false);
/** The toolbar menus C# takes over, so the UI can take one over in the frame it opens. See domain/menu/menuOwnership. */
export const OwnedAssetMenus$ = bindValue<OwnedAssetMenu[]>(mod.id, "OwnedAssetMenus", []);
/** The mod's replace-vanilla-menus setting: one switch for both pickers. */
export const ReplaceVanillaBuildMenu$ = bindValue<boolean>(mod.id, "ReplaceVanillaBuildMenu", false);

export interface BuildingExtensionMenuState {
  buildingName: string;
  entries: BuildingCatalogEntry[];
}

/** The catalog entries behind the selected building's upgrades; see BuildingExtensionMenu.cs. */
export const BuildingExtensionMenu$ = bindValue<BuildingExtensionMenuState>(
  mod.id,
  "BuildingExtensionMenu",
  { buildingName: "", entries: [] }
);

// --- The game's toolbar, and upstream Find It -------------------------------

export const SelectedAssetMenu$ = bindGameValue<ToolbarEntity | null>(GAME_BINDINGS.selectedAssetMenu, null);
export const SelectedThemes$ = bindGameValue<ToolbarEntity[]>(GAME_BINDINGS.selectedThemes, []);
// The game's pack selection, not ours: read so the rail shows what is ticked, and
// written so a rail toggle lands where vanilla's Pack row puts it. See
// domain/filters/assetPackSelection.
export const SelectedAssetPacks$ = bindGameValue<ToolbarEntity[]>(GAME_BINDINGS.selectedAssetPacks, []);
// The packs the game's Pack row lists: the toolbar CATEGORY's (ToolbarUISystem.BindPacks),
// not the menu's. Forwarded so the rail offers only the packs this row cannot reach.
export const AssetPackRow$ = bindGameValue<{ entity: ToolbarEntity }[]>(GAME_BINDINGS.assetPacks, []);
// Whether that category holds base-game and mod assets: the row draws its Base game and Mods
// toggles only beside a pack and only where these hold, and the rail marks a tick it does not draw.
export const CategoryHasVanillaAssets$ = bindGameValue<boolean>(GAME_BINDINGS.hasVanillaAssets, false);
export const CategoryHasModAssets$ = bindGameValue<boolean>(GAME_BINDINGS.hasModAssets, false);
export const VanillaSelected$ = bindGameValue<boolean>(GAME_BINDINGS.vanillaSelected, false);
export const ModsSelected$ = bindGameValue<boolean>(GAME_BINDINGS.modsSelected, false);
// Upstream Find It's panel, when that mod is installed; the fallback covers its
// absence. See assetMenuMount for why we yield to it.
export const FindItPanelShown$ = bindValue<boolean>(UPSTREAM_FINDIT_GROUP, UPSTREAM_SHOW_PANEL, false);

/** Sends a command to the mod's C# side. */
export function send(command: Command): void {
  trigger(mod.id, command.method, ...command.args);
}

/**
 * Sorts by a column: the next direction for it, sent as both halves. No local
 * echo, since the backend owns the order and publishes it back.
 */
export function sendSort(current: SortState, column: SortColumn): void {
  const next = nextSortState(current, column);

  send(setSortColumnCommand(next.column));
  send(setSortDescendingCommand(next.descending));
}
