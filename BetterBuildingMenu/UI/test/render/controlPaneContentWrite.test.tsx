import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";
import { act } from "react-test-renderer";
import { catalogPage, entry } from "../harness/render";
import { resetBindings, triggers } from "../harness/stubs/cs2-api";
import { mountEach } from "../harness/mount";
import { seed } from "../harness/seed";
import { resetAssetMenuView } from "../../src/domain/menu/assetMenuViewStore";
import { forgetContentWrites } from "../../src/domain/filters/contentWrites";
import { ControlPane } from "../../src/menu/pane/ControlPane/ControlPane";
import { CONTENT_FACET_ID, CONTENT_MODS, CONTENT_PACK_PREFIX, CONTENT_VANILLA } from "../../src/domain/filters/assetPackSelection";
import {
  AssetMenu$,
  AssetMenuFacets$,
  BuildingCatalog$,
  ModsSelected$,
  SelectedAssetPacks$,
  VanillaSelected$,
} from "../../src/bindings/bindings";

const HOTELS = { index: 36916, version: 1 };
const HOTELS_ID = `${CONTENT_PACK_PREFIX}36916:1`;

// Every trigger in the order it was fired, with its group, so the game's own setter is told
// apart from ours.
const sent = () => triggers.map((call) => `${call.group}.${call.name}`);

/**
 * cm-tzku: the game's Content setters re-arm from a stale binding, and C# puts BBM's card back
 * only if its guard comes just before the setter and its settle just after, in one handler.
 * Moving either, or dropping the settle, passes every shape test and brings the bug back.
 */
describe("a Content write from the control pane", () => {
  const tree = mountEach();

  beforeEach(() => {
    resetBindings();
    resetAssetMenuView();
    forgetContentWrites();
    seed(AssetMenu$, "Zones");
    seed(BuildingCatalog$, catalogPage([entry(1)]));
    seed(SelectedAssetPacks$, [HOTELS]);
    seed(VanillaSelected$, true);
    seed(ModsSelected$, false);
    seed(AssetMenuFacets$, {
      groups: [
        {
          id: CONTENT_FACET_ID,
          label: "Content",
          narrowing: true,
          options: [
            { id: CONTENT_VANILLA, label: "Base game", selected: true },
            { id: CONTENT_MODS, label: "Mods", selected: false },
            { id: HOTELS_ID, label: "Hotels And Motels", selected: true },
          ],
        },
      ],
      hasSelection: true,
    });
    tree.mount(<ControlPane />);
    triggers.length = 0;
  });

  const toggle = (optionId: string) =>
    act(() => tree.root.find((node) => typeof node.props.onToggleOption === "function").props.onToggleOption(CONTENT_FACET_ID, optionId));

  it("brackets the game's setter with the guard and the settle", () => {
    for (const [optionId, setter] of [
      [CONTENT_VANILLA, "toolbar.setVanillaSelected"],
      [CONTENT_MODS, "toolbar.setModsSelected"],
      [HOTELS_ID, "toolbar.setSelectedAssetPacks"],
    ]) {
      triggers.length = 0;
      toggle(optionId);

      assert.deepEqual(
        sent(),
        ["BetterBuildingMenu.GuardToolbarContentToggle", setter, "BetterBuildingMenu.SettleToolbarContentToggle"],
        optionId
      );
    }
  });

  it("announces the state it hands the game's setter", () => {
    toggle(HOTELS_ID);

    const guard = triggers.find((call) => call.name === "GuardToolbarContentToggle")!;
    const setter = triggers.find((call) => call.name === "setSelectedAssetPacks")!;
    assert.deepEqual(guard.args, ["", true, false]);
    assert.deepEqual(setter.args, [[]]);
  });

  it("builds a second quick tick on the first, before the bindings show it", () => {
    // Untick Hotels, then tick Mods, with the bindings still on the state from before
    // either: the second write's guard must carry Hotels unticked, not ticked again.
    toggle(HOTELS_ID);
    triggers.length = 0;
    toggle(CONTENT_MODS);

    const guard = triggers.find((call) => call.name === "GuardToolbarContentToggle")!;
    const setter = triggers.find((call) => call.name === "setModsSelected")!;
    assert.deepEqual(guard.args, ["", true, true]);
    assert.deepEqual(setter.args, [true]);
  });

  it("builds on the bindings again once they show the write", () => {
    toggle(HOTELS_ID);
    act(() => seed(SelectedAssetPacks$, []));
    // The game's own Hotels button ticks it back: the rail must see that, not its old write.
    act(() => seed(SelectedAssetPacks$, [HOTELS]));
    triggers.length = 0;
    toggle(CONTENT_MODS);

    const guard = triggers.find((call) => call.name === "GuardToolbarContentToggle")!;
    assert.deepEqual(guard.args, ["36916", true, true]);
  });

  it("clears the game's Content state on Reset menu, as Clear filters does", () => {
    act(() => tree.root.find((node) => typeof node.props.className === "string" && node.type === "button" && /reset/i.test(node.props.className)).props.onClick());

    assert.deepEqual(sent(), [
      "BetterBuildingMenu.SetAssetMenuViewMode",
      "BetterBuildingMenu.ResetAssetMenu",
      "BetterBuildingMenu.GuardToolbarContentToggle",
      "toolbar.setSelectedAssetPacks",
      "toolbar.setVanillaSelected",
      "BetterBuildingMenu.SettleToolbarContentToggle",
    ]);
  });

  it("clears a tick the bindings have not shown yet", () => {
    toggle(CONTENT_MODS);
    triggers.length = 0;
    act(() => tree.root.find((node) => node.props["aria-label"] === "Clear filters" && typeof node.props.onSelect === "function").props.onSelect());

    assert.deepEqual(sent(), [
      "BetterBuildingMenu.ClearAssetMenuFilters",
      "BetterBuildingMenu.GuardToolbarContentToggle",
      "toolbar.setSelectedAssetPacks",
      "toolbar.setVanillaSelected",
      "toolbar.setModsSelected",
      "BetterBuildingMenu.SettleToolbarContentToggle",
    ]);
    assert.deepEqual(triggers.find((call) => call.name === "setModsSelected")!.args, [false]);
  });

  it("brackets Clear filters' setters the same way", () => {
    act(() => tree.root.find((node) => node.props["aria-label"] === "Clear filters" && typeof node.props.onSelect === "function").props.onSelect());

    assert.deepEqual(sent(), [
      "BetterBuildingMenu.ClearAssetMenuFilters",
      "BetterBuildingMenu.GuardToolbarContentToggle",
      "toolbar.setSelectedAssetPacks",
      "toolbar.setVanillaSelected",
      "BetterBuildingMenu.SettleToolbarContentToggle",
    ]);
  });
});

describe("a Content state that does not narrow", () => {
  const tree = mountEach();

  beforeEach(() => {
    resetBindings();
    resetAssetMenuView();
    forgetContentWrites();
    seed(AssetMenu$, "Zones");
    seed(BuildingCatalog$, catalogPage([entry(1)]));
    // Base game ticked where the game's own row draws it: the game's state, not a BBM filter.
    seed(SelectedAssetPacks$, []);
    seed(VanillaSelected$, true);
    seed(ModsSelected$, false);
    seed(AssetMenuFacets$, {
      groups: [
        {
          id: CONTENT_FACET_ID,
          label: "Content",
          narrowing: false,
          options: [
            { id: CONTENT_VANILLA, label: "Base game", selected: true },
            { id: CONTENT_MODS, label: "Mods", selected: false },
            { id: HOTELS_ID, label: "Hotels And Motels", selected: false },
          ],
        },
      ],
      hasSelection: false,
    });
    tree.mount(<ControlPane />);
    triggers.length = 0;
  });

  const toggle = (optionId: string) =>
    act(() => tree.root.find((node) => typeof node.props.onToggleOption === "function").props.onToggleOption(CONTENT_FACET_ID, optionId));
  const reset = () =>
    act(() => tree.root.find((node) => typeof node.props.className === "string" && node.type === "button" && /reset/i.test(node.props.className)).props.onClick());

  it("is left alone by Reset menu", () => {
    reset();

    assert.deepEqual(sent(), ["BetterBuildingMenu.SetAssetMenuViewMode", "BetterBuildingMenu.ResetAssetMenu"]);
  });

  it("clears a first tick on Reset menu before the bindings show it", () => {
    // The facets that would say the tick narrows arrive with the bindings, a frame or more on.
    toggle(HOTELS_ID);
    triggers.length = 0;
    reset();

    assert.deepEqual(sent(), [
      "BetterBuildingMenu.SetAssetMenuViewMode",
      "BetterBuildingMenu.ResetAssetMenu",
      "BetterBuildingMenu.GuardToolbarContentToggle",
      "toolbar.setSelectedAssetPacks",
      "toolbar.setVanillaSelected",
      "BetterBuildingMenu.SettleToolbarContentToggle",
    ]);
    assert.deepEqual(triggers.find((call) => call.name === "setSelectedAssetPacks")!.args, [[]]);
  });
});
