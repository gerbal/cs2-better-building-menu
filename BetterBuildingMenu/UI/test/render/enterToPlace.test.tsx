import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act } from "react-test-renderer";
import { catalogPage, entry } from "../harness/render";
import { installFakeBrowser } from "../harness/fakeBrowser";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { mountEach } from "../harness/mount";
import { seed } from "../harness/seed";
import { resetAssetMenuView, setAssetMenuView } from "../../src/domain/assetMenuViewStore";
import { BuildingCatalogComponent } from "../../src/mods/BuildingCatalog/BuildingCatalog";
import { searchFieldClass } from "../../src/mods/BuildingMenu/searchField";
import { AssetMenuWidth$, BuildingCatalog$, BuildingCatalogGroupBy$, CurrentSearch$ } from "../../src/mods/bindings";

// Mounted, not rendered to markup: the Enter listener is an effect. Node has no
// document, so the few globals the catalog's effects reach for are faked here.
type KeyEvent = { key: string; keyCode?: number; target?: unknown };
type Listener = (event: KeyEvent) => void;
let keydown: Listener[] = [];

function installDocument(): void {
  keydown = [];
  installFakeBrowser({
    frames: "none",
    document: {
      // Only capture-phase listeners hear a key typed in the asset menu: the game's app
      // container stops keydown propagation before it bubbles to the document.
      addEventListener: (type: string, listener: Listener, capture?: boolean) => {
        if (type === "keydown" && capture === true) keydown.push(listener);
      },
      removeEventListener: (type: string, listener: Listener, capture?: boolean) => {
        if (type === "keydown" && capture === true) keydown = keydown.filter((other) => other !== listener);
      },
    },
  });
}

const press = (event: KeyEvent) => act(() => {
  for (const listener of [...keydown]) listener(event);
});
const enter = (target?: unknown) => press({ key: "Enter", target });
const armed = () => triggers.filter((call) => call.name === "SetCurrentPrefab").map((call) => call.args[0]);

// Two groups, the weaker match first: grouping orders the page by group before
// relevance, which is exactly when the first row is not the one to arm.
const groupedPage = (searchText: string, bestMatchId: number | null) => {
  const items = [
    entry(2, { name: "Old Clinic", groupPath: ["Buildings"] }),
    entry(1, { name: "Clinic", groupPath: ["ServiceBuildings"] }),
  ];
  const bestMatch = items.find((item) => item.id === bestMatchId) ?? null;
  seed(BuildingCatalog$, catalogPage(items, { bestMatch, searchText }));
  seed(BuildingCatalogGroupBy$, "menuCategory");
};
const typed = (text: string) => seed(CurrentSearch$, text);

describe("Enter in the catalog", () => {
  const tree = mountEach();

  beforeEach(() => {
    resetBindings();
    resetAssetMenuView();
    installDocument();
    seed(AssetMenuWidth$, 700);
  });

  const mount = () => tree.mount(<BuildingCatalogComponent />);
  const rerender = () => act(() => {
    tree.renderer.update(<BuildingCatalogComponent />);
  });

  for (const mode of ["grid", "list", "cards", "table"]) {
    it(`arms the best match exactly once in ${mode} mode`, () => {
      setAssetMenuView({ viewMode: mode });
      groupedPage("clinic", 1);
      typed("clinic");
      mount();

      enter();

      assert.deepEqual(armed(), [1]);
    });
  }

  it("arms the best match when it lies past the rows loaded so far", () => {
    // The window ends inside the first group; the exact match is in a later one.
    seed(BuildingCatalog$, catalogPage(
      [entry(2, { name: "Old Clinic", groupPath: ["Buildings"] })],
      { bestMatch: entry(1, { name: "Clinic", groupPath: ["ServiceBuildings"] }), searchText: "clinic", totalCount: 2, hasMore: true }
    ));
    seed(BuildingCatalogGroupBy$, "menuCategory");
    typed("clinic");
    mount();

    enter();

    assert.deepEqual(armed(), [1]);
  });

  it("arms on Enter reported by keyCode alone", () => {
    // Cohtml leaves `key` empty for some keys and fills `keyCode`.
    groupedPage("clinic", 1);
    typed("clinic");
    mount();

    press({ key: "", keyCode: 13 });

    assert.deepEqual(armed(), [1]);
  });

  it("holds an Enter pressed before the page catches up, and arms when it does", () => {
    // Type and press Enter inside the search debounce: the page is still the
    // unsearched one, and its first tile is not what was asked for.
    groupedPage("", null);
    typed("clinic");
    mount();

    enter();
    assert.deepEqual(armed(), []);

    groupedPage("clinic", 1);
    rerender();
    assert.deepEqual(armed(), [1]);
  });

  it("arms the new search's match, not the previous one's", () => {
    groupedPage("clinic", 1);
    typed("old clinic");
    mount();

    enter();
    assert.deepEqual(armed(), [], "the page still answers the old search");

    groupedPage("old clinic", 2);
    rerender();
    assert.deepEqual(armed(), [2]);
  });

  it("drops a held Enter when the player types on", () => {
    groupedPage("", null);
    typed("clinic");
    mount();
    enter();

    typed("clinics");
    rerender();
    groupedPage("clinics", 1);
    rerender();

    assert.deepEqual(armed(), []);
  });

  it("leaves Enter in another text field to that field", () => {
    // A metric bound commits on Enter; placing a building there throws the edit away.
    groupedPage("clinic", 1);
    typed("clinic");
    mount();

    enter({ tagName: "TEXTAREA" });
    assert.deepEqual(armed(), []);

    enter({ tagName: "TEXTAREA", classList: { contains: (name: string) => name === searchFieldClass } });
    assert.deepEqual(armed(), [1], "the search box's own Enter still arms");
  });

  it("arms nothing without a search", () => {
    groupedPage("", null);
    typed("");
    mount();

    enter();

    assert.deepEqual(armed(), []);
  });

  it("ignores other keys, and lets go of the document when it unmounts", () => {
    groupedPage("clinic", 1);
    typed("clinic");
    mount();

    press({ key: "a" });
    assert.deepEqual(armed(), []);

    act(() => tree.renderer.unmount());
    assert.equal(keydown.length, 0);
  });
});
