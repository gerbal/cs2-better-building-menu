import assert from "node:assert/strict";
import { describe, it } from "node:test";
import {
  METRIC_FREE,
  METRIC_NO_DATA,
  getNumberSeparators,
  formatBuildingMetric,
  formatCapacity,
  applyMoneyTemplate,
  FALLBACK_MONEY,
  formatHeight,
  formatNetworkWidth,
  formatVolume,
  formatVolumePerMonth,
  formatWeight,
  formatWeightPerMonth,
  getBuildingDetailMetrics,
  formatPerMonth,
  formatPower,
  formatEnergy,
  formatDataRate,
  formatSpeedLimit,
  formatServiceRange,
  UnitSystem,
  getCapacityUnitLabel,
  groupDigits,
  hasFootprint,
  type NumberSeparators,
} from "../src/domain/presentation/assetMenuMetricFormat.ts";
import { separators } from "./harness/locale.ts";

describe("Asset menu metric formatting", () => {
  it("groups thousands without relying on Intl", () => {
    // Cohtml's toLocaleString does not group, so the grouping is done here
    // rather than delegated. The separator defaults to a NO-BREAK space:
    // Cohtml splits a number across lines at a plain U+0020 between digits.
    assert.equal(groupDigits(80000), "80\u00a0000");
    assert.equal(groupDigits(1234567), "1\u00a0234\u00a0567");
    assert.equal(groupDigits(999), "999");
    assert.equal(groupDigits(-1500), "-1\u00a0500");
  });

  it("groups with whatever separator the game's dictionary gives", () => {
    // The separator is the game's own Common.THOUSANDS_SEPARATOR, not one
    // hardcoded here, or our column disagrees with the game's on one screen.
    assert.equal(groupDigits(1234567, { group: ",", decimal: "." }), "1,234,567");
    assert.equal(groupDigits(1234567, { group: ".", decimal: "," }), "1.234.567");
    assert.equal(groupDigits(12.34, { group: ".", decimal: "," }), "12,3");
  });

  it("reads the separators from the game rather than assuming them", () => {
    const separators = getNumberSeparators((id) =>
      id === "Common.THOUSANDS_SEPARATOR" ? "," : id === "Common.DECIMAL_SEPARATOR" ? "." : null
    );
    assert.equal(separators.group, ",");
    assert.equal(separators.decimal, ".");
    // The money templates come from the same dictionary; an absent key falls
    // back rather than rendering the id.
    assert.equal(separators.money?.plain, FALLBACK_MONEY.plain);
  });

  it("falls back rather than printing a locale id when the key is missing", () => {
    // translate() echoes the id back for an unknown key, and an id is not a
    // separator: unguarded, a missing key renders 1Common.THOUSANDS_SEPARATOR416.
    const echoed = getNumberSeparators((id) => id);
    assert.equal(echoed.group.includes("Common."), false);
    assert.equal(echoed.group, "\u00a0");

    const missing = getNumberSeparators(() => null);
    assert.equal(missing.group, "\u00a0");
    assert.equal(missing.decimal, ".");

    assert.equal(getNumberSeparators().group, "\u00a0");
  });

  it("promotes a plain space from the dictionary to a no-break space", () => {
    // The game does this normalization itself for the same reason.
    assert.equal(getNumberSeparators(() => " ").group, "\u00a0");
  });

  it("never emits a breakable space inside a number", () => {
    for (const value of [80000, 1234567, -1500, 12.34]) {
      assert.equal(groupDigits(value).includes(" "), false, `${value} grouped with a plain space`);
    }
  });

  it("keeps one decimal for fractional metrics and none for whole ones", () => {
    assert.equal(groupDigits(12.34), "12.3");
    assert.equal(groupDigits(12), "12");
  });

  it("distinguishes an absent metric from a real zero", () => {
    assert.equal(formatBuildingMetric(null, "cost"), METRIC_NO_DATA);
    assert.equal(formatBuildingMetric(undefined, "cost"), METRIC_NO_DATA);
    assert.equal(formatBuildingMetric(Number.NaN, "cost"), METRIC_NO_DATA);
    // A zero cost is real — the indexer leaves an unknown cost null, and vanilla
    // renders an authored zero as a zero too. It is named rather than printed as
    // a bare 0 so it cannot be misread as the "—" that means "not known".
    assert.equal(formatBuildingMetric(0, "cost"), METRIC_FREE);
    assert.notEqual(formatBuildingMetric(0, "cost"), METRIC_NO_DATA);
    assert.equal(formatBuildingMetric(0, "workers"), "0");
  });

  it("says what upkeep is per, and that both are money", () => {
    // Money is drawn through the game's own VALUE_MONEY templates, so it
    // carries vanilla's symbol and vanilla's "per month" — see MoneyTemplates.
    assert.equal(formatBuildingMetric(5000, "upkeep"), "¢5\u00a0000/mo");
    assert.equal(formatBuildingMetric(5000, "cost"), "¢5\u00a0000");
  });

  it("names what capacity counts so the column is comparable", () => {
    // One "Capacity" column carried students, beds and megawatts, which look
    // like one series but are not comparable at all.
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "Education"), "students");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "Healthcare"), "patients");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "Power"), "MW");
    assert.equal(getCapacityUnitLabel("Buildings", "Industrial"), "");
  });

  it("renders capacity with its unit and preserves the no-data marker", () => {
    assert.equal(formatCapacity(1200, "ServiceBuildings", "Education"), "1\u00a0200 students");
    assert.equal(formatCapacity(null, "ServiceBuildings", "Education"), METRIC_NO_DATA);
    assert.equal(formatCapacity(40, "Buildings", "Industrial"), "40");
  });
});

describe("Building level", () => {
  it("shows a zone building's real level", async () => {
    const { formatBuildingLevel } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    assert.equal(formatBuildingLevel(1), "1");
    assert.equal(formatBuildingLevel(5), "5");
  });

  it("marks a building with no level as not applicable, not as zero", async () => {
    // Service buildings have no level, so a bare "0" would sit beside the "—"
    // in Workers that means "not known": two absences rendering as two lies.
    const { formatBuildingLevel, METRIC_NOT_APPLICABLE } = await import(
      "../src/domain/presentation/assetMenuMetricFormat.ts"
    );

    assert.equal(formatBuildingLevel(0), METRIC_NOT_APPLICABLE);
  });

  it("keeps not-applicable distinguishable from not-known", async () => {
    // Not just "render a dash": the table uses a different mark for each, and
    // Parking makes the same distinction.
    const { METRIC_NOT_APPLICABLE, METRIC_NO_DATA } = await import(
      "../src/domain/presentation/assetMenuMetricFormat.ts"
    );

    // Both asserted non-empty first: comparing an undefined export against a
    // real one passes without either existing, which is a test that reports
    // success for a reason it does not name.
    assert.equal(typeof METRIC_NOT_APPLICABLE, "string");
    assert.ok(METRIC_NOT_APPLICABLE.length > 0);
    assert.equal(typeof METRIC_NO_DATA, "string");
    assert.ok(METRIC_NO_DATA.length > 0);
    assert.notEqual(METRIC_NOT_APPLICABLE, METRIC_NO_DATA);
  });

  it("falls back to not-known when the level never arrived", async () => {
    // Defensive: the wire always sends a number, but a null here means the
    // projection failed, which is a gap rather than a fact about the building.
    const { formatBuildingLevel, METRIC_NO_DATA } = await import(
      "../src/domain/presentation/assetMenuMetricFormat.ts"
    );

    assert.equal(formatBuildingLevel(null), METRIC_NO_DATA);
    assert.equal(formatBuildingLevel(undefined), METRIC_NO_DATA);
    assert.equal(formatBuildingLevel(Number.NaN), METRIC_NO_DATA);
  });
});

describe("Asset menu detail metrics", () => {
  it("surfaces the projected metrics the table never rendered", async () => {
    const { getBuildingDetailMetrics } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    const details = getBuildingDetailMetrics({
      electricityConsumption: 1200,
      waterConsumption: 30,
      groundPollution: 15,
      airPollution: 0,
    });

    assert.deepEqual(details.map((detail) => detail.key), [
      "electricity",
      "water",
      "groundPollution",
      "airPollution",
    ]);
    // 1200 in the game's hundreds-of-watts figure is 120 kW — vanilla's Power
    // rule, not the raw number wearing "MW".
    assert.equal(details[0].value, "120 kW");
    // A real zero is a fact worth showing; only absent metrics are dropped.
    assert.equal(details[3].value, "0");
  });

  it("shows the whole projected entry, not just the utility subset", async () => {
    // The detail view is where an asset is compared properly, so it cannot
    // know less than the row above it: offered only utilities and pollution,
    // a building with neither expands to an empty box.
    const { getBuildingDetailMetrics } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    const keys = getBuildingDetailMetrics({
      constructionCost: 45000,
      upkeep: 1500,
      capacity: 1000,
      workers: 12,
      households: 180,
      parkingSlots: 12,
      lotWidth: 3,
      lotDepth: 4,
      buildingLevel: 2,
      electricityConsumption: 30,
      groundPollution: 5,
    }).map((detail) => detail.key);

    // Money first, then what it buys, then what it occupies, then what it
    // draws and emits — the order the hover card already reads in.
    assert.deepEqual(keys, [
      "cost",
      "upkeep",
      "capacity",
      "workers",
      "households",
      "parking",
      "lot",
      "level",
      "electricity",
      "groundPollution",
    ]);
  });

  it("keeps a real zero and drops a not-applicable one", async () => {
    // A pollution of zero is a measurement. A building LEVEL of zero is not a
    // level — service buildings have none — and printing "0" beside dashes
    // that mean "unknown" is a lie. No parking bays is not a bay count.
    const { getBuildingDetailMetrics } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    const details = getBuildingDetailMetrics({
      airPollution: 0,
      buildingLevel: 0,
      parkingSlots: 0,
      constructionCost: 0,
    });

    const keys = details.map((detail) => detail.key);
    assert.ok(keys.includes("airPollution"), "a measured zero stays");
    assert.ok(keys.includes("cost"), "free is a real price");
    assert.ok(!keys.includes("level"), "level 0 means no level");
    assert.ok(!keys.includes("parking"), "0 bays is not a bay count");
  });

  it("names a network's cost as the rate it is", async () => {
    // A road prices by length. 12,500 for a road and 12,500 for a hospital are
    // not the same kind of number, and the existing formatter already says so —
    // the detail view has to use it rather than printing the bare figure.
    const { getBuildingDetailMetrics } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    const [cost] = getBuildingDetailMetrics({ constructionCost: 12500, costIsPerDistance: true });

    assert.ok(/km/.test(cost.value), `expected a per-kilometre rate, got ${cost.value}`);
  });

  it("draws no lot for something without a footprint", async () => {
    // Networks and zones measure 0 x 0. "0 × 0" is a confident measurement of
    // something that does not exist.
    const { getBuildingDetailMetrics } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    const keys = getBuildingDetailMetrics({ lotWidth: 0, lotDepth: 0, workers: 4 }).map((d) => d.key);

    assert.deepEqual(keys, ["workers"]);
  });

  it("omits metrics that were never projected rather than showing empty rows", async () => {
    const { getBuildingDetailMetrics } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    assert.deepEqual(getBuildingDetailMetrics({}), []);
    assert.deepEqual(
      getBuildingDetailMetrics({ electricityConsumption: null, noisePollution: 5 }).map((d) => d.key),
      ["noisePollution"],
    );
  });
});

describe("Asset menu lot dimensions", () => {
  it("emits one text node with non-breaking spaces", async () => {
    const { formatLotDimensions } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    // JSX's `{w} × {d}` produced three text nodes, and Cohtml broke the cell
    // across three lines at those boundaries even under white-space: nowrap.
    // A single string joined by U+00A0 leaves no break opportunity at all.
    assert.equal(formatLotDimensions(19, 16), "19\u00a0\u00d7\u00a016");
    assert.ok(!formatLotDimensions(19, 16).includes("\u0020"));
  });

  it("still renders when a dimension is missing", async () => {
    const { formatLotDimensions } = await import("../src/domain/presentation/assetMenuMetricFormat.ts");

    assert.equal(formatLotDimensions(null, 16), METRIC_NO_DATA);
    assert.equal(formatLotDimensions(4, undefined), METRIC_NO_DATA);
  });
});

describe("Footprint presence", () => {
  it("declines a lot that is absent", () => {
    assert.equal(hasFootprint(null, null), false);
    assert.equal(hasFootprint(undefined, undefined), false);
    assert.equal(hasFootprint(4, null), false);
  });

  it("declines a zero lot, which is what a network has", () => {
    // A road's LotSize is 0x0 and formats as "0 × 0" — a measurement, stated
    // confidently, of something that does not exist.
    assert.equal(hasFootprint(0, 0), false);
    assert.equal(hasFootprint(4, 0), false);
    assert.equal(hasFootprint(0, 4), false);
  });

  it("accepts a real lot", () => {
    assert.equal(hasFootprint(4, 4), true);
    assert.equal(hasFootprint(1, 1), true);
  });
});

describe("Capacity units by role", () => {
  it("takes the unit from the component the prefab carries", () => {
    // Find It's own method. The category match below is a fallback for
    // anything the indexer found no service component on.
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Health", "Hospital"), "patients");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_EducationResearch", "School"), "students");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Electricity", "PowerPlant"), "MW");
  });

  it("fixes the two the category match got wrong", () => {
    // "police" matched a prison and called its prisoners vehicles; deathcare
    // storage was reported as patients.
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Police", "Prison"), "prisoners");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Police"), "vehicles");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Health", "DeathcareFacility"), "");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Health"), "patients");
  });

  it("falls back to the category when there is no role", () => {
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Water"), "m³");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Water", ""), "m³");
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Water", null), "m³");
  });

  it("falls back for a role this build has no unit for", () => {
    assert.equal(getCapacityUnitLabel("ServiceBuildings", "ServiceBuildings_Health", "SomeNewService"), "patients");
  });
});

describe("per-distance metrics", () => {
  it("marks a network cost as a rate, not a total", () => {
    // 12,500 for a road is per kilometre; the same number on a hospital is the
    // whole bill, so the unit travels with the figure. Built from groupDigits,
    // and stated in the game's own per-kilometre money form.
    assert.equal(
      formatBuildingMetric(12500, "cost", undefined, true),
      applyMoneyTemplate(FALLBACK_MONEY.perKilometre, groupDigits(12500)),
    );
  });

  it("keeps upkeep's monthly sense alongside the distance", () => {
    assert.equal(
      formatBuildingMetric(340, "upkeep", undefined, true),
      applyMoneyTemplate(FALLBACK_MONEY.perKilometrePerMonth, groupDigits(340)),
    );
  });

  it("does not call a zero rate Free, which is a claim about a total", () => {
    assert.equal(
      formatBuildingMetric(0, "cost", undefined, true),
      applyMoneyTemplate(FALLBACK_MONEY.perKilometre, "0"),
    );
    assert.equal(formatBuildingMetric(0, "cost", undefined, false), METRIC_FREE);
  });

  it("still reports absence as absence", () => {
    assert.equal(formatBuildingMetric(null, "cost", undefined, true), METRIC_NO_DATA);
  });
});

describe("formatServiceRange", () => {
  it("reads as metres, rounded", () => {
    // The simulation measures in metres and the game's own coverage readouts
    // say so; nobody reads a tower's reach to the centimetre.
    assert.equal(formatServiceRange(480), "480 m");
    assert.equal(formatServiceRange(479.6), "480 m");
  });

  it("says nothing where there is no range to say", () => {
    // Most of the catalog: a building that serves the whole city, or nothing.
    // Empty rather than a dash, so the tooltip line drops out entirely.
    for (const value of [null, undefined, 0, -1, Number.NaN, Number.POSITIVE_INFINITY]) {
      assert.equal(formatServiceRange(value as number), "");
    }
  });
});

describe("money templates", () => {
  it("uses the game's own template, symbol placement and all", () => {
    // Vanilla ships "{SIGN}¢{VALUE}", and some locales put the symbol
    // elsewhere or use a different one. Substituting into the game's string
    // means a cost reads in the asset menu exactly as it reads in vanilla's panels.
    const separators = getNumberSeparators((id) =>
      id === "Common.VALUE_MONEY" ? "{SIGN}{VALUE} kr" : null);

    assert.equal(formatBuildingMetric(1200, "cost", separators), "1 200 kr");
  });

  it("ignores a template that lost its placeholder", () => {
    // A template with no {VALUE} would render the symbol and drop the number,
    // which is worse than our own fallback.
    const separators = getNumberSeparators((id) =>
      id === "Common.VALUE_MONEY" ? "¢" : null);

    assert.equal(formatBuildingMetric(50, "cost", separators), applyMoneyTemplate(FALLBACK_MONEY.plain, "50"));
  });

  it("drops {SIGN}, which is for negatives a cost never has", () => {
    assert.equal(applyMoneyTemplate("{SIGN}¢{VALUE}", "40"), "¢40");
  });

  it("leaves non-money metrics alone", () => {
    // Workers and capacity are counts; a currency symbol on them would be a
    // lie about what the number measures.
    assert.equal(formatBuildingMetric(500, "workers"), groupDigits(500));
    assert.equal(formatBuildingMetric(500, "capacity"), groupDigits(500));
  });
});

describe("formatServiceRange under the player's unit system", () => {
  // The rules are vanilla's own, read out of its UI bundle: Length is metres
  // below 1000 and kilometres above with one decimal; under Freedom it is
  // YARDS below 1609 and miles above — not feet, which Height uses.
  const imperial = separators(UnitSystem.Freedom);
  const metric = separators(UnitSystem.Metric);

  it("keeps the game's own metric thresholds", () => {
    assert.match(formatServiceRange(480, metric), /480 m$/);
    assert.match(formatServiceRange(2000, metric), /2 km$/);
    assert.match(formatServiceRange(2300, metric), /2\.3 km$/);
  });

  it("reads in yards and miles for a Freedom-units player", () => {
    // 500 m is 546.8 yd; 2000 m is 1.2 mi. The switch is at 1609 m, which is
    // one mile, so nothing ever reads "1,760 yd".
    assert.match(formatServiceRange(500, imperial), /547 yd$/);
    assert.match(formatServiceRange(2000, imperial), /1\.2 mi$/);
    assert.doesNotMatch(formatServiceRange(2000, imperial), /\bm\b|km/);
  });

  it("switches at a mile, not at a kilometre", () => {
    assert.match(formatServiceRange(1608, imperial), /yd$/);
    assert.match(formatServiceRange(1610, imperial), /mi$/);
  });

  it("keeps one decimal below 100 of a unit and none from 100 up", () => {
    // Vanilla's number formatter: one place, trailing zero dropped, under 100
    // of whatever unit it landed in; whole units from 100.
    assert.equal(formatServiceRange(7.5, metric), "7.5 m");
    assert.equal(formatServiceRange(12, metric), "12 m");
    assert.equal(formatServiceRange(99.94, metric), "99.9 m");
    assert.equal(formatServiceRange(100.4, metric), "100 m");
    assert.equal(formatServiceRange(999.4, metric), "999 m");
    assert.equal(formatServiceRange(1000, metric), "1 km");
    assert.equal(formatServiceRange(99_940, metric), "99.9 km");
    assert.equal(formatServiceRange(100_000, metric), "100 km");
    assert.equal(formatServiceRange(123_456, metric), "123 km");
  });

  it("applies the same places to yards and miles", () => {
    // 50 m is 54.68 yd; 100 yd is 91.44 m; 100 mi is 160 934.4 m.
    assert.equal(formatServiceRange(50, imperial), "54.7 yd");
    assert.equal(formatServiceRange(91.4, imperial), "100 yd");
    assert.equal(formatServiceRange(91.5, imperial), "100 yd");
    assert.equal(formatServiceRange(1608, imperial), `${groupDigits(1759)} yd`);
    assert.equal(formatServiceRange(1609, imperial), "1 mi");
    assert.equal(formatServiceRange(160_000, imperial), "99.4 mi");
    assert.equal(formatServiceRange(170_000, imperial), "106 mi");
  });

  it("defaults to metric when nobody said otherwise", () => {
    // An older caller that passes no unit system, and the first frame before
    // the binding has answered.
    assert.match(formatServiceRange(2000), /2 km$/);
  });

  it("writes a fraction with the player's own decimal separator", () => {
    // Common.DECIMAL_SEPARATOR, as every other formatter here uses: a range
    // beside a weight on one card cannot write its decimal a different way.
    const comma = { group: ".", decimal: "," };

    assert.equal(formatServiceRange(1500, { ...metric, ...comma }), "1,5 km");
    assert.equal(formatServiceRange(2000, { ...imperial, ...comma }), "1,2 mi");
    assert.equal(formatServiceRange(1500, metric), "1.5 km");
  });
});

describe("width and speed follow the same setting", () => {
  const imperial = separators(UnitSystem.Freedom);

  it("states a network width by the game's Length rule", () => {
    // A width is a horizontal distance, so it takes the units vanilla gives a
    // Length: metres, and YARDS under Freedom, to one place below 100.
    assert.equal(formatNetworkWidth(16, imperial), "17.5 yd");
    assert.equal(formatNetworkWidth(16), "16 m");
    assert.equal(formatNetworkWidth(7.5), "7.5 m");
    assert.equal(formatNetworkWidth(7.5, { ...imperial, group: ".", decimal: "," }), "8,2 yd");
  });

  it("states a speed limit in mph", () => {
    assert.match(formatSpeedLimit(56, imperial), /35 mph$/);
    assert.match(formatSpeedLimit(56), /56 km\/h$/);
  });

  it("states a signed speed as the game's US sign says it, not by conversion", () => {
    // The game ships seven speed signs per region and pairs them by the speed
    // they stand for: EU_Speedlimit40 and NA_Speedlimit30 both carry 80. So a
    // Two-Lane Road, 40 km/h, is signed 30 mph where arithmetic gives 25.
    const signed: Array<[number, number]> = [[30, 25], [40, 30], [50, 35], [60, 45], [80, 55], [100, 65], [120, 70]];

    for (const [kmh, mph] of signed) {
      assert.equal(formatSpeedLimit(kmh, imperial), `${mph} mph`, `${kmh} km/h`);
    }
  });

  it("finds the sign through the float the catalog carries", () => {
    // 22.22222 m/s * 3.6 / 2 reaches the UI as 39.99999, not 40.
    assert.equal(formatSpeedLimit(39.99999, imperial), "30 mph");
    assert.equal(formatSpeedLimit(120.00001, imperial), "70 mph");
  });

  it("converts a speed no sign stands for", () => {
    // A pedestrian street's 20 km/h and a train's 160 have no sign to copy.
    assert.equal(formatSpeedLimit(20, imperial), "12 mph");
    assert.equal(formatSpeedLimit(160, imperial), "99 mph");
  });
});

describe("per-distance money under Freedom units", () => {
  const imperial = separators(UnitSystem.Freedom);

  it("converts the rate as well as the unit, and keeps money whole", () => {
    // Changing the unit without converting the figure would understate a road
    // by more than a third, and the conversion must not reach the card with a
    // decimal: money is whole everywhere else on it.
    const cost = formatBuildingMetric(4000, "cost", imperial, true);

    assert.doesNotMatch(cost, /\./, `money kept a fraction: ${cost}`);
    assert.match(cost, /6.437/);
    assert.match(cost, /mi/);
    assert.doesNotMatch(cost, /km/);
  });

  it("leaves the metric rate exactly as it was", () => {
    const metric = separators(UnitSystem.Metric);

    assert.match(formatBuildingMetric(4000, "cost", metric, true), /4.000.*km/);
  });
});

describe("height and volume take the game's other two rules", () => {
  const imperial = separators(UnitSystem.Freedom);

  it("states a height in feet, which is what vanilla's Height does", () => {
    // Height and NetElevation are the two places vanilla uses FEET rather than
    // yards. A zone's maximum building height is one of them.
    assert.match(formatHeight(30, imperial), /98 ft$/);
    assert.match(formatHeight(30), /30 m$/);
  });

  it("states a volume in gallons, at the game's own factor", () => {
    // 264.172 is the literal in vanilla's bundle, so a tank here reads the
    // same as the same tank anywhere else.
    assert.match(formatVolume(10, imperial), /2.642 gal$/);
    assert.match(formatVolume(10), /10 m³$/);
  });
});

describe("weight follows the game's own rule", () => {
  // Vanilla's Weight formatter, read off the shipped bundle: metric shows kg
  // below 100, tonnes below a million (two decimals) and kilotonnes above;
  // imperial shows lb, short tons and short kilotons on the same thresholds.
  const imperial = separators(UnitSystem.Freedom);

  it("metric: kilograms, tonnes, kilotonnes at vanilla's thresholds", () => {
    assert.equal(formatWeight(50), "50 kg");
    assert.equal(formatWeight(500000), "500 t");
    assert.equal(formatWeight(12345), "12.35 t");
    assert.equal(formatWeight(1250000), "1.25 kt");
    assert.equal(formatWeight(0), "");
  });

  it("imperial: pounds and short tons with vanilla's constants", () => {
    assert.equal(formatWeight(50, imperial), "110 lb");
    assert.equal(formatWeight(500000, imperial), "551 tn");
    assert.match(formatWeight(10000000, imperial), /^11\.02 /);
  });

  it("a weight capacity is kilograms too, so garbage reads in tonnes", () => {
    // GarbageFacilityData.m_GarbageCapacity is bound by vanilla with the same
    // "weight" unit as cargo, not as raw kilograms under a "t" label.
    assert.equal(formatCapacity(500000, "ServiceBuildings", "ServiceBuildings_Garbage", "GarbageFacility"), "500 t");
    assert.equal(formatCapacity(500000, "ServiceBuildings", "ServiceBuildings_Garbage", "GarbageFacility", imperial), "551 tn");
  });

  it("a post facility's mail capacity is a count, not a weight", () => {
    // Vanilla binds PostFacilityData.m_MailCapacity as
    // Properties.MAIL_STORAGE_CAPACITY with the "integer" unit — the same
    // unit as its van count, and not a weight.
    assert.doesNotMatch(formatCapacity(500000, "ServiceBuildings", "ServiceBuildings_Communications", "PostFacility"), /\bt$|tn$/);
    // The thousands separator is the locale's business; the digits are ours.
    assert.equal(formatCapacity(500000, "ServiceBuildings", "ServiceBuildings_Communications", "PostFacility").replace(/[^0-9]/g, ""), "500000");
  });
});

describe("rates follow the game's own per-month rules", () => {
  // Vanilla's WeightPerMonth: kg/mo. below 100 (one decimal) and t/mo. above
  // (two), imperial on Weight's constants. Garbage processing and garbage
  // accumulation are these; deathcare and mail sorting are integers per month.
  const imperial = separators(UnitSystem.Freedom);

  it("weight per month", () => {
    assert.equal(formatWeightPerMonth(50), "50 kg/mo.");
    assert.equal(formatWeightPerMonth(100000), "100 t/mo.");
    assert.equal(formatWeightPerMonth(50, imperial), "110 lb/mo.");
    assert.equal(formatWeightPerMonth(100000, imperial), "110 tn/mo.");
    assert.equal(formatWeightPerMonth(0), "");
  });

  it("a plain count per month", () => {
    assert.match(formatPerMonth(1200), /^1.200 \/mo\.$/);
    assert.equal(formatPerMonth(0), "");
  });
});

describe("the details table shows the game's units", () => {
  // ConsumptionData.m_GarbageAccumulation is kilograms per month, and vanilla
  // shows it as WeightPerMonth.
  it("garbage produced is a weight per month", () => {
    const details = getBuildingDetailMetrics({ garbageAccumulation: 100000 } as never);
    const garbage = details.find((d) => d.key === "garbage");
    assert.equal(garbage && garbage.value, "100 t/mo.");
  });
});

describe("electricity follows the game's own units", () => {
  // Vanilla's Power: the raw figure is in hundreds of watts — below 10,000 it
  // shows raw/10 as kW (one decimal), above as raw/10,000 MW (two). Energy is
  // raw/10,000 MWh (one decimal).
  it("power", () => {
    assert.equal(formatPower(5000), "500 kW");
    assert.equal(formatPower(20000), "2 MW");
    assert.equal(formatPower(4000000), "400 MW");
    assert.equal(formatPower(0), "");
  });

  it("energy", () => {
    assert.equal(formatEnergy(150000), "15 MWh");
    assert.equal(formatEnergy(0), "");
  });

  it("a power plant's capacity and a battery's storage take those rules", () => {
    assert.equal(formatCapacity(4000000, "ServiceBuildings", "ServiceBuildings_Electricity", "PowerPlant"), "400 MW");
    assert.equal(formatCapacity(150000, "ServiceBuildings", "ServiceBuildings_Electricity", "Battery"), "15 MWh");
  });
});

describe("water volumes follow the game's own unit system", () => {
  const imperial = separators(UnitSystem.Freedom);

  // Vanilla binds WATER_CAPACITY and SEWAGE_CAPACITY with the volumePerMonth
  // unit: cubic metres a month, and US gallons a month under Freedom at the
  // game's own 264.172.
  for (const role of ["WaterPumpingStation", "SewageOutlet", "WastewaterTreatmentPlant"]) {
    it(`${role}: cubic metres a month, gallons a month under Freedom`, () => {
      const metric = formatCapacity(100000, "ServiceBuildings", "ServiceBuildings_Water", role);
      const freedom = formatCapacity(100000, "ServiceBuildings", "ServiceBuildings_Water", role, imperial);

      assert.match(metric, /m³\/mo\.$/);
      assert.equal(metric.replace(/[^0-9]/g, ""), "100000");
      assert.match(freedom, /gal\/mo\.$/);
      assert.equal(freedom.replace(/[^0-9]/g, ""), "26417200");
    });
  }

  it("a water building with no role still converts", () => {
    assert.match(formatCapacity(15000, "ServiceBuildings", "ServiceBuildings_Water", null, imperial), /gal\/mo\.$/);
  });
});

describe("a telecom facility's capacity is a data rate", () => {
  // Vanilla binds TelecomFacilityData.m_NetworkCapacity as NETWORK_CAPACITY
  // with the dataRate unit: the figure as gigabits a second, one decimal,
  // through Common.VALUE_GIGABIT_PER_SECOND.
  it("states gigabits a second in both unit systems", () => {
    const imperial = separators(UnitSystem.Freedom);

    assert.match(formatCapacity(2.5, "ServiceBuildings", "ServiceBuildings_Communications", "TelecomFacility"), /^2[.,]5 Gbit\/s$/);
    assert.match(formatCapacity(2.5, "ServiceBuildings", "ServiceBuildings_Communications", "TelecomFacility", imperial), /^2[.,]5 Gbit\/s$/);
  });
});

describe("unit templates", () => {
  // Every template the formatters fill: the key the game ships it under, and
  // the English used when the dictionary has none.
  type Group = "money" | "length" | "weight" | "power";
  const TEMPLATES: ReadonlyArray<readonly [group: Group, unit: string, key: string, english: string]> = [
    ["money", "plain", "Common.VALUE_MONEY", "¢{VALUE}"],
    ["money", "perMonth", "Common.VALUE_MONEY_PER_MONTH", "¢{VALUE}/mo"],
    ["money", "perKilometre", "Common.VALUE_MONEY_PER_KILOMETER", "¢{VALUE}/km"],
    ["money", "perKilometrePerMonth", "Common.VALUE_MONEY_PER_KILOMETER_PER_MONTH", "¢{VALUE}/km/mo"],
    ["money", "perMile", "Common.VALUE_MONEY_PER_MILE", "¢{VALUE}/mi"],
    ["money", "perMilePerMonth", "Common.VALUE_MONEY_PER_MILE_PER_MONTH", "¢{VALUE}/mi/mo"],
    ["length", "metre", "Common.VALUE_METER", "{VALUE} m"],
    ["length", "kilometre", "Common.VALUE_KILOMETER", "{VALUE} km"],
    ["length", "yard", "Common.VALUE_YARD", "{VALUE} yd"],
    ["length", "mile", "Common.VALUE_MILE", "{VALUE} mi"],
    ["length", "foot", "Common.VALUE_FOOT", "{VALUE} ft"],
    ["length", "cubicMetre", "Common.VALUE_CUBIC_METER", "{VALUE} m³"],
    ["length", "gallon", "Common.VALUE_GALLON", "{VALUE} gal"],
    ["length", "cubicMetrePerMonth", "Common.VALUE_CUBIC_METER_PER_MONTH", "{VALUE} m³/mo."],
    ["length", "gallonPerMonth", "Common.VALUE_GALLON_PER_MONTH", "{VALUE} gal/mo."],
    ["weight", "kilogram", "Common.VALUE_KILOGRAM", "{VALUE} kg"],
    ["weight", "ton", "Common.VALUE_TON", "{VALUE} t"],
    ["weight", "kiloton", "Common.VALUE_KILOTON", "{VALUE} kt"],
    ["weight", "pound", "Common.VALUE_POUND", "{VALUE} lb"],
    ["weight", "shortTon", "Common.VALUE_SHORT_TON", "{VALUE} tn"],
    ["weight", "shortKiloton", "Common.VALUE_SHORT_KILOTON", "{VALUE} ktn"],
    ["weight", "kilogramPerMonth", "Common.VALUE_KG_PER_MONTH", "{VALUE} kg/mo."],
    ["weight", "tonPerMonth", "Common.VALUE_TON_PER_MONTH", "{VALUE} t/mo."],
    ["weight", "poundPerMonth", "Common.VALUE_POUND_PER_MONTH", "{VALUE} lb/mo."],
    ["weight", "shortTonPerMonth", "Common.VALUE_SHORT_TON_PER_MONTH", "{VALUE} tn/mo."],
    ["power", "kilowatt", "Common.VALUE_KILOWATT", "{VALUE} kW"],
    ["power", "megawatt", "Common.VALUE_MEGAWATT", "{VALUE} MW"],
    ["power", "megawattHours", "Common.VALUE_MEGAWATT_HOURS", "{VALUE} MWh"],
    ["power", "gigabitPerSecond", "Common.VALUE_GIGABIT_PER_SECOND", "{VALUE} Gbit/s"],
  ];
  const unitsOf = (separators: NumberSeparators, group: Group) =>
    (separators[group] ?? {}) as Readonly<Record<string, string>>;

  it("reads each unit's template under its own key", () => {
    const keyed = getNumberSeparators((id) => `${id} {VALUE}`);

    for (const [group, unit, key] of TEMPLATES) {
      assert.equal(unitsOf(keyed, group)[unit], `${key} {VALUE}`, `${group}.${unit}`);
    }
    for (const group of ["money", "length", "weight", "power"] as const) {
      assert.deepEqual(
        Object.keys(unitsOf(keyed, group)).sort(),
        TEMPLATES.filter(([listed]) => listed === group).map(([, unit]) => unit).sort(),
        `${group} carries a unit this list does not name`,
      );
    }
    assert.equal(keyed.perMonth, "Common.VALUE_PER_MONTH {VALUE}");
  });

  it("falls back to the shipped English for each unit", () => {
    const english = getNumberSeparators();

    for (const [group, unit, , fallback] of TEMPLATES) {
      assert.equal(unitsOf(english, group)[unit], fallback, `${group}.${unit}`);
    }
    assert.equal(english.perMonth, "{VALUE} /mo.");
  });
});

describe("every measured formatter", () => {
  const metric = separators(UnitSystem.Metric);
  const imperial = separators(UnitSystem.Freedom);

  it("says nothing for a quantity with nothing to measure", () => {
    // Empty rather than a dash, so a card's line drops out entirely.
    const measured = {
      formatServiceRange, formatNetworkWidth, formatSpeedLimit, formatHeight, formatVolume, formatVolumePerMonth,
      formatWeight, formatWeightPerMonth, formatPerMonth, formatPower, formatEnergy, formatDataRate,
    };
    const nothing = [null, undefined, 0, -0, -1, Number.NaN, Number.POSITIVE_INFINITY, Number.NEGATIVE_INFINITY];

    for (const [name, format] of Object.entries(measured)) {
      for (const value of nothing) {
        assert.equal(format(value, metric), "", `${name}(${value})`);
        assert.equal(format(value, imperial), "", `${name}(${value}) under Freedom`);
      }
    }
  });

  it("changes length units at a kilometre, or at a mile under Freedom", () => {
    assert.equal(formatServiceRange(999, metric), "999 m");
    assert.equal(formatServiceRange(1000, metric), "1 km");
    assert.equal(formatServiceRange(1608, imperial), "1 759 yd");
    assert.equal(formatServiceRange(1609, imperial), "1 mi");
  });

  it("changes weight units at the game's thresholds in both systems", () => {
    assert.equal(formatWeight(99.94, metric), "99.9 kg");
    assert.equal(formatWeight(100, metric), "0.1 t");
    assert.equal(formatWeight(999_999, metric), "1 000 t");
    assert.equal(formatWeight(1_000_000, metric), "1 kt");
    assert.equal(formatWeight(99, imperial), "218 lb");
    assert.equal(formatWeight(100, imperial), "0.11 tn");
    assert.equal(formatWeight(9_071_847, imperial), "10 000 tn");
    assert.equal(formatWeight(9_071_847.4, imperial), "10 ktn");
  });

  it("changes weight-a-month units at a hundred kilograms in both systems", () => {
    assert.equal(formatWeightPerMonth(99.94, metric), "99.9 kg/mo.");
    assert.equal(formatWeightPerMonth(100, metric), "0.1 t/mo.");
    assert.equal(formatWeightPerMonth(99, imperial), "218 lb/mo.");
    assert.equal(formatWeightPerMonth(100, imperial), "0.11 tn/mo.");
  });

  it("keeps places only below 100 of a unit, as the game's number formatter does", () => {
    assert.equal(formatWeight(99_994, metric), "99.99 t");
    assert.equal(formatWeight(123_456, metric), "123 t");
    assert.equal(formatWeight(123_456_789, metric), "123 kt");
    assert.equal(formatWeightPerMonth(123_456, metric), "123 t/mo.");
    assert.equal(formatPower(999, metric), "99.9 kW");
    assert.equal(formatPower(1_234_567, metric), "123 MW");
    assert.equal(formatEnergy(1_234_567, metric), "123 MWh");
    assert.equal(formatEnergy(994_000, metric), "99.4 MWh");
    assert.equal(formatDataRate(123.45, metric), "123 Gbit/s");
    assert.equal(formatDataRate(12.34, metric), "12.3 Gbit/s");
  });

  it("changes power units at ten thousand, the same in both systems", () => {
    assert.equal(formatPower(9999, metric), "1 000 kW");
    assert.equal(formatPower(10_000, metric), "1 MW");
    assert.equal(formatPower(10_000, imperial), "1 MW");
  });

  it("converts a height and a volume a month under Freedom", () => {
    assert.equal(formatHeight(30.4, imperial), "100 ft");
    assert.equal(formatVolumePerMonth(10, metric), "10 m³/mo.");
    assert.equal(formatVolumePerMonth(10, imperial), "2 642 gal/mo.");
  });
});
