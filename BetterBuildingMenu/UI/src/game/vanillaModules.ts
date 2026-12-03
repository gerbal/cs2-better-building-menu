import { getModule } from "cs2/modding";

/** One export of one module in the game's UI bundle. */
export interface VanillaModule {
  readonly path: string;
  readonly name: string;
}

/**
 * Every piece of the game's own UI this mod reaches for, by module path and
 * export name, and the only place either is written down.
 *
 * The game ships no types and no stability promise for these: an update can
 * move any of them. test/vanillaModules.test.ts checks each against a snapshot
 * of the game's bundle (tools/snapshot-game-modules.mjs), so a move shows as a
 * failing test rather than as a menu that silently draws less. The render
 * harness answers for the same keys (test/harness/vanillaFakes.tsx).
 */
export const VANILLA_MODULES = {
  // Extended in index.tsx.
  AssetMenu: { path: "game-ui/game/components/asset-menu/asset-menu.tsx", name: "AssetMenu" },
  UpgradesMenu: { path: "game-ui/game/components/upgrades-menu/upgrades-menu.tsx", name: "UpgradesMenu" },
  MouseToolOptions: { path: "game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options.tsx", name: "MouseToolOptions" },
  ToolOptionsPanel: { path: "game-ui/game/components/tool-options/tool-options-panel.tsx", name: "ToolOptionsPanel" },
  // Extended in index.tsx, and read back by ToolOptionsPanelRefresh.
  useToolOptionsVisible: { path: "game-ui/game/components/tool-options/tool-options-panel.tsx", name: "useToolOptionsVisible" },

  // Components drawn as they are.
  Section: { path: "game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options.tsx", name: "Section" },
  ToolButton: { path: "game-ui/game/components/tool-options/tool-button/tool-button.tsx", name: "ToolButton" },
  UnlockHighlightBadge: { path: "game-ui/game/components/item-grid/badges/unlock-highlight-badge.tsx", name: "UnlockHighlightBadge" },
  TextInput: { path: "game-ui/common/input/text/text-input.tsx", name: "TextInput" },
  AssetCategoryTabBar: { path: "game-ui/game/components/asset-menu/asset-category-tab-bar/asset-category-tab-bar.tsx", name: "AssetCategoryTabBar" },

  // Stylesheets, for their class names.
  assetMenuClasses: { path: "game-ui/game/components/asset-menu/asset-menu.module.scss", name: "classes" },
  editorItemClasses: { path: "game-ui/editor/widgets/item/editor-item.module.scss", name: "classes" },
  gameDropdownClasses: { path: "game-ui/game/themes/game-dropdown.module.scss", name: "classes" },
  gameMainScreenClasses: { path: "game-ui/game/components/game-main-screen.module.scss", name: "classes" },
  itemGridClasses: { path: "game-ui/game/components/item-grid/item-grid.module.scss", name: "classes" },
  toolbarClasses: { path: "game-ui/game/components/toolbar/toolbar.module.scss", name: "classes" },
  toolButtonClasses: { path: "game-ui/game/components/tool-options/tool-button/tool-button.module.scss", name: "classes" },
} as const satisfies Record<string, VanillaModule>;

export type VanillaModuleKey = keyof typeof VANILLA_MODULES;

const reported = new Set<string>();

/** Logs a missing piece of the game's UI once, so a game update that moved it shows in UI.log. */
export function reportMissing(what: string): void {
  if (reported.has(what)) return;

  reported.add(what);
  console.warn(`[BetterBuildingMenu] game UI module not found: ${what}`);
}

/**
 * A game UI module's export, or undefined when a game update has moved it.
 * Some are read at import, where a throw would stop the whole bundle loading;
 * a missing module should cost only what uses it.
 */
export function vanillaModule<T>(key: VanillaModuleKey): T | undefined {
  const { path, name } = VANILLA_MODULES[key];
  let found: T | null | undefined;

  try {
    found = getModule(path, name) as T | null | undefined;
  } catch {
    found = undefined;
  }

  if (found == null) {
    reportMissing(`${path}#${name}`);
    return undefined;
  }

  return found;
}

/** A game stylesheet's classes, or none: a missing class draws unstyled rather than throwing. */
export function vanillaClasses(key: VanillaModuleKey): Record<string, string> {
  return vanillaModule<Record<string, string>>(key) ?? {};
}
