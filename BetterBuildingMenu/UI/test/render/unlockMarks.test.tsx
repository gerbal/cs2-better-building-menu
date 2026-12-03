import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { renderHtml, entry } from "../harness/render";
import { seed } from "../harness/seed";
import { resetBindings } from "../harness/stubs/cs2-api";
import { resetModules, setModule } from "../harness/stubs/cs2-modding";
import { declarationsOf } from "../harness/compiledCss";
import type { BuildingCatalogEntry } from "../../src/domain/catalog/buildingCatalog";
import { VANILLA_MODULES } from "../../src/game/vanillaModules";
import { ASSET_MENU_TABLE_METRICS } from "../../src/domain/layout/assetMenuLayout";
import { BuildingGrid } from "../../src/menu/results/BuildingGrid/BuildingGrid";
import { BuildingList } from "../../src/menu/results/BuildingList/BuildingList";
import { TableView } from "../../src/menu/results/AssetMenuResults/TableView";
import { MenuCategoryStrip } from "../../src/menu/MenuCategoryStrip/MenuCategoryStrip";
import {
  AssetMenu$,
  AssetMenuCategories$,
  AssetMenuCategory$,
  AssetMenuCategoryCounts$,
  AssetMenuExpandedCategories$,
  AssetMenuNewUnlockCategories$,
  AssetMenuNewUnlockTabs$,
  AssetMenuNewUnlocks$,
  AssetMenuSchoolTierCounts$,
  AssetMenuStripTabs$,
} from "../../src/bindings/bindings";

const BADGE = VANILLA_MODULES.UnlockHighlightBadge;

/** The ids of the entries drawn with the "new" pip, in page order. */
const marked = (html: string): number[] =>
  [...html.matchAll(/data-catalog-entry="(\d+)"(?:(?!data-catalog-entry=).)*?data-unlock-mark/gs)].map(([, id]) => Number(id));

// One without a picture: a row draws a placeholder in its place, and that is as new.
const entries: BuildingCatalogEntry[] = [
  entry(1, { thumbnail: "Media/One.png" }),
  entry(2, { isUnique: true, thumbnail: "Media/Two.png" }),
  entry(3),
];

const views: Record<string, () => string> = {
  grid: () => renderHtml(<BuildingGrid entries={entries} onPlace={() => {}} />),
  list: () => renderHtml(<BuildingList entries={entries} onPlace={() => {}} />),
  cards: () => renderHtml(<BuildingList entries={entries} variant="cards" onPlace={() => {}} />),
  table: () =>
    renderHtml(
      <TableView
        items={entries}
        emptyState={null}
        density="default"
        metrics={ASSET_MENU_TABLE_METRICS}
        columnStyle={() => ({})}
        nameBudget={40}
        sortColumn="Name"
        descending={false}
        onSort={() => {}}
        expandedId={null}
        onToggleExpanded={() => {}}
        onPlace={() => {}}
        footer={null}
      />
    ),
};

describe("the newly-unlocked mark", () => {
  beforeEach(() => {
    resetBindings();
    resetModules();
  });

  for (const [view, draw] of Object.entries(views)) {
    it(`pips in the ${view} exactly the entries C# marks new`, () => {
      seed(AssetMenuNewUnlocks$, [2, 3, 99]);
      assert.deepEqual(marked(draw()), [2, 3]);
    });

    it(`pips nothing in the ${view} once the marks have been retired`, () => {
      seed(AssetMenuNewUnlocks$, []);
      assert.deepEqual(marked(draw()), []);
    });
  }

  it("draws nothing, and still draws the tile, when the game no longer has its pip", () => {
    setModule(BADGE.path, BADGE.name, undefined);
    seed(AssetMenuNewUnlocks$, [1]);

    const html = views.grid();

    assert.ok(html.includes('data-catalog-entry="1"'));
    assert.deepEqual(marked(html), []);
  });
});

describe("the newly-unlocked mark on the strip", () => {
  beforeEach(() => {
    resetBindings();
    resetModules();
    const category = (id: string) => ({ id, name: id, icon: `Media/Game/Icons/${id}.svg`, priority: 0 });
    seed(AssetMenu$, "Healthcare");
    seed(AssetMenuCategories$, [category("HealthcareHealth"), category("HealthcareDeath")]);
    seed(AssetMenuCategory$, "");
    seed(AssetMenuCategoryCounts$, [
      { id: "", count: 9 },
      { id: "HealthcareHealth", count: 6 },
      { id: "HealthcareDeath", count: 3 },
    ]);
  });

  /** The tabs, by tooltip, that carry the pip. */
  const pipped = (html: string): string[] =>
    [...html.matchAll(/<button[^>]*title="([^"]*)"[^>]*>(?:(?!<\/button>).)*?data-unlock-mark(?:(?!<\/button>).)*?<\/button>/gs)].map(([, title]) => title);

  it("pips the tabs C# names, and only those", () => {
    seed(AssetMenuNewUnlockCategories$, ["HealthcareDeath"]);

    const tabs = pipped(renderHtml(<MenuCategoryStrip />));

    assert.equal(tabs.length, 1);
    assert.match(tabs[0], /HealthcareDeath/);
  });

  it("pips none with nothing new", () => {
    assert.deepEqual(pipped(renderHtml(<MenuCategoryStrip />)), []);
  });
});

describe("the newly-unlocked mark on the strip's tier and branch tabs", () => {
  const category = (id: string) => ({ id, name: id, icon: `Media/Game/Icons/${id}.svg`, priority: 0 });
  const tab = (id: string, count: number, label = "") => ({ id, count, icon: "", label });

  /** The tabs, by tooltip, that carry the pip. */
  const pipped = (html: string): string[] =>
    [...html.matchAll(/<button[^>]*title="([^"]*)"[^>]*>(?:(?!<\/button>).)*?data-unlock-mark(?:(?!<\/button>).)*?<\/button>/gs)].map(([, title]) => title);

  beforeEach(() => {
    resetBindings();
    resetModules();
    seed(AssetMenuCategory$, "");
  });

  it("pips the school level holding a new school, and only it", () => {
    // The levels stand in for the one category isEducation names.
    seed(AssetMenu$, "Education & Research");
    seed(AssetMenuCategories$, [category("Education"), category("Research")]);
    seed(AssetMenuCategoryCounts$, [
      { id: "", count: 5 },
      { id: "Education", count: 4 },
      { id: "Research", count: 1 },
    ]);
    seed(AssetMenuSchoolTierCounts$, [tab("1", 1), tab("2", 1), tab("3", 1), tab("4", 1)]);
    seed(AssetMenuNewUnlockTabs$, ["3"]);

    assert.deepEqual(pipped(renderHtml(<MenuCategoryStrip />)), ["College (1)"]);
  });

  it("pips the expanded category's branch holding a new asset, and only it", () => {
    seed(AssetMenu$, "Healthcare");
    seed(AssetMenuCategories$, [category("HealthcareHealth"), category("HealthcareDeath")]);
    seed(AssetMenuCategoryCounts$, [
      { id: "", count: 3 },
      { id: "HealthcareHealth", count: 2 },
      { id: "HealthcareDeath", count: 1 },
    ]);
    seed(AssetMenuExpandedCategories$, [
      { categoryId: "HealthcareHealth", tabs: [tab("Clinics", 1), tab("Hospitals", 1)] },
    ]);
    seed(AssetMenuNewUnlockTabs$, ["Hospitals"]);

    const tabs = pipped(renderHtml(<MenuCategoryStrip />));

    assert.equal(tabs.length, 1);
    assert.match(tabs[0], /^Hospitals/);
  });

  it("pips the fallback strip's branch holding a new asset, and only it", () => {
    seed(AssetMenu$, "Garbage");
    seed(AssetMenuCategories$, [category("GarbageGarbage")]);
    seed(AssetMenuCategoryCounts$, [
      { id: "", count: 3 },
      { id: "GarbageGarbage", count: 3 },
    ]);
    seed(AssetMenuStripTabs$, [tab("Landfills", 1), tab("Recycling", 2)]);
    seed(AssetMenuNewUnlockTabs$, ["Recycling"]);

    assert.deepEqual(pipped(renderHtml(<MenuCategoryStrip />)), ["Recycling (2)"]);
  });

  it("pips none of them with nothing new", () => {
    seed(AssetMenu$, "Garbage");
    seed(AssetMenuCategories$, [category("GarbageGarbage")]);
    seed(AssetMenuStripTabs$, [tab("Landfills", 1), tab("Recycling", 2)]);

    assert.deepEqual(pipped(renderHtml(<MenuCategoryStrip />)), []);
  });
});

describe("the newly-unlocked mark's size", () => {
  // Vanilla's pip is 16rem whatever it sits on; at that size it would bury a
  // 24rem row icon. Scaled to a quarter of each picture, 8rem at least.
  const cases: [string, string, string][] = [
    ["menu/results/BuildingGrid/buildingGrid.module.scss", ".tile .artwork .newMark", "11.25rem"],
    ["menu/results/BuildingList/buildingList.module.scss", ".artwork .newMark", "8rem"],
    ["menu/results/BuildingList/buildingList.module.scss", ".artworkLarge .newMarkLarge", "10rem"],
    ["menu/results/BuildingList/buildingList.module.scss", ".iconPlaceholder .newMark", "8rem"],
    ["menu/results/AssetMenuResults/assetMenuResults.module.scss", ".thumbnail .newMark", "15rem"],
    ["menu/MenuCategoryStrip/menuCategoryStrip.module.scss", ".tab .tabNewMark", "8rem"],
  ];

  for (const [sheet, selector, size] of cases) {
    it(`is ${size} at ${selector}, in the corner, through longhands`, () => {
      const declared = declarationsOf(sheet, selector);

      assert.equal(declared.width, size);
      assert.equal(declared["border-top-width"], size);
      assert.equal(declared.top, "0");
      assert.equal(declared.right, "0");
      // A shorthand here would reset the game's colour.
      assert.equal(declared["border-top"], undefined);
    });
  }
});
