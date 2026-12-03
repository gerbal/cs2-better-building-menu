import assert from "node:assert/strict";
import { afterEach, beforeEach, describe, it, mock } from "node:test";
import { act, type ReactTestInstance } from "react-test-renderer";
import "../harness/render";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { getModule } from "../harness/stubs/cs2-modding";
import { Button } from "../harness/stubs/cs2-ui";
import { mountEach } from "../harness/mount";
import { seed } from "../harness/seed";
import type { AssetMenuMetricRangeState } from "../../src/domain/assetMenuFilterSummary";
import { METRIC_RANGE_DEBOUNCE_MS } from "../../src/domain/metricRangeDebouncer";
import { resetAssetMenuView } from "../../src/domain/assetMenuViewStore";
import { BuildingCatalogMetricFilters } from "../../src/mods/BuildingCatalog/BuildingCatalogMetricFilters";
import { BuildingCatalogMetricBounds$, BuildingCatalogMetricRanges$ } from "../../src/mods/bindings";
import { VANILLA_MODULES } from "../../src/game/vanillaModules";

const TextInput = getModule(VANILLA_MODULES.TextInput.path, VANILLA_MODULES.TextInput.name) as () => JSX.Element;

const none: AssetMenuMetricRangeState = {
  minCost: null, maxCost: null,
  minUpkeep: null, maxUpkeep: null,
  minWorkers: null, maxWorkers: null,
  minCapacity: null, maxCapacity: null,
  minLotWidth: null, maxLotWidth: null,
  minLotDepth: null, maxLotDepth: null,
  hasSelection: false,
};
// The spread of what is in view, which an empty field shows.
const bounds = { ...none, minCost: 500, maxCost: 90000, minUpkeep: 0, maxUpkeep: 1200, minLotWidth: 1.4, maxLotWidth: 6 };

const ranges = (over: Partial<AssetMenuMetricRangeState>) => seed(BuildingCatalogMetricRanges$, { ...none, ...over });

describe("the metric-range drawer", () => {
  const tree = mountEach();

  const render = () => tree.mount(<BuildingCatalogMetricFilters />);
  const text = (node: ReactTestInstance): string =>
    node.children.map((child) => (typeof child === "string" ? child : text(child))).join("");
  const buttons = (): string[] => tree.root.findAllByType(Button).map(text);
  const field = (label: string): ReactTestInstance => tree.root.findAllByType(TextInput).find((node) => node.props["aria-label"] === label)!;
  const value = (label: string): string => field(label).props.value;
  const type = (label: string, typed: string) => act(() => field(label).props.onChange({ target: { value: typed } }));
  const notices = (): string[] => tree.root.findAll((node) => node.props.className === "metricRangeNotice").map(text);
  const sent = () => triggers.map((call) => [call.name, ...call.args]);
  const wait = (ms: number) => act(() => mock.timers.tick(ms));

  beforeEach(() => {
    mock.timers.enable({ apis: ["setTimeout"] });
    resetBindings();
    resetAssetMenuView();
    seed(BuildingCatalogMetricBounds$, bounds);
  });

  afterEach(() => {
    mock.timers.reset();
  });

  it("draws every metric's fields at once, with nothing to clear while nothing is set", () => {
    // The rail's dropdown is the drawer: a toggle of its own inside it was a second
    // press, and pressing it closed the dropdown.
    render();

    assert.deepEqual(buttons(), []);
    assert.equal(tree.root.findAllByType(TextInput).length, 12, "a min and a max for each of six metrics");
  });

  it("offers to clear the ranges once one is set", () => {
    ranges({ minCost: 10, maxCost: 20, minWorkers: 5, hasSelection: true });
    render();

    assert.deepEqual(buttons(), ["Clear metric ranges"]);
  });

  it("puts a notice on its own line, under its row rather than beside it", () => {
    // Beside the fields it widened the row past the dropdown and squeezed the label away.
    render();
    type("Cost minimum", "abc");

    const notice = tree.root.find((node) => node.props.className === "metricRangeNotice");
    assert.notEqual(notice.parent?.props.className, "metricRangeGroup");
    const row = tree.root.findAll((node) => node.props.className === "metricRangeGroup")[0];
    assert.equal(row.findAll((node) => node.props.className === "metricRangeLabel").length, 1);
  });

  it("shows the spread of what is in view where nothing is set, and the setting where something is", () => {
    ranges({ minCost: 1000, hasSelection: true });
    render();

    assert.deepEqual([value("Cost minimum"), value("Cost maximum")], ["1000", "90000"]);
    assert.deepEqual([value("Upkeep minimum"), value("Upkeep maximum")], ["0", "1200"]);
    assert.deepEqual([value("Workers minimum"), value("Workers maximum")], ["", ""], "no spread known");
    assert.equal(value("Lot width minimum"), "1", "a lot is whole cells");
  });

  it("sends what was typed once the typing stops, and only the last of it", () => {
    render();

    type("Cost minimum", "1");
    type("Cost minimum", "12");
    assert.equal(value("Cost minimum"), "12");
    wait(METRIC_RANGE_DEBOUNCE_MS - 1);
    assert.deepEqual(sent(), []);

    wait(1);
    assert.deepEqual(sent(), [["SetBuildingCatalogMetricRange", "cost", "12", "90000"]]);
  });

  it("says when a bound is not a number, and when the two are the wrong way round", () => {
    render();

    type("Cost minimum", "lots");
    assert.deepEqual(notices(), ["Not a number — this bound is ignored"]);
    assert.equal(field("Cost minimum").props["data-invalid"], "true");

    type("Cost minimum", "95000");
    assert.deepEqual(notices(), ["Bounds reversed — showing lowest to highest"]);
  });

  it("leaves a field still being typed in alone when another metric's range comes back", () => {
    render();

    type("Cost minimum", "7");
    act(() => ranges({ minUpkeep: 40, hasSelection: true }));

    assert.equal(value("Cost minimum"), "7");
    assert.equal(value("Upkeep minimum"), "40");
  });

  it("fills empty fields with the new spread when the view changes", () => {
    render();

    act(() => seed(BuildingCatalogMetricBounds$, { ...bounds, minCost: 2000, maxCost: 4000 }));

    assert.deepEqual([value("Cost minimum"), value("Cost maximum")], ["2000", "4000"]);
  });

  it("clears every range at once, drops what was still to be sent, and shows the spread again", () => {
    ranges({ minCost: 1000, hasSelection: true });
    render();

    type("Upkeep maximum", "30");
    act(() => tree.root.findAllByType(Button).find((node) => text(node) === "Clear metric ranges")!.props.onSelect());
    wait(METRIC_RANGE_DEBOUNCE_MS);

    assert.deepEqual(sent(), [["ClearBuildingCatalogMetricRanges"]]);
    assert.deepEqual([value("Cost minimum"), value("Upkeep maximum")], ["500", "1200"]);
  });
});
