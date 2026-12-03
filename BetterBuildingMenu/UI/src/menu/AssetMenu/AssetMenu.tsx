import classNames from "classnames";

import { AssetMenuResults } from "menu/results/AssetMenuResults/AssetMenuResults";
import { ControlPane } from "menu/pane/ControlPane/ControlPane";
import { AssetMenuHeader } from "menu/AssetMenu/AssetMenuHeader";
import { AssetMenuResizeHandle, useAssetMenuHeight } from "menu/AssetMenuResizeHandle/AssetMenuResizeHandle";
import { AssetMenuWidthHandle, AssetMenuWidthReach, useAssetMenuWidthDrag } from "menu/AssetMenuWidthHandle/AssetMenuWidthHandle";
import { VanillaTabBarHost } from "extensions/VanillaTabBarHost/VanillaTabBarHost";
import { useVanillaLayoutForAssetMenu } from "menu/AssetMenu/vanillaLayout";
import { useAssetMenuLayout } from "menu/useAssetMenuLayout";
import { useAssetMenuShown } from "menu/AssetMenu/assetMenuShown";
import { ASSET_MENU_WIDTH_HANDLE_REACH, catalogLayoutWidth } from "domain/layout/assetMenuLayout";

import styles from "menu/AssetMenu/assetMenu.module.scss";
import { vanillaClasses } from "game/vanillaModules";

const AssetMenuTheme = vanillaClasses("assetMenuClasses");

/**
 * The build menu, rendered from inside the game's own `AssetMenu` extension
 * point, so the GAME decides when it exists and no gap is left for the vanilla
 * grid. The slot's `overflow: visible` lets the row below state its own width.
 */
export interface AssetMenuProps {
  /**
   * The game's own menu close, from the AssetMenu extension point. Optional, so
   * the asset menu still renders if the game mounts it without one; the X then
   * does not draw. See AssetMenuHeader.
   */
  onClose?: () => void;
}

export const AssetMenu = ({ onClose }: AssetMenuProps) => {
  // False while the menu is kept built but out of the document: see KeptAssetMenu.
  const shown = useAssetMenuShown();
  const layout = useAssetMenuLayout();
  const { menuWidth, rowWidth, paneShown } = layout;
  const { height: catalogHeight, isResizing, beginResize, blocker } = useAssetMenuHeight(shown);
  const widthDrag = useAssetMenuWidthDrag(layout, Date.now, shown);
  // The header's small and large modes, judged against the menu plus the pane.
  // Their classes carry no rules, so neither changes what is drawn.
  const headerWidth = catalogLayoutWidth(menuWidth);

  // The two patches on vanilla's own layout — the column trio left-aligned,
  // the toolbar sunk beneath the control pane — live with their reasons in
  // vanillaLayout.ts.
  useVanillaLayoutForAssetMenu(shown);

  return (
    <>
      {blocker}
      {widthDrag.blocker}
      {/* The width is stated here rather than inherited: this row is wider
          than the slot, and the slot's `overflow: visible` is what allows it.
          It is the build menu and the pane and nothing more, so no empty
          stretch of it is left to take the mouse. */}
      <div className={classNames(styles.assetMenuRow)} style={{ width: rowWidth + "rem" }}>
        <div className={styles.toolContainer} style={{ width: menuWidth + "rem" }}>
          <AssetMenuResizeHandle active={isResizing} onBeginResize={beginResize} />
          <div className={styles.topBar}>
            <AssetMenuHeader small={headerWidth <= 685} large={headerWidth >= 850} onClose={onClose} />
            {/* Other mods' buttons: mounted only while shown, so their code
                does not run behind a closed menu. */}
            {shown && <VanillaTabBarHost onClose={onClose} />}
          </div>
          <div
            className={classNames(styles.content, AssetMenuTheme.assetPanel)}
            style={{ height: `${catalogHeight}rem` }}
          >
            <AssetMenuResults />
            <AssetMenuWidthHandle
              active={widthDrag.isResizing}
              hovered={widthDrag.isHovered}
              hoverProps={widthDrag.hoverProps}
              onBeginResize={widthDrag.beginResize}
            />
          </div>
          {/* Only beside the pane: with it hidden the menu may reach the band's
              edge, and nothing may go past that over the social icons. */}
          {paneShown && (
            <AssetMenuWidthReach
              active={widthDrag.isResizing}
              hovered={widthDrag.isHovered}
              hoverProps={widthDrag.hoverProps}
              onBeginResize={(event) => widthDrag.beginResize(event, ASSET_MENU_WIDTH_HANDLE_REACH)}
            />
          )}
        </div>
        {paneShown && <ControlPane />}
      </div>
    </>
  );
};
