import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { describe, it } from "node:test";

/**
 * A source contract, as for the tile name: the pane's picker labels and the
 * group headings once each carried their own box, probe and observer, and one
 * of them read in the render's own tick, where Cohtml reports the previous
 * text's width. Both now fit through the one settled hook.
 */
const pane = readFileSync(new URL("../src/menu/pane/ControlPane/ControlPane.tsx", import.meta.url), "utf8");
const fittedLabel = pane.slice(pane.indexOf("function FittedLabel"));
const grouped = readFileSync(new URL("../src/menu/results/GroupedResults/GroupedResults.tsx", import.meta.url), "utf8");
const groupHeading = grouped.slice(grouped.indexOf("const GroupHeading"), grouped.indexOf("const GroupBox"));
const hook = readFileSync(new URL("../src/ui/useFittedText.ts", import.meta.url), "utf8");

describe("a fitted label measures what Cohtml has laid out", () => {
  it("fits the picker labels and the group headings through useFittedText", () => {
    assert.ok(fittedLabel.length > 0 && groupHeading.length > 0);
    assert.match(fittedLabel, /useFittedText\(text\)/);
    assert.match(groupHeading, /useFittedText\(label, \{\s*fallback: estimate,/);
  });

  it("leaves neither caller a measurement of its own", () => {
    for (const source of [fittedLabel, groupHeading]) {
      assert.doesNotMatch(source, /ResizeObserver|requestAnimationFrame|useEffect|scrollWidth|clientWidth/);
    }
  });

  it("reads through the settled scheduler, watching the probe as well as the box", () => {
    assert.match(hook, /useSettledMeasure\(boxRef, fitToBox, \[[^\]]*\] as const, \[probeRef\]\)/);
    assert.doesNotMatch(hook, /ResizeObserver\(|requestAnimationFrame\(|useEffect\(/);
  });
});
