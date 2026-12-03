import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { describe, it } from "node:test";

/**
 * The object picker went with the Find It separation: Find It ships the same
 * tool, so a second toolbar glyph, a second "BetterBuildingMenu.Picker" tool
 * and a second options bank beside it were the conflict it was for.
 *
 * These read source: the registrations are what put the picker on screen, and
 * no render test can see a module that was never extended.
 */
const src = (relative: string): string => readFileSync(new URL(`../src/${relative}`, import.meta.url), "utf8");
// By file name anywhere under src: a guard by path passes once its folder moves.
const shipped = new Set(
  readdirSync(new URL("../src/", import.meta.url), { recursive: true, encoding: "utf8" }).map((path) => path.split(/[\\/]/).pop())
);

describe("the object picker is gone", () => {
  it("registers no toolbar glyph, tool options or menu opener for it", () => {
    const index = src("index.tsx");
    assert.doesNotMatch(index, /ToolbarIcon/);
    assert.doesNotMatch(index, /PickerComponent/);
    assert.doesNotMatch(index, /PickerMenuOpener/);
  });

  it("ships none of its modules or its glyph", () => {
    for (const name of [
      "ToolbarIcon.tsx",
      "PickerComponent.tsx",
      "OptionsPanel.tsx",
      "PickerMenuOpener.tsx",
      "pickerMenuRequest.ts",
      "PickerPicker.svg",
    ]) {
      assert.equal(shipped.has(name), false, `${name} still ships`);
    }
  });

  it("keeps the options bank visible for the asset menu alone", () => {
    const visibility = src("extensions/ToolOptionsVisibility/ToolOptionsVisibility.tsx");
    assert.doesNotMatch(visibility, /BetterBuildingMenu\.Picker/);
    assert.match(visibility, /ownsCurrentMenu/);
  });

  it("offers no picker action on the asset menu", () => {
    assert.doesNotMatch(src("domain/commands.ts"), /PickerOption/);
    assert.doesNotMatch(src("domain/catalog/buildingCatalogContracts.ts"), /pickerOption/);
  });
});
