import { bindValue, trigger, type ValueBinding } from "cs2/api";

/** One binding or trigger the game's own C# registers, by group and name. */
export interface GameBinding {
  readonly group: string;
  readonly name: string;
}

/**
 * Every binding and trigger of the game's own UI systems this mod reaches by
 * name, and the only place one is written down.
 *
 * Nothing checks a name when it is used: after a game update renames one, the
 * binding keeps its default and the trigger reaches no handler, both silently.
 * test/gameBindings.test.ts checks each against a snapshot of the game's bundle
 * (tools/snapshot-game-bindings.mjs), so a rename shows as a failing test.
 */
export const GAME_BINDINGS = {
  // The toolbar (ToolbarUISystem): its open menu, and its Theme and Pack rows.
  selectedAssetMenu: { group: "toolbar", name: "selectedAssetMenu" },
  selectedThemes: { group: "toolbar", name: "selectedThemes" },
  selectedAssetPacks: { group: "toolbar", name: "selectedAssetPacks" },
  assetPacks: { group: "toolbar", name: "assetPacks" },
  hasVanillaAssets: { group: "toolbar", name: "hasVanillaAssets" },
  hasModAssets: { group: "toolbar", name: "hasModAssets" },
  vanillaSelected: { group: "toolbar", name: "vanillaSelected" },
  modsSelected: { group: "toolbar", name: "modsSelected" },
  clearAssetSelection: { group: "toolbar", name: "clearAssetSelection" },
  setSelectedAssetPacks: { group: "toolbar", name: "setSelectedAssetPacks" },
  setVanillaSelected: { group: "toolbar", name: "setVanillaSelected" },
  setModsSelected: { group: "toolbar", name: "setModsSelected" },

  // MilestoneUISystem.
  achievedMilestone: { group: "milestone", name: "achievedMilestone" },

  // The game's own settings.
  textScale: { group: "options", name: "textScale" },
  unitSettings: { group: "options", name: "unitSettings" },
} as const satisfies Record<string, GameBinding>;

/** Binds one of the game's own values. */
export function bindGameValue<T>(binding: GameBinding, fallback: T): ValueBinding<T> {
  return bindValue<T>(binding.group, binding.name, fallback);
}

/** Fires one of the game's own triggers. */
export function triggerGame(binding: GameBinding, ...args: unknown[]): void {
  trigger(binding.group, binding.name, ...args);
}
