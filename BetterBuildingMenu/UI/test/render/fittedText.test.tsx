import assert from "node:assert/strict";
import { afterEach, beforeEach, describe, it } from "node:test";
import type { ReactElement } from "react";
import { act } from "react-test-renderer";
import { installFakeBrowser } from "../harness/fakeBrowser";
import { mountEach } from "../harness/mount";
import { fitLabelToWidth } from "../../src/domain/catalog/buildingGroups";
import { useFittedText, type FittedTextOptions } from "../../src/ui/useFittedText";

const globals = globalThis as unknown as Record<string, unknown>;

/** The ResizeObserver Node lacks; a test reports a resize by calling its callback. */
class FakeObserver {
  static made: FakeObserver[] = [];
  readonly observed: unknown[] = [];

  constructor(readonly resized: () => void) {
    FakeObserver.made.push(this);
  }

  observe(element: unknown): void {
    this.observed.push(element);
  }

  disconnect(): void {}
}

/** What Cohtml reports for the two spans; a test changes these as the layout would. */
const box = { clientWidth: 0 };
const probe = { scrollWidth: 0 };

const LONG = "CENTRAL INTELLIGENCE BUREAU";
const LONGER = "CENTRAL INTELLIGENCE BUREAU HEADQUARTERS";

let shown: string;

const Line = ({ label, options }: { label: string; options?: FittedTextOptions }) => {
  const fitted = useFittedText(label, options);
  shown = fitted.text;
  return (
    <>
      <span ref={fitted.boxRef} className="box">{fitted.text}</span>
      <span ref={fitted.probeRef} className="probe">{label}</span>
    </>
  );
};

describe("a label fitted to the room it was drawn in", () => {
  const tree = mountEach();
  const mount = (element: ReactElement) =>
    tree.mount(element, { createNodeMock: (node) => (node.props.className === "box" ? box : probe) });
  const update = (element: ReactElement) => act(() => tree.renderer.update(element));
  let nextFrame: () => void;
  let restore: () => void;

  beforeEach(() => {
    box.clientWidth = 0;
    probe.scrollWidth = 0;
    FakeObserver.made = [];
    ({ nextFrame, restore } = installFakeBrowser({ frames: "manual" }));
    globals.ResizeObserver = FakeObserver;
  });

  afterEach(() => {
    delete globals.ResizeObserver;
    restore();
  });

  it("fits only once the layout has settled, two frames after the render", () => {
    box.clientWidth = 77;
    probe.scrollWidth = 190;
    mount(<Line label={LONG} />);
    assert.equal(shown, LONG, "the whole label in the render's own tick");

    nextFrame();
    assert.equal(shown, LONG, "and a frame later");

    nextFrame();
    assert.equal(shown, fitLabelToWidth(LONG, 77, 190));
    assert.notEqual(shown, LONG);
  });

  it("fits a changed label to its own width, not the one the old label left behind", () => {
    box.clientWidth = 150;
    probe.scrollWidth = 140;
    mount(<Line label="POLICE STATION" />);
    nextFrame();
    nextFrame();
    assert.equal(shown, "POLICE STATION");

    // In the tick of the new render Cohtml still reports the old text's 140px,
    // which would leave the longer label uncut; its own width lands a frame later.
    update(<Line label={LONGER} />);
    nextFrame();
    probe.scrollWidth = 290;
    nextFrame();

    assert.equal(shown, fitLabelToWidth(LONGER, 150, 290));
    assert.notEqual(shown, LONGER);
  });

  it("never shows the old label's cut under a new label", () => {
    box.clientWidth = 77;
    probe.scrollWidth = 190;
    mount(<Line label={LONG} options={{ fallback: "ESTIMATE" }} />);
    nextFrame();
    nextFrame();
    assert.equal(shown, fitLabelToWidth(LONG, 77, 190));

    update(<Line label={LONGER} options={{ fallback: "NEW ESTIMATE" }} />);
    assert.equal(shown, "NEW ESTIMATE");
  });

  it("keeps the fallback while the box has not been laid out", () => {
    mount(<Line label={LONG} options={{ fallback: "CENTRAL INTELL…" }} />);
    nextFrame();
    nextFrame();

    assert.equal(shown, "CENTRAL INTELL…");
  });

  it("re-fits two frames after the box or the probe resizes", () => {
    box.clientWidth = 200;
    probe.scrollWidth = 190;
    mount(<Line label={LONG} />);
    nextFrame();
    nextFrame();
    assert.equal(shown, LONG);

    const [observer] = FakeObserver.made;
    assert.deepEqual(observer.observed, [box, probe], "the room and the label's own width are both watched");

    // A larger text scale widens the probe alone.
    probe.scrollWidth = 300;
    act(() => observer.resized());
    nextFrame();
    assert.equal(shown, LONG, "the resize waits for the layout too");

    nextFrame();
    assert.equal(shown, fitLabelToWidth(LONG, 200, 300));
  });

  it("calls the latest onRead on every settled read, fitted or not", () => {
    const calls: string[] = [];
    mount(<Line label={LONG} options={{ onRead: () => calls.push("first") }} />);
    update(<Line label={LONG} options={{ onRead: () => calls.push("second") }} />);
    nextFrame();
    nextFrame();
    assert.deepEqual(calls, ["second"], "read even though the box reported 0");

    box.clientWidth = 77;
    probe.scrollWidth = 190;
    act(() => FakeObserver.made[0].resized());
    nextFrame();
    nextFrame();
    assert.deepEqual(calls, ["second", "second"]);
  });
});
