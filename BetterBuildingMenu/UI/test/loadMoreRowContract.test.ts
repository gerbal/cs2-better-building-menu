import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { declarationsOf } from "./harness/compiledCss.ts";

// The load-more row holds "Showing X of Y" and the button side by side. A button
// as wide as the whole row would reach past the build menu by the text's width,
// so the button takes what the text leaves.
describe("the load-more row", () => {
  const button = declarationsOf("menu/results/AssetMenuResults/assetMenuResults.module.scss", ".loadMore");

  it("gives the button the room beside the count, not the whole row", () => {
    assert.notEqual(button.width, "100%");
    assert.equal(button.flex, "1 1 auto");
    assert.equal(button["min-width"], "0");
  });
});
