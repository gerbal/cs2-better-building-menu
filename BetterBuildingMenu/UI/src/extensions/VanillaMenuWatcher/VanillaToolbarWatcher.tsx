import { useValue } from "cs2/api";
import { useEffect, useRef } from "react";
import { setToolbarPackRowCommand, setVanillaToolbarSelectionCommand } from "domain/commands";
import { packRowKey, toolbarSelectionKey } from "domain/filters/vanillaToolbarSelection";
import { AssetPackRow$, ModsSelected$, SelectedAssetPacks$, SelectedThemes$, VanillaSelected$, send } from "bindings/bindings";

/**
 * Keeps the catalog in step with the game's own filter row; renders nothing. It
 * FORWARDS entity indices rather than filtering — the rule is C#'s — so a theme
 * another mod adds needs no code change here. Mounted unconditionally.
 */
export const VanillaToolbarWatcher = () => {
  const themes = useValue(SelectedThemes$);
  const packs = useValue(SelectedAssetPacks$);
  const vanillaSelected = useValue(VanillaSelected$);
  const modsSelected = useValue(ModsSelected$);
  // The Pack row itself, which is the toolbar category's: the rail offers the packs it lacks.
  const packRow = useValue(AssetPackRow$);

  // The bindings re-emit on unrelated toolbar churn and emit current state on
  // subscribe, and every spurious forward costs a full catalog rebuild — so
  // this compares the VALUE, not the array identities, which change each tick.
  const lastKey = useRef<string | null>(null);
  const lastRowKey = useRef<string | null>(null);

  useEffect(() => {
    // The row first: a category change moves both, and the selection's immediate
    // refresh should already read the new row rather than wait for the row's own.
    const rowKey = packRowKey(packRow);

    if (rowKey !== lastRowKey.current) {
      lastRowKey.current = rowKey;
      send(setToolbarPackRowCommand(rowKey));
    }

    const state = { themes, packs, vanillaSelected, modsSelected };
    const key = toolbarSelectionKey(state);

    if (key === lastKey.current) {
      return;
    }

    lastKey.current = key;

    send(setVanillaToolbarSelectionCommand(state));
  }, [themes, packs, vanillaSelected, modsSelected, packRow]);

  return null;
};
