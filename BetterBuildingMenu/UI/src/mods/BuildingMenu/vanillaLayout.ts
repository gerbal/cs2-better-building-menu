import { useEffect } from "react";
import { vanillaClasses, type VanillaModuleKey } from "game/vanillaModules";
import { firstClassToken, setInlineStyle } from "./vanillaLayoutPure";

/** A class the game's stylesheet module exports, or null — never a guess. */
export function vanillaClass(sheet: VanillaModuleKey, key: string): string | null {
  return firstClassToken(vanillaClasses(sheet)[key]);
}

/** Vanilla's `.toolLayout`: the side + main + side trio the menu sits in. */
export function findVanillaToolLayout(doc: Document): HTMLElement | null {
  const cls = vanillaClass("gameMainScreenClasses", "toolLayout");

  return cls ? doc.querySelector<HTMLElement>(`.${cls}`) : null;
}

/**
 * Vanilla's bottom toolbar: a CHILD of `game-main-screen`, because the pair
 * whose paint order we change are defined by being siblings, and matched on the
 * module's own class, because a prefix on a hashed name also matches ours.
 */
export function findVanillaToolbar(doc: Document): HTMLElement | null {
  const screenClass = vanillaClass("gameMainScreenClasses", "gameMainScreen");
  const toolbarClass = vanillaClass("toolbarClasses", "toolbar");

  if (!screenClass || !toolbarClass) {
    return null;
  }

  const screen = doc.querySelector<HTMLElement>(`.${screenClass}`);

  if (!screen) {
    return null;
  }

  for (const child of Array.from(screen.children)) {
    if (child instanceof HTMLElement && child.classList.contains(toolbarClass)) {
      return child;
    }
  }

  return null;
}

/**
 * The two patches vanilla's layout needs while the asset menu is open, applied
 * while it is shown and undone when it is hidden or unmounted: `toolLayout`
 * left-aligned, and the toolbar sunk below us. See docs/design-notes.md,
 * "Patching vanilla's layout for the asset menu".
 */
export function useVanillaLayoutForAssetMenu(shown = true): void {
  useEffect(() => {
    if (!shown) {
      return;
    }

    const restores: Array<() => void> = [];
    const layout = findVanillaToolLayout(document);
    const toolbar = findVanillaToolbar(document);

    if (layout) {
      restores.push(setInlineStyle(layout, "justifyContent", "flex-start"));
    }

    if (toolbar) {
      restores.push(setInlineStyle(toolbar, "zIndex", "-1"));
    }

    return () => {
      for (const restore of restores) {
        restore();
      }
    };
  }, [shown]);
}
