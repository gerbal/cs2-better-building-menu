import assert from "node:assert/strict";
import { after, it } from "node:test";
import type { ReactNode } from "react";
import { act, create, type ReactTestRenderer } from "react-test-renderer";
import { catalogPage } from "../harness/render";
import { FakeElement, installFakeDom } from "../harness/fakeDom";
import { seed } from "../harness/seed";
import { AssetMenuSlot, KeptAssetMenu } from "../../src/mods/BuildingMenu/KeptAssetMenu";
import { RemoveVanillaAssetMenuComponent } from "../../src/mods/RemoveVanillaAssetMenu/RemoveVanillaAssetMenu";
import { AssetMenuWidth$, BuildingCatalog$, OwnsCurrentMenu$, ReplaceVanillaBuildMenu$ } from "../../src/mods/bindings";

// A file of its own: a failed kept menu stays failed for the session, so nothing
// after this in the same process would see it work.
const Vanilla = ({ children }: { children?: ReactNode }) => <div data-vanilla="true">{children}</div>;
const AssetMenuExtension = RemoveVanillaAssetMenuComponent(Vanilla as never) as unknown as () => JSX.Element;

const originalError = console.error;
const restoreDom = installFakeDom();

after(() => {
  restoreDom();
  console.error = originalError;
});

it("puts the game's own menu back when the kept menu fails to draw", () => {
  console.error = () => undefined;
  seed(AssetMenuWidth$, 1441);
  seed(ReplaceVanillaBuildMenu$, true);
  seed(OwnsCurrentMenu$, true);

  let kept!: ReactTestRenderer;
  let point!: ReactTestRenderer;
  act(() => {
    kept = create(<KeptAssetMenu />);
    point = create(<AssetMenuExtension />, { createNodeMock: () => new FakeElement() });
  });
  assert.equal(point.root.findAllByType(AssetMenuSlot).length, 1);

  // A page the menu cannot draw.
  const broken = catalogPage([], { menu: "Roads" });
  Object.defineProperty(broken, "items", { get: () => { throw new Error("cannot draw"); } });
  act(() => seed(BuildingCatalog$, broken));

  assert.equal(point.root.findAllByType(AssetMenuSlot).length, 0);
  assert.equal(point.root.findAll((node) => node.props["data-vanilla"] === "true").length, 1);

  act(() => point.unmount());
  act(() => kept.unmount());
});
