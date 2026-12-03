import { useValue } from "bindings/panelValue";

import { assetMenuBandWidth, assetMenuRowWidth, resolveCatalogWidth } from "domain/layout/assetMenuLayout";
import { useTextScale } from "bindings/gameSettings";
import { useViewportWidthRem } from "ui/useViewportWidthRem";
import { AssetMenuCatalogWidth$, AssetMenuWidth$, ControlPaneShown$ } from "bindings/bindings";

/** The asset menu's widths as drawn now, in rem. */
export interface AssetMenuLayout {
  /**
   * The band the row may fill: C#'s AssetMenuWidth and the UI's chrome, less what the
   * text scale takes, give or take the screen's width beyond or short of 1920 rem.
   */
  bandWidth: number;
  /** The build menu: the player's width, or the room beside the pane by default. */
  menuWidth: number;
  /** The row: the build menu and, while shown, the control pane beside it. */
  rowWidth: number;
  paneShown: boolean;
}

/**
 * One reading of the bindings that decide the asset menu's widths. The asset
 * menu draws with it and the catalog budgets its table with it, so the two
 * cannot disagree mid-drag.
 */
export function useAssetMenuLayout(): AssetMenuLayout {
  const bandWidth = assetMenuBandWidth(useValue(AssetMenuWidth$), useTextScale(), useViewportWidthRem());
  const chosenWidth = useValue(AssetMenuCatalogWidth$);
  const paneShown = useValue(ControlPaneShown$);
  const menuWidth = resolveCatalogWidth(chosenWidth, bandWidth, paneShown);

  return { bandWidth, menuWidth, rowWidth: assetMenuRowWidth(menuWidth, paneShown), paneShown };
}
