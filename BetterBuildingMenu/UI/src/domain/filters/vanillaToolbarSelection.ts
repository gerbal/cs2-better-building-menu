/**
 * The game's own filter row, forwarded to the backend: `ToolbarUISystem`
 * filters its own grid on four bindings, and the asset menu replaced that grid and
 * not the row. The rule is C#'s; this only carries the selection across.
 */

import { toolbarEntityIndex, type ToolbarEntity } from "../menu/toolbarEntity";
import { assetPackIndex } from "./assetPackSelection";

/** What the four bindings currently say. */
export interface VanillaToolbarState {
  themes: readonly ToolbarEntity[];
  packs: readonly ToolbarEntity[];
  vanillaSelected: boolean;
  modsSelected: boolean;
}

/**
 * Entity indices, comma-joined, in the order the toolbar gave them. Entries
 * that do not resolve are dropped rather than sent as NaN; the binding carries
 * a bare number, a string or an {index, version} pair depending on which.
 */
export function joinEntityIndices(entities: readonly ToolbarEntity[] | null | undefined): string {
  if (!entities || entities.length === 0) {
    return "";
  }

  const indices: number[] = [];

  for (const entity of entities) {
    const index = toolbarEntityIndex(entity);

    if (index !== null) {
      indices.push(index);
    }
  }

  return indices.join(",");
}

/**
 * A stable string for the whole row, so the forward only fires on real change:
 * the bindings re-emit on unrelated toolbar churn, and every spurious forward
 * costs a full catalog rebuild.
 */
export function toolbarSelectionKey(state: VanillaToolbarState): string {
  return [
    joinEntityIndices(state.themes),
    joinEntityIndices(state.packs),
    state.vanillaSelected ? "1" : "0",
    state.modsSelected ? "1" : "0",
  ].join("|");
}

/**
 * The game's Pack row, keyed by its packs' entity indices. The row is the toolbar
 * CATEGORY's (ToolbarUISystem.BindPacks), and the backend offers the menu's other
 * packs in the rail; names, icons and highlights are not part of the key, so an
 * unlock re-sending the binding forwards nothing.
 */
export function packRowKey(row: readonly { entity: ToolbarEntity }[] | null | undefined): string {
  // assetPackIndex, not toolbarEntityIndex: a pack may arrive as "index:version", the shape the
  // rail's own pack ids use, and dropping one would offer a pack the row already lists.
  const indices: number[] = [];

  for (const pack of row ?? []) {
    const index = assetPackIndex(pack?.entity);

    if (index !== null && index > 0) {
      indices.push(index);
    }
  }

  return indices.join(",");
}
