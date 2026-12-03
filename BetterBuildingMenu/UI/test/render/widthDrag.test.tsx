import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act, create, type ReactTestRenderer } from "react-test-renderer";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { installFakeBrowser } from "../harness/fakeBrowser";
import { mountEach } from "../harness/mount";
import {
  ASSET_MENU_CATALOG_DEFAULT,
  ASSET_MENU_CATALOG_FULL,
  ASSET_MENU_WIDTH_HANDLE_REACH,
  ASSET_MENU_WIDTH_HANDLE_WIDTH,
  draggedCatalogWidth,
} from "../../src/domain/layout/assetMenuLayout";
import {
  AssetMenuWidthHandle,
  AssetMenuWidthReach,
  DOUBLE_PRESS_MS,
  useAssetMenuWidthDrag,
  type AssetMenuWidthDrag,
} from "../../src/menu/AssetMenuWidthHandle/AssetMenuWidthHandle";

// The band at the reference resolution; with the pane shown the room is 1,091.
const BAND = 1476;
let nextFrame: () => void;
let clock = 1000;

let drag: AssetMenuWidthDrag;
const Probe = ({ width, paneShown, shown = true }: { width: number; paneShown: boolean; shown?: boolean }) => {
  drag = useAssetMenuWidthDrag({ menuWidth: width, bandWidth: BAND, paneShown }, () => clock, shown);
  return drag.blocker;
};

const widths = () => triggers.filter((call) => call.name === "SetAssetMenuCatalogWidth").map((call) => call.args[0]);
const names = () => triggers.map((call) => call.name);
// The strip is drawn as many pixels wide as it is rem, so a pixel is a rem here.
const press = (clientX = 500, button = 0) =>
  act(() => drag.beginResize({ button, clientX, currentTarget: { getBoundingClientRect: () => ({ width: ASSET_MENU_WIDTH_HANDLE_WIDTH }) } }));

describe("dragging the build menu's width", () => {
  const tree = mountEach();
  const mount = (width = 900, paneShown = true) => tree.mount(<Probe width={width} paneShown={paneShown} />);
  const blocker = () => tree.root.find((node) => node.props.onMouseUp !== undefined);
  const move = (clientX: number, buttons = 1) => act(() => blocker().props.onMouseMove({ clientX, buttons }));
  const release = () => act(() => blocker().props.onMouseUp());

  beforeEach(() => {
    resetBindings();
    clock = 1000;
    ({ nextFrame } = installFakeBrowser({ frames: "manual" }));
  });

  it("sends one width per frame, the latest", () => {
    mount();
    press();
    move(510);
    move(520);
    assert.deepEqual(widths(), [], "nothing before the frame");

    nextFrame();
    assert.deepEqual(widths(), [draggedCatalogWidth(900, 500, 520, BAND, true, 1)]);
  });

  it("sends where the drag ended, then commits", () => {
    mount();
    press();
    move(450);
    release();

    assert.deepEqual(widths(), [850]);
    assert.equal(names().at(-1), "CommitAssetMenuCatalogWidth");
  });

  it("stores fill when the drag ends against the room", () => {
    mount();
    press();
    move(5000);
    release();

    assert.deepEqual(widths(), [ASSET_MENU_CATALOG_DEFAULT]);
  });

  it("changes nothing on a press and release that never moved", () => {
    mount(1091);
    press();
    release();

    assert.deepEqual(names(), []);
  });

  it("fills the room on a second press soon after the first", () => {
    mount();
    press();
    release();
    clock += DOUBLE_PRESS_MS - 1;
    press();

    assert.deepEqual(names(), ["SetAssetMenuCatalogWidth", "CommitAssetMenuCatalogWidth"]);
    assert.deepEqual(widths(), [ASSET_MENU_CATALOG_DEFAULT]);
    assert.equal(drag.isResizing, false, "the second press starts no drag");
  });

  it("keeps a press that wobbles less than the threshold a click", () => {
    mount();
    press();
    move(502);
    release();

    assert.deepEqual(names(), []);
  });

  it("measures a press on the reach beside the pane against the reach's own width", () => {
    mount();
    // Drawn as many pixels wide as it is rem, so a pixel is a rem here too.
    act(() => drag.beginResize(
      { button: 0, clientX: 500, currentTarget: { getBoundingClientRect: () => ({ width: ASSET_MENU_WIDTH_HANDLE_REACH }) } },
      ASSET_MENU_WIDTH_HANDLE_REACH
    ));
    move(520);
    nextFrame();

    assert.deepEqual(widths(), [draggedCatalogWidth(900, 500, 520, BAND, true, 1)]);
  });

  it("fills the whole band on a double press with the pane hidden", () => {
    mount(900, false);
    press();
    release();
    clock += 100;
    press();

    assert.deepEqual(widths(), [ASSET_MENU_CATALOG_FULL]);
  });

  it("stores full when a drag with the pane hidden ends against the room", () => {
    mount(900, false);
    press();
    move(5000);
    release();

    assert.deepEqual(widths(), [ASSET_MENU_CATALOG_FULL]);
  });

  it("starts a drag on a press that comes a double press's time after a click", () => {
    mount();
    press();
    release();
    clock += DOUBLE_PRESS_MS;
    press();

    assert.equal(drag.isResizing, true);
    assert.deepEqual(names(), []);
  });

  it("sends nothing after a release, not even the frame the drag had asked for", () => {
    mount();
    press();
    move(480);
    release();
    assert.deepEqual(names(), ["SetAssetMenuCatalogWidth", "CommitAssetMenuCatalogWidth"]);

    nextFrame();
    assert.equal(names().length, 2);
  });

  it("leaves a press with any button but the left alone", () => {
    mount();
    press(500, 2);

    assert.equal(drag.isResizing, false);
  });

  it("takes no right press for the first half of a double press", () => {
    mount();
    press(500, 2);
    clock += 100;
    press();

    assert.equal(drag.isResizing, true, "the left press starts a drag");
    assert.deepEqual(widths(), []);
  });

  it("ends the drag where the button was last held when a move says none is", () => {
    // A release the blocker never saw, such as one outside the window.
    mount();
    press();
    move(480);
    move(470, 0);

    assert.deepEqual(names(), ["SetAssetMenuCatalogWidth", "CommitAssetMenuCatalogWidth"]);
    assert.deepEqual(widths(), [880]);
    assert.equal(drag.isResizing, false);
  });

  it("fills the room on a double press even when the first click wobbled", () => {
    mount();
    press();
    move(502);
    release();
    clock += 300;
    press();

    assert.deepEqual(widths(), [ASSET_MENU_CATALOG_DEFAULT]);
    assert.equal(drag.isResizing, false);
  });

  it("does not take a drag pinned at the minimum for the first half of a double press", () => {
    mount(735);
    press();
    move(400);
    release();
    clock += 100;
    press();

    assert.equal(drag.isResizing, true, "the second press starts a drag");
    assert.ok(!widths().includes(ASSET_MENU_CATALOG_DEFAULT), "nothing filled");
  });

  it("starts a new drag on a press soon after a drag that moved", () => {
    mount();
    press();
    move(450);
    release();
    clock += 100;
    press();

    assert.equal(drag.isResizing, true);
  });

  it("fills the room on a press soon after a drag the menu's hiding ended", () => {
    // Hiding ends the drag without the release that resets the double-press
    // clock, so the press that began the drag still counts as a first press.
    mount();
    press();
    move(450);
    act(() => tree.renderer.update(<Probe width={900} paneShown shown={false} />));
    assert.deepEqual(names(), ["SetAssetMenuCatalogWidth", "CommitAssetMenuCatalogWidth"], "hiding ends the drag as a release does");

    act(() => tree.renderer.update(<Probe width={900} paneShown />));
    clock += 100;
    press();

    assert.deepEqual(widths(), [850, ASSET_MENU_CATALOG_DEFAULT]);
    assert.equal(names().at(-1), "CommitAssetMenuCatalogWidth");
    assert.equal(drag.isResizing, false, "the press starts no drag");
  });

  it("ends the drag when the mouse leaves the screen, as a release does", () => {
    mount();
    press();
    move(450);
    act(() => blocker().props.onMouseLeave());

    assert.deepEqual(names(), ["SetAssetMenuCatalogWidth", "CommitAssetMenuCatalogWidth"]);
    assert.equal(drag.isResizing, false);
  });

  it("ends the drag where it was when the asset menu goes away mid-drag, as a release does", () => {
    // Closed by a key or by the game: saved, so the binding and the setting
    // agree and a later save of another setting has nothing to snap back.
    mount();
    press();
    move(480);
    act(() => tree.renderer.unmount());

    assert.deepEqual(names(), ["SetAssetMenuCatalogWidth", "CommitAssetMenuCatalogWidth"]);
    assert.deepEqual(widths(), [880]);
    nextFrame();
    assert.equal(names().length, 2, "nothing after the menu has gone");
  });

  it("saves nothing when the asset menu goes away after a press that never moved", () => {
    mount();
    press();
    act(() => tree.renderer.unmount());

    assert.deepEqual(names(), []);
  });
});

describe("the width strip", () => {
  const strip = (active: boolean, onBeginResize: (event: unknown) => void = () => undefined) =>
    create(<AssetMenuWidthHandle active={active} onBeginResize={onBeginResize} />);

  it("says what it is for in the game's own tooltip, and shows the grip pressed while a drag is on", () => {
    const idle = strip(false).root;
    // The game draws no title attribute, so the hint goes through its Tooltip.
    assert.equal(idle.findByProps({ className: "widthHandle" }).props.title, undefined);
    assert.deepEqual(idle.findByProps({ "data-tooltip": "true" }).children, ["Drag to resize, double-click to fill the space"]);
    assert.equal(idle.findAll((node) => node.props.className === "widthGrip").length, 1);

    assert.equal(strip(true).root.findAll((node) => node.props.className === "widthGrip widthGripActive").length, 1);
  });

  it("marks the strip itself as held while a drag is on", () => {
    assert.equal(strip(true).root.findAll((node) => node.props.className === "widthHandle widthHandleActive").length, 1);
    assert.equal(strip(false).root.findAll((node) => node.props.className === "widthHandle").length, 1);
  });

  it("marks the reach beside the pane as held while a drag is on", () => {
    const reach = (active: boolean) => create(<AssetMenuWidthReach active={active} onBeginResize={() => undefined} />).root;

    assert.equal(reach(true).findAll((node) => node.props.className === "widthReach widthReachActive").length, 1);
    assert.equal(reach(false).findAll((node) => node.props.className === "widthReach").length, 1);
  });

  it("starts the drag on a press", () => {
    const pressed: unknown[] = [];
    const event = { clientX: 12 };
    strip(false, (received) => pressed.push(received)).root.findByProps({ className: "widthHandle" }).props.onMouseDown(event);

    assert.deepEqual(pressed, [event]);
  });
});

describe("the width strip and its reach under the mouse", () => {
  let hook: AssetMenuWidthDrag;
  const Both = () => {
    hook = useAssetMenuWidthDrag({ menuWidth: 900, bandWidth: BAND, paneShown: true });
    return (
      <>
        <AssetMenuWidthHandle active={hook.isResizing} hovered={hook.isHovered} hoverProps={hook.hoverProps} onBeginResize={hook.beginResize} />
        <AssetMenuWidthReach active={hook.isResizing} hovered={hook.isHovered} hoverProps={hook.hoverProps} onBeginResize={hook.beginResize} />
      </>
    );
  };
  const classOf = (root: ReactTestRenderer, name: string) =>
    String(root.root.find((node) => typeof node.props.className === "string" && node.props.className.split(" ")[0] === name).props.className);

  it("lights both as one handle, wherever the mouse is on them", () => {
    let root: ReactTestRenderer | undefined;
    act(() => {
      root = create(<Both />);
    });
    const reach = root!.root.find((node) => String(node.props.className ?? "").startsWith("widthReach"));

    act(() => reach.props.onMouseEnter());
    assert.equal(classOf(root!, "widthHandle"), "widthHandle widthHandleHovered");
    assert.equal(classOf(root!, "widthGrip"), "widthGrip widthGripHovered");
    assert.equal(classOf(root!, "widthReach"), "widthReach widthReachHovered");

    act(() => reach.props.onMouseLeave());
    assert.equal(classOf(root!, "widthHandle"), "widthHandle");
    assert.equal(classOf(root!, "widthReach"), "widthReach");
    act(() => root?.unmount());
  });

  it("gives the reach the strip's hint", () => {
    const reach = create(<AssetMenuWidthReach active={false} onBeginResize={() => undefined} />).root;
    assert.deepEqual(reach.findByProps({ "data-tooltip": "true" }).children, ["Drag to resize, double-click to fill the space"]);
  });
});
