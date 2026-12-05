import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act, type ReactTestInstance } from "react-test-renderer";
import "../harness/render";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { Button } from "../harness/stubs/cs2-ui";
import { mountEach } from "../harness/mount";
import { seed as seedBinding } from "../harness/seed";
import { ChipRow } from "../../src/menu/pane/ChipRow/ChipRow";
import {
  AssetMenu$,
  AssetMenuCategories$,
  AssetMenuCategory$,
  AssetMenuCategoryCounts$,
  OwnedAssetMenus$,
  SelectedAssetMenu$,
} from "../../src/bindings/bindings";

// The translate stub answers every vanilla key with null, so a menu or a
// category reads as its raw id here.
const category = (id: string, priority: number) => ({ id, name: id, icon: `${id}.svg`, priority });

const seed = ({ menu = "Roads", menuCategory = "", categories = 2 } = {}) => {
  seedBinding(AssetMenu$, menu);
  seedBinding(AssetMenuCategory$, menuCategory);
  seedBinding(AssetMenuCategories$, [category("Highways", 2), category("SmallRoads", 1)].slice(0, categories));
};

const sent = () => triggers.map((call) => [call.name, ...call.args]);

describe("the chip row", () => {
  const tree = mountEach();

  const render = () => tree.mount(<ChipRow />);
  const buttons = (): ReactTestInstance[] => tree.root.findAllByType(Button);
  const button = (label: string): ReactTestInstance => {
    const found = buttons().filter((node) => node.props["aria-label"] === label);
    assert.equal(found.length, 1, `one button labelled ${label}; found ${buttons().map((node) => node.props["aria-label"]).join(", ")}`);
    return found[0];
  };
  const press = (label: string) => act(() => button(label).props.onSelect());
  const pickerItems = (): string[] =>
    buttons().filter((node) => node.props.className.startsWith("pickerItem")).map((node) => node.props["aria-label"]);
  const chosen = (): string[] =>
    buttons().filter((node) => node.props.className === "pickerItem pickerItemSelected").map((node) => node.props["aria-label"]);

  beforeEach(() => {
    resetBindings();
  });

  it("names the scoped menu, and offers to drop it", () => {
    seed();
    render();

    // A label, not a button: the toolbar is where a menu is picked.
    assert.ok(JSON.stringify(tree.renderer.toJSON()).includes('"Roads"'));
    assert.equal(buttons().filter((node) => node.props["aria-label"] === "Roads").length, 0);
    press("Remove Roads");

    assert.deepEqual(sent(), [["ClearAssetMenuScope"]]);
  });

  it("says All menus, with nothing to drop, when no menu is scoped", () => {
    seed({ menu: "" });
    render();

    assert.ok(JSON.stringify(tree.renderer.toJSON()).includes('"All menus"'));
    assert.equal(buttons().filter((node) => node.props["aria-label"]?.startsWith("Remove")).length, 0);
  });

  it("offers the lit toolbar menu back once the scope is dropped", () => {
    // Search everything leaves the toolbar's Roads button lit: that selection is
    // what keeps the asset menu up. The row names it, and pressing it scopes back.
    seed({ menu: "" });
    seedBinding(SelectedAssetMenu$, { index: 17, version: 1 });
    seedBinding(OwnedAssetMenus$, [{ index: 17, name: "Roads" }]);
    render();

    assert.ok(JSON.stringify(tree.renderer.toJSON()).includes('"All menus"'));
    press("Back to Roads");

    assert.deepEqual(sent(), [["VanillaMenuSelected", 17]]);
  });

  it("offers no way back while still scoped, or under a menu it does not stand in for", () => {
    seed();
    seedBinding(SelectedAssetMenu$, { index: 17, version: 1 });
    seedBinding(OwnedAssetMenus$, [{ index: 17, name: "Roads" }]);
    render();
    assert.equal(buttons().filter((node) => node.props["aria-label"]?.startsWith("Back to")).length, 0);

    act(() => tree.renderer.unmount());
    seed({ menu: "" });
    seedBinding(OwnedAssetMenus$, []);
    render();
    assert.equal(buttons().filter((node) => node.props["aria-label"]?.startsWith("Back to")).length, 0);
  });

  it("draws the category chip only for a menu with more than one category", () => {
    seed({ categories: 1 });
    render();
    assert.equal(buttons().filter((node) => node.props["aria-label"] === "All").length, 0);

    act(() => tree.renderer.unmount());
    seed({ categories: 2 });
    render();
    button("All");
  });

  it("names the chosen category, and dropping it goes back to all of them", () => {
    seed({ menuCategory: "Highways" });
    render();

    press("Remove Highways");

    assert.deepEqual(sent(), [["SetAssetMenuCategory", ""]]);
  });

  it("opens no menu picker: the toolbar, always on screen, picks the menu", () => {
    seed();
    render();

    assert.equal(buttons().filter((node) => node.props["aria-label"] === "Roads").length, 0);
    assert.deepEqual(pickerItems(), []);
  });

  it("picks a category from the category chip, not a menu", () => {
    seed({ menuCategory: "Highways" });
    render();

    press("Highways");
    assert.deepEqual(pickerItems(), ["SmallRoads", "Highways"]);
    assert.deepEqual(chosen(), ["Highways"]);

    act(() => buttons().find((node) => node.props["aria-label"] === "SmallRoads")!.props.onSelect());
    assert.deepEqual(sent(), [["SetAssetMenuCategory", "SmallRoads"]]);
  });

  it("leaves out a category the strip hides for having nothing in it", () => {
    seed({ menuCategory: "Highways" });
    seedBinding(AssetMenuCategories$, [
      category("Highways", 2), category("SmallRoads", 1), category("Roundabouts", 3),
    ]);
    // By id, as the backend sends them, so the picker's own order is what is pinned. The
    // backend leaves out a category the menu holds nothing under.
    seedBinding(AssetMenuCategoryCounts$, [
      { id: "Highways", count: 2 }, { id: "SmallRoads", count: 4 },
    ]);
    render();

    press("Highways");
    assert.deepEqual(pickerItems(), ["SmallRoads", "Highways"]);
  });

  it("keeps a category the search or a range emptied (cm-1v2t)", () => {
    seed({ menuCategory: "Highways" });
    seedBinding(AssetMenuCategories$, [
      category("Highways", 2), category("SmallRoads", 1), category("Roundabouts", 3),
    ]);
    // Listed at 0: the menu holds it, the search emptied it.
    seedBinding(AssetMenuCategoryCounts$, [
      { id: "Highways", count: 0 }, { id: "Roundabouts", count: 0 }, { id: "SmallRoads", count: 4 },
    ]);
    render();

    press("Highways");
    assert.deepEqual(pickerItems(), ["SmallRoads", "Highways", "Roundabouts"]);
  });

  it("lists every category until the counts arrive", () => {
    seed({ menuCategory: "Highways" });
    seedBinding(AssetMenuCategoryCounts$, []);
    render();

    press("Highways");
    assert.deepEqual(pickerItems(), ["SmallRoads", "Highways"]);
  });
});
