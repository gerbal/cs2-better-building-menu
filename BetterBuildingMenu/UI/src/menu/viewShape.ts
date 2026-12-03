import { getAssetMenuView } from "domain/menu/assetMenuViewStore";
import type { GroupDimensionId } from "domain/catalog/buildingGroups";
import { chooseViewMode } from "domain/menu/viewModeChoice";
import { AssetMenuViewMode$, BuildingCatalogGroupBy$ } from "bindings/bindings";
import type { CatalogViewMode } from "menu/results/GroupedResults/GroupedResults";
import { DEFAULT_VIEW_MODE } from "menu/results/GroupedResults/ViewModeBar";
import { useValue } from "bindings/panelValue";
import { useAssetMenuView } from "menu/useAssetMenuView";

/** What the catalog is drawn as: its view and its grouping. */
export interface ViewShape {
  viewMode: CatalogViewMode;
  groupBy: GroupDimensionId;
}

/**
 * One rule for every reader, so the catalog, the pane and the kept menu cannot
 * disagree: the view as chooseViewMode picks it, and the grouping C# resolved
 * (the player's choice, or the menu's default), the game's categories until it says.
 */
const shapeOf = (sessionPick: string, stored: string | null | undefined, groupBy: string | null | undefined): ViewShape => ({
  viewMode: chooseViewMode(sessionPick, stored, DEFAULT_VIEW_MODE),
  groupBy: (groupBy || "menuCategory") as GroupDimensionId,
});

/**
 * The view shape a component draws, held still in a frozen kept panel. The pick is
 * the shared store's, not useState: the pane is the catalog's sibling, and the pick
 * outlives the remount that placing a building causes.
 */
export function useViewShape(): ViewShape {
  return shapeOf(useAssetMenuView((view) => view.viewMode), useValue(AssetMenuViewMode$), useValue(BuildingCatalogGroupBy$));
}

/** The view shape the live store and bindings hold now, for code that runs outside a render. */
export function currentViewShape(): ViewShape {
  return shapeOf(getAssetMenuView().viewMode, AssetMenuViewMode$.value, BuildingCatalogGroupBy$.value);
}
