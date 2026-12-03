import assert from "node:assert/strict";
import { afterEach, beforeEach, describe, it } from "node:test";
import type { ReactNode } from "react";
import { act, create, type ReactTestRenderer } from "react-test-renderer";
import { game } from "cs2/bindings";
import { catalogPage, entry } from "../harness/render";
import { drawnEntryIds, FakeElement, installFakeDom } from "../harness/fakeDom";
import { resetBindings } from "../harness/stubs/cs2-api";
import { seed } from "../harness/seed";
import { AssetMenu } from "../../src/mods/BuildingMenu/AssetMenu";
import { AssetMenuSlot, KeptAssetMenu } from "../../src/mods/BuildingMenu/KeptAssetMenu";
import { RemoveVanillaAssetMenuComponent } from "../../src/mods/RemoveVanillaAssetMenu/RemoveVanillaAssetMenu";
import {
  AssetMenuWidth$,
  BuildingCatalog$,
  FindItPanelShown$,
  OwnedAssetMenus$,
  OwnsCurrentMenu$,
  ReplaceVanillaBuildMenu$,
  SelectedAssetMenu$,
} from "../../src/mods/bindings";

// The game's asset-menu extension point, as the game calls it: vanilla's grid, its
// props and children, wrapped by ours.
interface VanillaProps {
  label?: string;
  onClose?: () => void;
  children?: ReactNode;
}
const Vanilla = ({ label, children }: VanillaProps) => <div data-vanilla="true">{label}{children}</div>;
const AssetMenuExtension = RemoveVanillaAssetMenuComponent(Vanilla as never) as unknown as (props: VanillaProps) => JSX.Element;

const ROADS = 11;
const LISTED = [{ index: ROADS, name: "Roads" }];

/** The player picks a toolbar menu (null closes it). */
const select = (index: number | null) => act(() => seed(SelectedAssetMenu$, index));

const originalError = console.error;
const originalWarn = console.warn;

// The claim on the open menu is kept from the bindings by mods/menuClaim, for the
// whole process, so these tests run in order and each starts from a closed menu.
describe("the game's asset menu", () => {
  let restoreDom: () => void;
  let point: ReactTestRenderer | null;
  let kept: ReactTestRenderer | null;
  let slotElements: FakeElement[];

  beforeEach(() => {
    console.error = () => undefined;
    console.warn = () => undefined;
    restoreDom = installFakeDom();
    resetBindings();
    seed(AssetMenuWidth$, 1441);
    seed(ReplaceVanillaBuildMenu$, true);
    point = null;
    kept = null;
    slotElements = [];
  });

  afterEach(() => {
    act(() => point?.unmount());
    act(() => kept?.unmount());
    restoreDom();
    console.error = originalError;
    console.warn = originalWarn;
  });

  const mount = (props: VanillaProps = {}) => {
    act(() => {
      point = create(<AssetMenuExtension label="vanilla grid" {...props} />, {
        createNodeMock: () => {
          const element = new FakeElement();
          slotElements.push(element);
          return element;
        },
      });
    });
  };

  const mountKept = () => act(() => {
    kept = create(<KeptAssetMenu />);
  });

  const drawsVanilla = () => point!.root.findAll((node) => node.props["data-vanilla"] === "true").length === 1;
  const drawsOurs = () => point!.root.findAllByType(AssetMenuSlot).length === 1;

  it("leaves the menu already open when it first looks to vanilla, until C# says it owns it", () => {
    // Must run first: this is the first selection the process sees. C# hears a selection
    // only when it changes, so it would never send a page for this one.
    act(() => seed(OwnedAssetMenus$, LISTED));
    select(ROADS);
    mount();
    assert.ok(drawsVanilla());

    act(() => seed(OwnsCurrentMenu$, true));
    assert.ok(drawsOurs());
  });

  it("takes over a menu C# lists in the frame the player selects it, before C# confirms", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    mount();
    assert.ok(drawsVanilla());

    select(ROADS);

    assert.ok(drawsOurs());
    assert.ok(!drawsVanilla());
  });

  it("leaves a menu to vanilla when C# lists it only after it was opened", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, []));
    mount();
    select(ROADS);
    act(() => seed(OwnedAssetMenus$, LISTED));

    assert.ok(drawsVanilla());
  });

  it("takes over a menu reopened after C# began listing it, a close it never drew included", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, []));
    mount();
    select(ROADS);
    // Closed and listed while the extension point is not drawn.
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    select(ROADS);

    assert.ok(drawsOurs());
  });

  it("draws the game's own menu, with its props and children, for a menu C# leaves to vanilla", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    act(() => {
      point = create(<AssetMenuExtension label="vanilla grid"><span data-child="true" /></AssetMenuExtension>);
    });
    select(99);

    const vanilla = point!.root.find((node) => node.props["data-vanilla"] === "true");
    assert.equal(vanilla.props.children[0], "vanilla grid");
    assert.equal(vanilla.findAll((node) => node.props["data-child"] === "true").length, 1);
  });

  it("leaves every menu to vanilla while the replace option is off", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    act(() => seed(ReplaceVanillaBuildMenu$, false));
    mount();
    select(ROADS);

    assert.ok(drawsVanilla());
  });

  it("draws nothing in photo mode for a menu it owns, rather than vanilla's grid in its place", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    act(() => seed(game.activeGamePanel$, { __Type: game.GamePanelType.PhotoMode } as never));
    mount();
    select(ROADS);

    assert.equal(point!.toJSON(), null);
  });

  it("leaves a vanilla menu to vanilla in photo mode", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    act(() => seed(game.activeGamePanel$, { __Type: game.GamePanelType.PhotoMode } as never));
    mount();
    select(99);

    assert.ok(drawsVanilla());
  });

  it("yields to upstream Find It's panel, drawing the game's own menu", () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    act(() => seed(FindItPanelShown$, true));
    mount();
    select(ROADS);

    assert.ok(drawsVanilla());
  });

  it("closes the game's menu from the kept menu's close button", () => {
    const closes: string[] = [];
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    mountKept();
    mount({ onClose: () => closes.push("game") });
    select(ROADS);
    act(() => seed(BuildingCatalog$, catalogPage([entry(1)], { menu: "Roads" })));

    act(() => kept!.root.findByType(AssetMenu).props.onClose());

    assert.deepEqual(closes, ["game"]);
  });

  it("reopens a menu with its own kept panel at once, before C# answers", async () => {
    select(null);
    act(() => seed(OwnedAssetMenus$, LISTED));
    mountKept();
    mount();
    select(ROADS);
    act(() => seed(BuildingCatalog$, catalogPage([entry(1), entry(2)], { menu: "Roads" })));
    select(null);
    await new Promise((resolve) => setImmediate(resolve));

    select(ROADS);

    const slot = slotElements[slotElements.length - 1];
    assert.deepEqual(slot.nodes.map(drawnEntryIds), [[1, 2]]);
  });
});
