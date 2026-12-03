import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act, create } from "react-test-renderer";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { installFakeBrowser } from "../harness/fakeBrowser";
import { mountEach } from "../harness/mount";
import { seed } from "../harness/seed";
import {
  ASSET_MENU_MAX_HEIGHT,
  ASSET_MENU_MIN_HEIGHT,
  clampAssetMenuHeight,
  draggedAssetMenuHeight,
} from "../../src/domain/layout/assetMenuLayout";
import { AssetMenuResizeHandle, useAssetMenuHeight, type AssetMenuHeight } from "../../src/menu/AssetMenuResizeHandle/AssetMenuResizeHandle";
import { AssetMenuHeight$ } from "../../src/bindings/bindings";

// A frame clock the test advances by hand, so "one per frame" can be counted.
let nextFrame: () => void;

let assetMenu: AssetMenuHeight;
const Probe = () => {
  assetMenu = useAssetMenuHeight();
  return assetMenu.blocker;
};

const heights = () => triggers.filter((call) => call.name === "SetAssetMenuHeight").map((call) => call.args[0]);
const names = () => triggers.map((call) => call.name);

describe("dragging the asset menu's height", () => {
  const tree = mountEach();

  beforeEach(() => {
    resetBindings();
    ({ nextFrame } = installFakeBrowser({ frames: "manual" }));
    tree.mount(<Probe />);
    // The strip is drawn 14px tall, so a pixel is a rem here.
    act(() => assetMenu.beginResize({ clientY: 500, currentTarget: { getBoundingClientRect: () => ({ height: 14 }) } }));
  });

  const move = (clientY: number) => act(() => tree.root.find((node) => node.props.onMouseMove).props.onMouseMove({ clientY }));
  const release = () => act(() => tree.root.find((node) => node.props.onMouseUp).props.onMouseUp());
  const expected = (clientY: number) => draggedAssetMenuHeight(clampAssetMenuHeight(420), 500, clientY, 1);

  it("sends one height per frame, the latest", () => {
    move(490);
    move(480);
    move(470);
    assert.deepEqual(heights(), [], "nothing before the frame");

    nextFrame();

    assert.deepEqual(heights(), [expected(470)]);
  });

  it("ends the drag where the button was last held when a move says none is", () => {
    move(490);
    act(() => tree.root.find((node) => node.props.onMouseMove).props.onMouseMove({ clientY: 480, buttons: 0 }));

    assert.deepEqual(heights(), [expected(490)]);
    assert.equal(names().at(-1), "CommitAssetMenuHeight");
    assert.equal(assetMenu.isResizing, false);
  });

  it("leaves a press with any button but the left alone", () => {
    release();
    act(() => assetMenu.beginResize({ button: 2, clientY: 500, currentTarget: { getBoundingClientRect: () => ({ height: 14 }) } }));

    assert.equal(assetMenu.isResizing, false);
  });

  it("sends where the drag ended before it commits", () => {
    move(490);
    nextFrame();
    move(460);
    release();

    assert.deepEqual(heights(), [expected(490), expected(460)]);
    assert.equal(names().at(-1), "CommitAssetMenuHeight");
  });
});

describe("the asset menu's height between drags", () => {
  const tree = mountEach();
  const mount = () => tree.mount(<Probe />);
  const blocker = () => tree.root.findAll((node) => node.props.onMouseUp !== undefined);
  const begin = () => act(() => assetMenu.beginResize({ clientY: 500, currentTarget: { getBoundingClientRect: () => ({ height: 14 }) } }));

  beforeEach(() => {
    resetBindings();
    ({ nextFrame } = installFakeBrowser({ frames: "manual" }));
  });

  it("is the saved height, held inside what the layout can take", () => {
    seed(AssetMenuHeight$, 5000);
    mount();
    assert.equal(assetMenu.height, ASSET_MENU_MAX_HEIGHT);

    act(() => seed(AssetMenuHeight$, 10));
    assert.equal(assetMenu.height, ASSET_MENU_MIN_HEIGHT);
  });

  it("covers the screen only while a drag is on", () => {
    mount();
    assert.equal(assetMenu.blocker, null);
    assert.equal(assetMenu.isResizing, false);

    begin();
    assert.equal(blocker().length, 1);
    assert.equal(assetMenu.isResizing, true);

    act(() => blocker()[0].props.onMouseUp());
    assert.equal(assetMenu.blocker, null);
  });

  it("ends the drag when the mouse leaves the screen, as a release does", () => {
    mount();
    begin();
    act(() => blocker()[0].props.onMouseMove({ clientY: 480 }));
    act(() => blocker()[0].props.onMouseLeave());

    assert.deepEqual(names(), ["SetAssetMenuHeight", "CommitAssetMenuHeight"]);
    assert.equal(assetMenu.isResizing, false);
  });

  it("ends the drag as a release does when the asset menu goes away mid-drag", () => {
    // Closed by a key or by the game: saved, so the binding and the setting
    // agree, and nothing is sent once the menu has gone.
    mount();
    begin();
    act(() => blocker()[0].props.onMouseMove({ clientY: 480 }));
    act(() => tree.renderer.unmount());

    nextFrame();
    assert.deepEqual(names(), ["SetAssetMenuHeight", "CommitAssetMenuHeight"]);
    assert.deepEqual(heights(), [440]);
  });
});

describe("the resize strip", () => {
  const strip = (active: boolean, onBeginResize: (event: unknown) => void = () => undefined) =>
    create(<AssetMenuResizeHandle active={active} onBeginResize={onBeginResize} />);

  it("says what it is for in the game's own tooltip, and shows the grip pressed while a drag is on", () => {
    const idle = strip(false).root;
    // The game draws no title attribute, so the hint goes through its Tooltip.
    assert.equal(idle.findByProps({ className: "resizeHandle" }).props.title, undefined);
    assert.deepEqual(idle.findByProps({ "data-tooltip": "true" }).children, ["Drag to resize"]);
    assert.equal(idle.findAll((node) => node.props.className === "resizeGrip").length, 1);

    assert.equal(strip(true).root.findAll((node) => node.props.className === "resizeGrip resizeGripActive").length, 1);
  });

  it("marks the strip itself as held while a drag is on", () => {
    assert.equal(strip(true).root.findAll((node) => node.props.className === "resizeHandle resizeHandleActive").length, 1);
  });

  it("starts the drag on a press", () => {
    const pressed: unknown[] = [];
    const event = { clientY: 12 };
    strip(false, (received) => pressed.push(received)).root.findByProps({ className: "resizeHandle" }).props.onMouseDown(event);

    assert.deepEqual(pressed, [event]);
  });
});
