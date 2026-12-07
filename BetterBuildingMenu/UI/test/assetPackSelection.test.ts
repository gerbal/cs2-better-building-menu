import assert from "node:assert/strict";
import { describe, it } from "node:test";

import {
  CLEARED_CONTENT,
  CONTENT_FACET_ID,
  contentAfterToggle,
  contentGroupNarrows,
  contentOptionKind,
  assetPackIndex,
  isContentFacetCommand,
  parseAssetPackId,
  toggleAssetPack,
} from "../src/domain/filters/assetPackSelection.ts";
import {
  guardToolbarContentToggleCommand,
  setBuildingCatalogMetricRangeCommand,
  settleToolbarContentToggleCommand,
  toggleAssetMenuFacetCommand,
} from "../src/domain/commands.ts";

describe("asset pack selection", () => {
  it("parses the index:version id C# mints", () => {
    assert.deepEqual(parseAssetPackId("4211:1"), { index: 4211, version: 1 });
  });

  it("refuses an id it cannot turn back into an entity", () => {
    // A bare index is the trap: vanilla's setter takes entities, so half an
    // identity has to be rejected rather than guessed at with version 0.
    assert.equal(parseAssetPackId("4211"), null);
    assert.equal(parseAssetPackId(""), null);
    assert.equal(parseAssetPackId("pack:one"), null);
    assert.equal(parseAssetPackId(null), null);
  });

  it("reads an index out of all three shapes the toolbar hands out", () => {
    assert.equal(assetPackIndex(4211), 4211);
    assert.equal(assetPackIndex("4211:1"), 4211);
    assert.equal(assetPackIndex({ index: 4211, version: 1 }), 4211);
    assert.equal(assetPackIndex(null), null);
  });

  it("adds a pack the game has not got selected", () => {
    assert.deepEqual(toggleAssetPack([], "pack:4211:1"), [{ index: 4211, version: 1 }]);
  });

  it("removes one it has, whatever shape it arrived in", () => {
    assert.deepEqual(toggleAssetPack([4211], "4211:1"), []);
    assert.deepEqual(toggleAssetPack([{ index: 4211, version: 1 }], "4211:1"), []);
  });

  it("passes existing entries through untouched", () => {
    // They may be bare indices, and re-minting one as a pair would mean
    // inventing a version the binding never gave us.
    assert.deepEqual(toggleAssetPack([77, { index: 88, version: 2 }], "4211:1"), [
      77,
      { index: 88, version: 2 },
      { index: 4211, version: 1 },
    ]);
  });

  it("adds a pack the rail offers beside bare indices the game already holds", () => {
    // cm-q7a2: the rail offers packs the game's row cannot reach; the minted pair joins the
    // game's own entries, which pass through unchanged.
    assert.deepEqual(toggleAssetPack([4211], "pack:4213:3"), [4211, { index: 4213, version: 3 }]);
  });

  it("removes a selected bare index through the pack option the rail offers for it", () => {
    assert.deepEqual(toggleAssetPack([4211, 4213], "pack:4213:3"), [4211]);
  });

  it("leaves the selection alone when the id is unusable", () => {
    assert.deepEqual(toggleAssetPack([77], "nonsense"), [77]);
  });

  it("recognises a Content chip's remove command", () => {
    assert.equal(isContentFacetCommand(toggleAssetMenuFacetCommand(CONTENT_FACET_ID, "pack:4211:1")), true);
    assert.equal(isContentFacetCommand(toggleAssetMenuFacetCommand("theme", "European")), false);
    assert.equal(isContentFacetCommand(setBuildingCatalogMetricRangeCommand("cost", "", "")), false);
    assert.equal(isContentFacetCommand(null), false);
  });

  it("routes each option to whichever state owns it", () => {
    // One axis, four owners: the game's pack selection, the game's Vanilla
    // and Mods toggles, and our DlcIds. The id is the whole routing table.
    assert.equal(contentOptionKind("pack:4211:1"), "pack");
    assert.equal(contentOptionKind("vanilla"), "vanilla");
    assert.equal(contentOptionKind("mods"), "mods");
    assert.equal(contentOptionKind("dlc:-2009"), "dlc");
  });

  it("parses a pack id whether or not it carries the Content prefix", () => {
    assert.deepEqual(parseAssetPackId("pack:4211:1"), { index: 4211, version: 1 });
    assert.deepEqual(parseAssetPackId("4211:1"), { index: 4211, version: 1 });
  });

  it("clears the game's Content picks only while the Content group narrows", () => {
    // Narrowing is what puts Content chips on screen (buildFilterChips), so it is also
    // what Clear filters has to answer for: a chip the button leaves behind reads as broken.
    const content = (narrowing?: boolean) => ({
      hasSelection: true,
      groups: [
        { id: "zone", label: "Zone", options: [], narrowing: true },
        { id: CONTENT_FACET_ID, label: "Content", options: [], narrowing },
      ],
    });

    assert.equal(contentGroupNarrows(content(true)), true);
    assert.equal(contentGroupNarrows(content(false)), false);
    assert.equal(contentGroupNarrows(content(undefined)), false);
    assert.equal(contentGroupNarrows(null), false);
  });

  // cm-tzku: the rail announces the selection a Content write leaves, so C# can judge the armed
  // card against it before the game's bindings come back round.
  describe("the Content state a toggle leaves", () => {
    const state = { packs: [{ index: 51013, version: 1 }], vanillaSelected: false, modsSelected: true };

    it("adds or takes away a pack, and leaves the toggles", () => {
      assert.deepEqual(contentAfterToggle("pack", "pack:36916:1", state), {
        packs: [{ index: 51013, version: 1 }, { index: 36916, version: 1 }],
        vanillaSelected: false,
        modsSelected: true,
      });
      assert.deepEqual(contentAfterToggle("pack", "pack:51013:1", state), {
        packs: [],
        vanillaSelected: false,
        modsSelected: true,
      });
    });

    it("flips Base game or Mods, and leaves the packs", () => {
      assert.deepEqual(contentAfterToggle("vanilla", "vanilla", state), { ...state, vanillaSelected: true });
      assert.deepEqual(contentAfterToggle("mods", "mods", state), { ...state, modsSelected: false });
    });

    it("clears to nothing ticked", () => {
      assert.deepEqual(CLEARED_CONTENT, { packs: [], vanillaSelected: false, modsSelected: false });
    });

    it("hands C# the packs as indices, then the two toggles", () => {
      assert.deepEqual(
        guardToolbarContentToggleCommand(contentAfterToggle("vanilla", "vanilla", state)),
        { method: "GuardToolbarContentToggle", args: ["51013", true, true] }
      );
      assert.deepEqual(guardToolbarContentToggleCommand(CLEARED_CONTENT), {
        method: "GuardToolbarContentToggle",
        args: ["", false, false],
      });
    });

    it("settles the toggle with a command of its own, after the game's trigger", () => {
      assert.deepEqual(settleToolbarContentToggleCommand(), { method: "SettleToolbarContentToggle", args: [] });
    });
  });
});
