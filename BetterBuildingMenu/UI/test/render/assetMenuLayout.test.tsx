import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act, create } from "react-test-renderer";
import { setBinding, resetBindings } from "../harness/stubs/cs2-api";
import { seed } from "../harness/seed";
import { resetAssetMenuView, setAssetMenuView } from "../../src/domain/menu/assetMenuViewStore";
import { ASSET_MENU_CATALOG_FULL } from "../../src/domain/layout/assetMenuLayout";
import { useAssetMenuLayout, type AssetMenuLayout } from "../../src/menu/useAssetMenuLayout";
import { AssetMenuCatalogWidth$, AssetMenuWidth$, ControlPaneShown$ } from "../../src/bindings/bindings";

let layout: AssetMenuLayout;
const Probe = () => {
  layout = useAssetMenuLayout();
  return null;
};
const read = () => {
  act(() => {
    create(<Probe />);
  });
  return layout;
};

describe("the asset menu's layout", () => {
  beforeEach(() => {
    resetBindings();
    resetAssetMenuView();
    seed(AssetMenuWidth$, 1441);
  });

  it("draws today's layout by default: the menu filling the room beside the pane", () => {
    assert.deepEqual(read(), { bandWidth: 1476, menuWidth: 1091, rowWidth: 1476, paneShown: true });
  });

  it("keeps the default width when the pane is hidden, so the toggle moves nothing it has room for", () => {
    seed(ControlPaneShown$, false);
    assert.deepEqual(read(), { bandWidth: 1476, menuWidth: 1091, rowWidth: 1091, paneShown: false });
  });

  it("gives the menu the whole band when the player fills it with the pane hidden", () => {
    seed(ControlPaneShown$, false);
    seed(AssetMenuCatalogWidth$, ASSET_MENU_CATALOG_FULL);
    assert.deepEqual(read(), { bandWidth: 1476, menuWidth: 1476, rowWidth: 1476, paneShown: false });
  });

  it("narrows the band by what vanilla's tool column gains at a larger text scale", () => {
    setBinding("options", "textScale", 1.5);
    assert.deepEqual(read(), { bandWidth: 1381, menuWidth: 996, rowWidth: 1381, paneShown: true });
  });

  it("sizes the row to a chosen width, leaving no empty stretch", () => {
    seed(AssetMenuCatalogWidth$, 900);
    assert.deepEqual(read(), { bandWidth: 1476, menuWidth: 900, rowWidth: 1285, paneShown: true });
  });

  it("draws a chosen width that no longer fits at the room, and gives it back when the pane is hidden", () => {
    seed(AssetMenuCatalogWidth$, 1200);
    assert.equal(read().menuWidth, 1091);

    seed(ControlPaneShown$, false);
    assert.equal(read().menuWidth, 1200);
  });

  it("draws every view at the player's width, the table included", () => {
    seed(AssetMenuCatalogWidth$, 735);
    setAssetMenuView({ viewMode: "table" });
    assert.equal(read().menuWidth, 735);
  });
});
