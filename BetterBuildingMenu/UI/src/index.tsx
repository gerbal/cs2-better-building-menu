import { ModRegistrar, ModuleRegistryExtend } from "cs2/modding";
import { VANILLA_MODULES, type VanillaModuleKey } from "game/vanillaModules";

import { AssetMenuTakeover } from "extensions/AssetMenuTakeover/AssetMenuTakeover";
import { ExtensionMenuComponent } from "extensions/ExtensionMenu/ExtensionMenu";
import { ToolOptionsVisibility } from "extensions/ToolOptionsVisibility/ToolOptionsVisibility";
import { ToolOptionsPanelRefresh } from "extensions/ToolOptionsVisibility/ToolOptionsPanelRefresh";
import { AssetMenuToolOptions } from "extensions/AssetMenuToolOptions/AssetMenuToolOptions";

import { KeptAssetMenu } from "menu/AssetMenu/KeptAssetMenu";
import { VanillaMenuWatcher } from "extensions/VanillaMenuWatcher/VanillaMenuWatcher";
import { VanillaToolbarWatcher } from "extensions/VanillaMenuWatcher/VanillaToolbarWatcher";
import { safeAppend, safeExtension } from "extensions/ExtensionBoundary";

const register: ModRegistrar = (moduleRegistry) => {
  // Every module path lives in the manifest, which a test checks against the game's bundle.
  const extend = (key: VanillaModuleKey, extension: ModuleRegistryExtend) =>
    moduleRegistry.extend(VANILLA_MODULES[key].path, VANILLA_MODULES[key].name, extension);

  // Every component we put into vanilla's tree sits behind a boundary: a
  // render error in ours draws the game's own instead of taking the screen.
  // Not the useToolOptionsVisible hook, which no boundary can wrap, nor
  // MouseToolOptions, whose boundary is inside it (see below).

  // Replaces the asset grid.
  extend("AssetMenu", safeExtension("AssetMenu", AssetMenuTakeover));

  // The panel a building with upgrades opens, which the game renders into the
  // same column as the asset menu above. Same shape of replacement, same
  // fall-through to vanilla when we decline; see ExtensionMenu for the rule.
  extend("UpgradesMenu", safeExtension("UpgradesMenu", ExtensionMenuComponent));

  // Availability, drawn into the game's own tool-options bank beside Theme and
  // Pack; the filter rail draws every other dimension. No boundary here: other
  // mods extend this component by calling it as a function and pushing into its
  // children, so it must stay a plain function returning vanilla's element. The
  // boundary sits around our own section inside it instead.
  extend("MouseToolOptions", AssetMenuToolOptions);
  // That bank only mounts for an active tool and browsing is not one, so this
  // holds it open while the asset menu owns the menu. The registry types every
  // extension as a component wrapper; this one wraps a hook.
  extend("useToolOptionsVisible", ToolOptionsVisibility as unknown as ModuleRegistryExtend);
  // The hook above reads its binding without subscribing; this re-renders the
  // panel when that value changes.
  extend("ToolOptionsPanel", safeExtension("ToolOptionsPanel", ToolOptionsPanelRefresh));

  // The build menu, kept built between opens and moved into the asset-menu
  // slot above whenever it exists. See KeptAssetMenu.
  moduleRegistry.append("Game", safeAppend("KeptAssetMenu", KeptAssetMenu));

  // Renders nothing; watches the vanilla toolbar so its menus open the asset menu.
  moduleRegistry.append("Game", safeAppend("VanillaMenuWatcher", VanillaMenuWatcher));
  // Also renders nothing; forwards the game's own theme/pack/Vanilla/Mods row
  // so the catalog hides what the vanilla grid would hide.
  moduleRegistry.append("Game", safeAppend("VanillaToolbarWatcher", VanillaToolbarWatcher));

};

export default register;
