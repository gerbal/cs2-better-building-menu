import assert from "node:assert/strict";
import { afterEach, beforeEach, describe, it, mock } from "node:test";
import { act, create, type ReactTestRenderer } from "react-test-renderer";
import { catalogPage, entry } from "../harness/render";
import { drawnEntryIds, FakeElement, installFakeDom } from "../harness/fakeDom";
import { resetBindings } from "../harness/stubs/cs2-api";
import { seed } from "../harness/seed";
import { resetAssetMenuView, setAssetMenuView } from "../../src/domain/menu/assetMenuViewStore";
import { AssetMenu } from "../../src/menu/AssetMenu/AssetMenu";
import { AssetMenuSlot, KeptAssetMenu } from "../../src/menu/AssetMenu/KeptAssetMenu";
import { AssetMenuWidth$, BuildingCatalog$ } from "../../src/bindings/bindings";

// The game's own pieces, as the kept menu meets them: the asset-menu slot, which the
// game mounts when a menu opens and unmounts when it closes, and the catalog page,
// which C# sends a frame or more after the open.
const ROADS = [1, 2];
const PARKS = [11, 12];
const page = (menu: string, ids: number[]) => catalogPage(ids.map((id) => entry(id)), { menu });

// Logged by the full menu under the harness, and not what these tests are about.
const originalError = console.error;
const originalWarn = console.warn;

describe("the kept build menu", () => {
  let restoreDom: () => void;
  let kept: ReactTestRenderer;
  let game: ReactTestRenderer | null;
  // Every element the game's slot has been, the current one last.
  let slotElements: FakeElement[];

  beforeEach(() => {
    console.error = () => undefined;
    console.warn = () => undefined;
    restoreDom = installFakeDom();
    resetBindings();
    resetAssetMenuView();
    seed(AssetMenuWidth$, 1441);
    slotElements = [];
    game = null;
    act(() => {
      kept = create(<KeptAssetMenu />);
    });
  });

  afterEach(() => {
    act(() => game?.unmount());
    act(() => kept.unmount());
    restoreDom();
    console.error = originalError;
    console.warn = originalWarn;
    mock.timers.reset();
  });

  /** The game opens `menu`, or with one already open switches the slot to it. */
  const open = (menu: string, onClose?: () => void) => {
    const slot = <AssetMenuSlot menu={menu} onClose={onClose} />;

    act(() => {
      if (game) {
        game.update(slot);
      } else {
        game = create(slot, {
          createNodeMock: () => {
            const element = new FakeElement();
            slotElements.push(element);
            return element;
          },
        });
      }
    });
  };

  /** The game closes the menu; the next open comes in a later frame, as a player's does. */
  const close = async () => {
    act(() => game?.unmount());
    game = null;
    await new Promise((resolve) => setImmediate(resolve));
  };

  /** C# sends a page. */
  const answer = (menu: string, ids: number[]) => act(() => seed(BuildingCatalog$, page(menu, ids)));

  const slot = () => slotElements[slotElements.length - 1];
  /** The panels the player sees in the slot: each one's drawn entries. */
  const inSlot = () => slot().nodes.map(drawnEntryIds);

  it("shows the opened menu's page as soon as C# answers the open", () => {
    open("Roads");
    assert.deepEqual(inSlot(), []);

    answer("Roads", ROADS);

    assert.deepEqual(inSlot(), [ROADS]);
  });

  it("never shows another menu's page under a menu's button while its own is on the way", async () => {
    open("Roads");
    answer("Roads", ROADS);
    await close();

    open("Parks");
    assert.deepEqual(inSlot(), []);

    // A Roads page asked for before the switch, still in flight.
    answer("Roads", [3]);
    assert.deepEqual(inSlot(), []);

    answer("Parks", PARKS);
    assert.deepEqual(inSlot(), [PARKS]);
  });

  it("reopens a menu with the panel it already built, before C# answers", async () => {
    open("Roads");
    answer("Roads", ROADS);
    const built = slot().nodes[0];
    await close();

    open("Roads");

    assert.deepEqual(inSlot(), [ROADS]);
    // Compared by identity alone: printing an element on failure walks the whole fiber tree.
    assert.ok(slot().nodes[0] === built, "the panel was rebuilt");
  });

  it("keeps a hidden menu's page while another menu is open, and shows it on reopen", async () => {
    open("Roads");
    answer("Roads", ROADS);
    await close();
    open("Parks");
    answer("Parks", PARKS);
    await close();

    // The bindings still hold the Parks page; the Roads panel drew Roads and held it.
    open("Roads");

    assert.deepEqual(inSlot(), [ROADS]);
  });

  it("keeps the panel that was up in the slot through a switch with the menu up, until the new menu's can show", () => {
    open("Roads");
    answer("Roads", ROADS);

    open("Parks");
    assert.deepEqual(inSlot(), [ROADS]);

    answer("Parks", PARKS);
    assert.deepEqual(inSlot(), [PARKS]);
  });

  it("waits for C# before showing a kept panel drawn in another view, so its catalog is not rebuilt on screen", async () => {
    setAssetMenuView({ viewMode: "grid" });
    open("Roads");
    answer("Roads", ROADS);
    await close();
    open("Parks");
    answer("Parks", PARKS);
    act(() => setAssetMenuView({ viewMode: "table" }));
    await close();

    open("Roads");
    assert.deepEqual(inSlot(), []);

    answer("Roads", ROADS);
    assert.equal(inSlot().length, 1);
  });

  it("shows the menu after a second when C# never answers the open", () => {
    mock.timers.enable({ apis: ["setTimeout"] });
    // C#'s page arrived before the game put the slot up.
    answer("Roads", ROADS);
    open("Roads");
    assert.deepEqual(inSlot(), []);

    act(() => mock.timers.tick(999));
    assert.deepEqual(inSlot(), []);

    act(() => mock.timers.tick(1));
    assert.deepEqual(inSlot(), [ROADS]);
  });

  it("closes the menu through the slot that is open now, not the one its panel was built in", async () => {
    const closes: string[] = [];
    open("Roads", () => closes.push("first open"));
    answer("Roads", ROADS);
    await close();
    open("Roads", () => closes.push("reopen"));

    const menu = kept.root.findByType(AssetMenu);
    act(() => menu.props.onClose());

    assert.deepEqual(closes, ["reopen"]);
  });
});
