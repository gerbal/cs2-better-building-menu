import { useMemo } from "react";
import { AssetMenuNewUnlockCategories$, AssetMenuNewUnlockTabs$, AssetMenuNewUnlocks$ } from "bindings/bindings";
import { useValue } from "bindings/panelValue";

const NONE: ReadonlySet<never> = new Set();

/**
 * The prefab ids marked "new": what a milestone has just unlocked, for one visit to
 * its menu (see C#'s UnlockMarks). One set per binding value, so a view reads it
 * once and hands each memoised tile a boolean.
 */
export function useNewUnlocks(): ReadonlySet<number> {
  const ids = useValue(AssetMenuNewUnlocks$);

  return useMemo(() => (ids.length > 0 ? new Set(ids) : NONE), [ids]);
}

/** The shown menu's categories that hold a "new" asset: the strip tabs to pip. */
export function useNewUnlockCategories(): ReadonlySet<string> {
  const categories = useValue(AssetMenuNewUnlockCategories$);

  return useMemo(() => (categories.length > 0 ? new Set(categories) : NONE), [categories]);
}

/**
 * The shown menu's school-level and branch tabs that hold a "new" asset. A tier
 * tab's id is its level. Apart from the categories because C# answers it from
 * the refreshed view: which tab holds an asset is decided per refresh.
 */
export function useNewUnlockTabs(): ReadonlySet<string> {
  const tabs = useValue(AssetMenuNewUnlockTabs$);

  return useMemo(() => (tabs.length > 0 ? new Set(tabs) : NONE), [tabs]);
}
