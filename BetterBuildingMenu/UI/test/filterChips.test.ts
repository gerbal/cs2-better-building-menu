import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { getAssetMenuFilterSummary } from "../src/domain/filters/assetMenuFilterSummary.ts";
import { METRIC_RANGE_DEFINITIONS } from "../src/domain/filters/buildingCatalogRanges.ts";
import { buildFilterChips, removableChipCount } from "../src/domain/filters/filterChips.ts";
import { FALLBACK_SEPARATORS } from "../src/domain/presentation/assetMenuMetricFormat.ts";

const emptyRanges = {
  minCost: null, maxCost: null,
  minUpkeep: null, maxUpkeep: null,
  minWorkers: null, maxWorkers: null,
  minCapacity: null, maxCapacity: null,
  minLotWidth: null, maxLotWidth: null,
  minLotDepth: null, maxLotDepth: null,
  hasSelection: false,
};

const facets = (...selected: string[]) => ({
  hasSelection: selected.length > 0,
  groups: [
    {
      id: "zone",
      label: "Zone",
      // Three options, not two. The tests below select two to mean "several
      // within one dimension"; with only two present that is also "every one
      // of them", which buildFilterChips suppresses as narrowing nothing.
      options: [
        { id: "office", label: "Office", selected: selected.includes("office") },
        { id: "high", label: "High density", selected: selected.includes("high") },
        { id: "low", label: "Low density", selected: selected.includes("low") },
      ],
    },
    {
      id: "theme",
      label: "Theme",
      options: [{ id: "eu", label: "European", selected: selected.includes("eu") }],
    },
  ],
});

describe("Filter chips", () => {
  it("puts facets first, then metric ranges", () => {
    // The row reads as a history of how the player got here, in the order
    // the rail offers the controls.
    const chips = buildFilterChips({
      facets: facets("office"),
      metricRanges: { ...emptyRanges, maxCost: 50000, hasSelection: true },
    });

    assert.deepEqual(chips.map((chip) => chip.dimension), [
      "zone",
      "metric:cost",
    ]);
  });

  it("composes several selections within one dimension", () => {
    // The whole point of leaving tab strips behind: Office AND high density.
    const chips = buildFilterChips({ facets: facets("office", "high") });

    assert.deepEqual(chips.map((chip) => chip.label), ["Office", "High density"]);
  });

  it("contributes nothing for a group the backend says is not narrowing", () => {
    // Availability at rest: exhaustive, so both options read selected and
    // nothing is excluded. Chipped, it would announce a filter over an
    // unfiltered menu.
    const exhaustive = {
      hasSelection: true,
      groups: [
        {
          id: "availability",
          label: "Availability",
          narrowing: false,
          options: [
            { id: "Locked", label: "Locked", selected: true },
            { id: "Unlocked", label: "Unlocked", selected: true },
          ],
        },
      ],
    };

    assert.deepEqual(buildFilterChips({ facets: exhaustive }), []);
  });

  it("still chips an all-selected group that IS narrowing", () => {
    // A selection stranded by a menu switch: "European" carried into
    // Landscaping, where nothing has a theme, is the group's ONLY option —
    // all selected, and excluding everything. Its chip has to stay.
    const stranded = {
      hasSelection: true,
      groups: [
        {
          id: "theme",
          label: "Theme",
          narrowing: true,
          options: [{ id: "European", label: "European", selected: true }],
        },
      ],
    };

    assert.deepEqual(buildFilterChips({ facets: stranded }).map((chip) => chip.label), ["European"]);
  });

  it("still chips a group where only some options are selected", () => {
    const partial = {
      hasSelection: true,
      groups: [
        {
          id: "availability",
          label: "Availability",
          narrowing: true,
          options: [
            { id: "Locked", label: "Locked", selected: true },
            { id: "Unlocked", label: "Unlocked", selected: false },
          ],
        },
      ],
    };

    assert.deepEqual(buildFilterChips({ facets: partial }).map((chip) => chip.label), ["Locked"]);
  });

  it("contributes nothing for a facet group with no selections", () => {
    assert.deepEqual(buildFilterChips({ facets: facets() }), []);
  });

  it("contributes nothing for a metric range still at its default", () => {
    // Both bounds unset is the default, not a filter. Trusting the state's own
    // hasSelection flag here makes the rail badge count a filter nobody set.
    assert.deepEqual(buildFilterChips({ metricRanges: { ...emptyRanges, hasSelection: true } }), []);
  });

  it("names a removal command that round-trips the selection", () => {
    const chips = buildFilterChips({
      facets: facets("office"),
      metricRanges: { ...emptyRanges, minCapacity: 400, hasSelection: true },
    });

    // Toggling is symmetric, so removal needs no separate C# path.
    assert.deepEqual(chips[0].remove, { method: "ToggleAssetMenuFacet", args: ["zone", "office"] });
    assert.deepEqual(chips[1].remove, { method: "SetBuildingCatalogMetricRange", args: ["capacity", "", ""] });
  });

  it("reads both bounds, one bound, or neither", () => {
    const labelFor = (ranges: object) =>
      buildFilterChips({ metricRanges: { ...emptyRanges, ...ranges, hasSelection: true } })[0]?.label;

    assert.equal(labelFor({ minCost: 1000, maxCost: 5000 }), "Cost 1\u00a0000–5\u00a0000");
    assert.equal(labelFor({ minCost: 1000 }), "Cost ≥ 1\u00a0000");
    assert.equal(labelFor({ maxCost: 5000 }), "Cost ≤ 5\u00a0000");
    assert.equal(labelFor({}), undefined);
  });

  it("writes a bound in the player's own number marks", () => {
    const chips = buildFilterChips({
      metricRanges: { ...emptyRanges, minCost: 1234.5, maxCost: 98765, hasSelection: true },
      separators: { ...FALLBACK_SEPARATORS, group: ".", decimal: "," },
    });

    assert.equal(chips[0]?.label, "Cost 1.234,5–98.765");
  });

  it("writes a bound in the marks English players get from the game", () => {
    const labelFor = (ranges: object) =>
      buildFilterChips({
        metricRanges: { ...emptyRanges, ...ranges, hasSelection: true },
        separators: { ...FALLBACK_SEPARATORS, group: ",", decimal: "." },
      })[0]?.label;

    assert.equal(labelFor({ minCost: 1000, maxCost: 5000 }), "Cost 1,000–5,000");
    assert.equal(labelFor({ minCost: 1234.5, maxCost: 98765 }), "Cost 1,234.5–98,765");
    assert.equal(labelFor({ minCost: 1000 }), "Cost ≥ 1,000");
    assert.equal(labelFor({ maxCost: 5000 }), "Cost ≤ 5,000");
  });

  it("names each metric as the drawer does, and the summary agrees", () => {
    // One word per metric: a chip reading "Lot width" under a field labelled
    // "Lot Width" reads as two different filters.
    for (const definition of METRIC_RANGE_DEFINITIONS) {
      const metricRanges = { ...emptyRanges, [definition.minKey]: 2, hasSelection: true };

      assert.equal(buildFilterChips({ metricRanges })[0]?.label, `${definition.label} ≥ 2`, definition.id);
      assert.deepEqual(getAssetMenuFilterSummary({ metricRanges }).details, [`${definition.label} ≥ 2`], definition.id);
    }
  });

  it("gives every chip an id unique across dimensions", () => {
    // A collision would make React reuse the wrong node when a chip is removed.
    const chips = buildFilterChips({
      facets: facets("office", "high", "eu"),
      metricRanges: { ...emptyRanges, maxCost: 1, maxUpkeep: 2, hasSelection: true },
    });

    assert.equal(new Set(chips.map((chip) => chip.id)).size, chips.length);
  });

  it("survives absent, null and malformed state", () => {
    // These bindings can be read during a view recreation, before the first
    // C# refresh tick.
    assert.deepEqual(buildFilterChips(null), []);
    assert.deepEqual(buildFilterChips(undefined), []);
    assert.deepEqual(buildFilterChips({}), []);
    assert.deepEqual(buildFilterChips({ facets: { groups: [], hasSelection: false } }), []);
    assert.deepEqual(
      buildFilterChips({ facets: { groups: [{ id: "z", label: "Z", options: null as any }], hasSelection: false } }),
      []
    );
  });

  it("counts only what the Clear button can actually reset", () => {
    const chips = buildFilterChips({
      facets: facets("office", "high"),
    });

    assert.equal(chips.length, 2);
    assert.equal(removableChipCount(chips), 2);
  });
});
