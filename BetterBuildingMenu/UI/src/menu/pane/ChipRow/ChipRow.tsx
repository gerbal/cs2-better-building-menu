import { useValue } from "bindings/panelValue";
import { useLocalization } from "cs2/l10n";
import { Button, Scrollable } from "cs2/ui";
import classNames from "classnames";
import { useState } from "react";
import { visibleCategories } from "domain/menu/vanillaMenuCategories";
import { isScopedToMenu, assetMenuScopeChipsFor, menuToRestore } from "domain/filters/assetMenuScopeChips";
import { toolbarEntityIndex } from "domain/menu/toolbarEntity";
import {
  ALL_CATEGORIES_KEYS,
  resolveVanillaLabel,
  vanillaCategoryNameKeys,
  vanillaMenuNameKeys,
} from "domain/presentation/vanillaServiceLabels";
import { clearAssetMenuScopeCommand, setAssetMenuCategoryCommand, vanillaMenuSelectedCommand } from "domain/commands";
import { useLabel } from "ui/useLabel";
import styles from "./chipRow.module.scss";
import {
  AssetMenu$,
  AssetMenuCategories$,
  AssetMenuCategory$,
  AssetMenuCategoryCounts$,
  OwnedAssetMenus$,
  SelectedAssetMenu$,
  send,
} from "bindings/bindings";

/** One row of the category picker: an id to fire, an icon to draw, a name to read. */
interface VanillaBuildMenuTab {
  id: string;
  icon: string;
  toolTip: string;
}

/**
 * The band that says what the player is looking at: which menu, and which
 * category within it. Identity only — the narrowing controls and the chips
 * that record them live in the control pane beside the results.
 */

// Only the category has a picker. The menu is picked from the toolbar, which is
// always on screen; a second list of the same menus here was a duplicate path.
type PickerId = "menuCategory" | null;

export const ChipRow = () => {
  const { translate } = useLocalization();
  const label = useLabel();
  const [picker, setPicker] = useState<PickerId>(null);

  const menu = useValue(AssetMenu$) ?? "";
  const menuCategory = useValue(AssetMenuCategory$) ?? "";
  const menuCategories = useValue(AssetMenuCategories$) ?? [];
  const menuCategoryCounts = useValue(AssetMenuCategoryCounts$) ?? [];
  const selectedIndex = toolbarEntityIndex(useValue(SelectedAssetMenu$));
  const ownedMenus = useValue(OwnedAssetMenus$) ?? [];

  const scopedToMenu = isScopedToMenu(menu);
  const restore = menuToRestore(menu, selectedIndex, ownedMenus);

  // One rule, in its own module so it can be tested: a chip is drawn only when
  // the state it writes is applied to the result. See assetMenuScopeChips.ts.
  const chips = assetMenuScopeChipsFor({
    menu,
    menuCategory,
    menuCategoryCount: menuCategories.length,
  });

  // The game's own word for a menu or a category. Two key families, not one —
  // see vanillaServiceLabels.ts.
  const lookup = (key: string) => translate(key, null);
  const menuLabel = (id: string) => resolveVanillaLabel(vanillaMenuNameKeys(id), lookup, id);
  const categoryLabel = (id: string) => resolveVanillaLabel(vanillaCategoryNameKeys(id), lookup, id);

  const fire = send;

  const togglePicker = (id: Exclude<PickerId, null>) =>
    setPicker((current) => (current === id ? null : id));

  // A chip with a picker opens it; one without (the menu) is a plain label.
  const renderBreadcrumb = (
    id: "menu" | "menuCategory",
    text: string,
    active: boolean,
    onClear: (() => void) | null,
    pickable: boolean
  ) => (
    <div className={classNames(styles.chip, styles.breadcrumb, active && styles.breadcrumbActive)} key={id}>
      {pickable ? (
        <Button
          className={styles.breadcrumbLabel}
          variant="icon"
          onSelect={() => togglePicker("menuCategory")}
          aria-label={text}
          title={text}
        >
          <span className={styles.chipText}>{text}</span>
          {/* U+25BC, not the small U+25BE — the game's font stack has no small
              triangles, so the breadcrumb carets drew as notdef boxes. */}
          <span className={styles.caret} aria-hidden="true">▼</span>
        </Button>
      ) : (
        <span className={styles.breadcrumbStatic} title={text}>
          <span className={styles.chipText}>{text}</span>
        </span>
      )}
      {onClear && (
        <Button
          className={styles.chipRemove}
          variant="icon"
          onSelect={onClear}
          aria-label={`${label("Tooltip.LABEL[BetterBuildingMenu.Remove]", "Remove")} ${text}`}
        >
          ×
        </Button>
      )}
    </div>
  );

  // The categories the strip shows. It hides one with nothing behind it, and
  // this is the same choice reached another way, so it is left out here too.
  const categoryTabs: VanillaBuildMenuTab[] = visibleCategories(menuCategories, menuCategoryCounts).map((category) => ({
    id: category.id,
    icon: category.icon,
    toolTip: categoryLabel(category.id),
  }));

  const openList = picker === "menuCategory" ? categoryTabs : null;

  const isChosen = (id: string) => id === menuCategory;

  const choose = (id: string) => {
    fire(setAssetMenuCategoryCommand(id));
    setPicker(null);
  };

  // The same word the strip's extra tab carries, because they are the same
  // choice reached two ways.
  const allCategoriesLabel = resolveVanillaLabel(ALL_CATEGORIES_KEYS, lookup, "All");
  const allMenusLabel = label("Tooltip.LABEL[BetterBuildingMenu.AllMenus]", "All menus");
  const restoreLabel = restore
    ? label("Tooltip.LABEL[BetterBuildingMenu.BackToMenu]", "Back to {0}").replace("{0}", menuLabel(restore.name))
    : "";

  return (
    <div className={styles.chipRow}>
      <div className={styles.chips}>
        {/* The menu the bottom-bar icon opened, as a chip you can drop: a
            toolbar icon is a shortcut to a preconfigured view, not a box the
            player is shut inside, and the scope it applies is otherwise
            invisible. */}
        {chips.menu
          && renderBreadcrumb(
            "menu",
            scopedToMenu ? menuLabel(menu) : allMenusLabel,
            false,
            scopedToMenu ? () => fire(clearAssetMenuScopeCommand()) : null,
            false
          )}

        {/* The way back to the menu still lit on the toolbar. The scope was dropped but
            the toolbar's selection could not be: it is what keeps the asset menu up, and
            pressing the lit button closes it. Scoping back is what that menu's open does. */}
        {chips.menu && restore && (
          <div className={classNames(styles.chip, styles.breadcrumb)} key="restore">
            <Button
              className={styles.breadcrumbLabel}
              variant="icon"
              onSelect={() => fire(vanillaMenuSelectedCommand(restore.index))}
              aria-label={restoreLabel}
              title={restoreLabel}
            >
              <span className={styles.chipText}>{restoreLabel}</span>
            </Button>
          </div>
        )}

        {/* The category within it, which the strip also picks. Two ways to one
            state on purpose: the strip is the fast one, and the chip is what
            makes this row a complete account of the scope. */}
        {chips.menuCategory
          && renderBreadcrumb(
            "menuCategory",
            menuCategory === "" ? allCategoriesLabel : categoryLabel(menuCategory),
            picker === "menuCategory",
            menuCategory === "" ? null : () => fire(setAssetMenuCategoryCommand("")),
            true
          )}

      </div>

      {openList && (
        // Absolutely positioned, so an open picker costs nothing in layout —
        // the same reason the rail's popovers replaced the drawers.
        <div className={styles.picker}>
          <Scrollable className={styles.pickerList} vertical trackVisibility="scrollable">
            {openList.map((tab) => (
              <Button
                key={tab.id}
                className={classNames(styles.pickerItem, isChosen(tab.id) && styles.pickerItemSelected)}
                variant="icon"
                onSelect={() => choose(tab.id)}
                aria-label={tab.toolTip}
              >
                <img className={styles.pickerIcon} src={tab.icon} alt="" aria-hidden="true" />
                <span className={styles.pickerLabel}>{tab.toolTip}</span>
              </Button>
            ))}
          </Scrollable>
        </div>
      )}
    </div>
  );
};
