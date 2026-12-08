import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act } from "react-test-renderer";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { mountEach } from "../harness/mount";
import { seed } from "../harness/seed";
import { VanillaToolbarWatcher } from "../../src/extensions/VanillaMenuWatcher/VanillaToolbarWatcher";
import { AssetPackRow$, CategoryHasModAssets$, CategoryHasVanillaAssets$ } from "../../src/bindings/bindings";

const rowCommands = () =>
  triggers.filter((call) => call.group === "BetterBuildingMenu" && call.name === "SetToolbarPackRow").map((call) => call.args);

// C# marks a Base game or Mods tick from these two flags; a watcher that swapped them, or sent
// constants, would pass every shape test and mark the wrong toggle.
describe("the toolbar watcher forwards the Pack row", () => {
  const tree = mountEach();

  beforeEach(() => {
    resetBindings();
    seed(AssetPackRow$, [{ entity: { index: 4211, version: 1 } }]);
    seed(CategoryHasVanillaAssets$, true);
    seed(CategoryHasModAssets$, false);
    tree.mount(<VanillaToolbarWatcher />);
  });

  it("with the category's own hasVanillaAssets and hasModAssets, in that order", () => {
    assert.deepEqual(rowCommands(), [["4211", true, false]]);

    triggers.length = 0;
    act(() => {
      seed(CategoryHasVanillaAssets$, false);
      seed(CategoryHasModAssets$, true);
    });

    assert.deepEqual(rowCommands(), [["4211", false, true]]);
  });

  it("again when only a flag moves, and not when nothing does", () => {
    triggers.length = 0;
    act(() => seed(CategoryHasModAssets$, true));
    assert.deepEqual(rowCommands(), [["4211", true, true]]);

    triggers.length = 0;
    act(() => seed(AssetPackRow$, [{ entity: { index: 4211, version: 1 } }]));
    assert.deepEqual(rowCommands(), []);
  });
});
