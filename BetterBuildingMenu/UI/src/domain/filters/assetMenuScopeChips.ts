import { ownedMenuName, type OwnedAssetMenu } from "../menu/menuOwnership";

/**
 * Which navigation chips the current scope justifies drawing. One rule, and it
 * is the whole module: a chip is drawn only when the state it writes is
 * actually applied to the result.
 */

export interface AssetMenuScopeState {
  /** The vanilla menu the asset menu is scoped to. Empty means the whole catalog. */
  menu?: string | null;
  /** The category within that menu. Empty means all of them. */
  menuCategory?: string | null;
  /** How many categories the scoped menu has. */
  menuCategoryCount?: number | null;
}

export interface AssetMenuScopeChips {
  /** The menu chip — picks a menu, and offers to drop the one that is set. */
  menu: boolean;
  /** The category chip — picks among the scoped menu's categories. */
  menuCategory: boolean;
}

/** Whether the asset menu stands in for one of the game's menus, not the whole catalog. */
export function isScopedToMenu(menu: string | null | undefined): boolean {
  return typeof menu === "string" && menu.trim() !== "";
}

export function assetMenuScopeChipsFor(state: AssetMenuScopeState | null | undefined): AssetMenuScopeChips {
  const scoped = isScopedToMenu(state?.menu);

  return {
    menu: true,
    menuCategory: scoped && (state?.menuCategoryCount ?? 0) > 1,
  };
}

/**
 * The toolbar menu an unscoped asset menu can go back to: the one lit on the toolbar,
 * while the asset menu stands in for it. Null while a menu is scoped, or with no such menu.
 * Dropping the scope leaves that button lit, and has to: the game shows the asset menu only
 * while its toolbar has a selection. See docs/design-notes.md, "All menus under a lit toolbar button".
 */
export function menuToRestore(
  menu: string | null | undefined,
  selectedIndex: number | null,
  owned: readonly OwnedAssetMenu[]
): OwnedAssetMenu | null {
  if (isScopedToMenu(menu) || selectedIndex === null) {
    return null;
  }

  const name = ownedMenuName(selectedIndex, owned);

  return name === null ? null : { index: selectedIndex, name };
}
