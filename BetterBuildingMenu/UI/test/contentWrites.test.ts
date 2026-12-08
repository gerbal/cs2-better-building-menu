import assert from "node:assert/strict";
import { describe, it } from "node:test";

import { contentAfterToggle } from "../src/domain/filters/assetPackSelection.ts";
import {
  CONTENT_WRITE_TIMEOUT_MS,
  contentKey,
  contentToBuildOn,
  settleContentWrites,
  withContentWrite,
  type ContentWritesInFlight,
} from "../src/domain/filters/contentWrites.ts";

const A = { index: 4211, version: 1 };
const B = { index: 4212, version: 3 };
const NONE = { packs: [], vanillaSelected: false, modsSelected: false };
const T = 1000;

describe("Content writes in flight", () => {
  it("builds on the rendered state when nothing is in flight", () => {
    const rendered = { packs: [A], vanillaSelected: true, modsSelected: false };

    assert.equal(settleContentWrites(rendered, null, T), null);
    assert.deepEqual(contentToBuildOn(rendered, null), rendered);
  });

  it("builds a second quick tick on the first, before the bindings show it", () => {
    // Tick pack A, then B, with the bindings still on the state from before A: the second
    // write must carry both, not [B] alone.
    const first = contentAfterToggle("pack", "pack:4211:1", contentToBuildOn(NONE, null));
    const inFlight = settleContentWrites(NONE, withContentWrite(NONE, null, first, T), T + 30);
    const second = contentAfterToggle("pack", "pack:4212:3", contentToBuildOn(NONE, inFlight));

    assert.deepEqual(second.packs, [A, B]);
  });

  it("settles a write once the bindings show it, and every older one with it", () => {
    let inFlight = withContentWrite(NONE, null, { packs: [A], vanillaSelected: false, modsSelected: false }, T);
    inFlight = withContentWrite(NONE, inFlight, { packs: [A, B], vanillaSelected: false, modsSelected: false }, T + 30);

    // The first write arrived alone: the second is still in flight, and built on.
    const partway = settleContentWrites({ packs: [A], vanillaSelected: false, modsSelected: false }, inFlight, T + 40);
    assert.equal(partway?.states.length, 1);
    assert.deepEqual(contentToBuildOn({ packs: [A], vanillaSelected: false, modsSelected: false }, partway).packs, [A, B]);

    // Both arrived, in the game's order rather than the rail's.
    assert.equal(settleContentWrites({ packs: [B, A], vanillaSelected: false, modsSelected: false }, inFlight, T + 40), null);
  });

  it("lets the bindings win when something else wrote Content meanwhile", () => {
    // The game's own Mods button, say: neither the state before the write nor the write.
    const inFlight = withContentWrite(NONE, null, { packs: [A], vanillaSelected: false, modsSelected: false }, T);

    assert.equal(settleContentWrites({ packs: [], vanillaSelected: false, modsSelected: true }, inFlight, T + 30), null);
  });

  it("trusts the bindings again once a write has gone unseen too long", () => {
    // The game can rewrite its pack list in place, and then its binding never pushes.
    const inFlight = withContentWrite(NONE, null, { packs: [A], vanillaSelected: false, modsSelected: false }, T);

    assert.notEqual(settleContentWrites(NONE, inFlight, T + CONTENT_WRITE_TIMEOUT_MS), null);
    assert.equal(settleContentWrites(NONE, inFlight, T + CONTENT_WRITE_TIMEOUT_MS + 1), null);
  });

  it("keys a state by its pack indices in any order, and both toggles", () => {
    assert.equal(contentKey({ packs: [B, "4211:1"], vanillaSelected: true, modsSelected: false }), "4211,4212|1|0");
    assert.equal(contentKey({ packs: null, vanillaSelected: false, modsSelected: true }), "|0|1");
  });

  it("does not let a caller's array change a write in flight", () => {
    const packs = [A];
    const inFlight = withContentWrite(NONE, null, { packs, vanillaSelected: false, modsSelected: false }, T);
    packs.push(B);

    assert.deepEqual(contentToBuildOn(NONE, inFlight).packs, [A]);
  });
});

describe("Content writes in flight, a state two of them share", () => {
  const C = "pack:4213:1";
  const indices = (state: { packs: readonly unknown[] }) => state.packs.map((pack) => (pack as typeof A).index);

  // Three quick ticks, as the control pane makes them: each settles against the bindings,
  // still on the state from before the first, then builds.
  function threeTicks(ids: string[]) {
    let inFlight: ContentWritesInFlight | null = null;
    const writes = [];
    for (const id of ids) {
      inFlight = settleContentWrites(NONE, inFlight, T);
      const write = contentAfterToggle("pack", id, contentToBuildOn(NONE, inFlight));
      writes.push(write);
      inFlight = withContentWrite(NONE, inFlight, write, T);
    }
    return { inFlight, writes };
  }

  it("tick A, tick B, untick B: the first write showing does not settle the third", () => {
    let { inFlight, writes } = threeTicks(["pack:4211:1", "pack:4212:3", "pack:4212:3"]);
    inFlight = settleContentWrites(writes[0], inFlight, T + 10);
    inFlight = settleContentWrites(writes[1], inFlight, T + 20);

    assert.deepEqual(indices(contentAfterToggle("pack", C, contentToBuildOn(writes[1], inFlight))), [4211, 4213]);
  });

  it("tick A, untick A, tick B: the third click keeps the record, and B survives", () => {
    let { inFlight, writes } = threeTicks(["pack:4211:1", "pack:4211:1", "pack:4212:3"]);
    inFlight = settleContentWrites(writes[0], inFlight, T + 10);
    inFlight = settleContentWrites(writes[1], inFlight, T + 20);

    assert.deepEqual(indices(contentAfterToggle("pack", C, contentToBuildOn(writes[1], inFlight))), [4212, 4213]);
  });
});
