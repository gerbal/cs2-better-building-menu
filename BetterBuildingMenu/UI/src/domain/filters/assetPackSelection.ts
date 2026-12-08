/**
 * The asset-pack facet, which reads and writes the GAME's selection rather than
 * a second one of its own — the toolbar already owns this axis. The game's row is
 * per category (ToolbarUISystem.BindPacks), the menu is wider: the rail carries the
 * packs that row cannot reach, and never restates the ones it lists (cm-q7a2).
 */

import type { Command } from "../commands";
import type { AssetMenuFacetState } from "./buildingCatalogFacets";
import type { FacetId } from "../sharedContracts.generated";
import type { ToolbarEntity, ToolbarEntityRef } from "../menu/toolbarEntity";

export const CONTENT_FACET_ID = "content" satisfies FacetId;

/** Base game — the game's own Vanilla toggle owns it. */
export const CONTENT_VANILLA = "vanilla";
/** Mod assets — the game's own Mods toggle owns it. */
export const CONTENT_MODS = "mods";
/** A creator pack, then "index:version". */
export const CONTENT_PACK_PREFIX = "pack:";
/** A DLC shipping no pack, then its numeric id. Ours to filter. */
export const CONTENT_DLC_PREFIX = "dlc:";

export function parseAssetPackId(id: string | null | undefined): ToolbarEntityRef | null {
  const raw = (id ?? "").startsWith(CONTENT_PACK_PREFIX)
    ? (id ?? "").slice(CONTENT_PACK_PREFIX.length)
    : (id ?? "");
  const parts = raw.split(":");

  if (parts.length !== 2) {
    return null;
  }

  const index = Number(parts[0]);
  const version = Number(parts[1]);

  return Number.isInteger(index) && Number.isInteger(version) ? { index, version } : null;
}

/**
 * The index out of whichever shape the binding used: the toolbar hands out
 * entities as a bare index, a string, or an {index, version} pair, and a
 * reader has to take all three. See toolbarEntity.ts.
 */
export function assetPackIndex(entity: ToolbarEntity | null | undefined): number | null {
  if (typeof entity === "number") {
    return Number.isInteger(entity) ? entity : null;
  }

  if (typeof entity === "string") {
    const parsed = Number(entity.split(":")[0]);
    return Number.isInteger(parsed) ? parsed : null;
  }

  return entity && Number.isInteger(entity.index) ? entity.index : null;
}

/**
 * The selection with this pack added or taken away. Existing entries pass
 * through UNCHANGED: they may be bare indices, and rebuilding one as a pair
 * would mean inventing a version. Only the added pack is minted, from its id.
 */
export function toggleAssetPack(
  selected: readonly ToolbarEntity[] | null | undefined,
  optionId: string
): ToolbarEntity[] {
  const current = selected ? [...selected] : [];
  const pack = parseAssetPackId(optionId);

  if (!pack) {
    return current;
  }

  return current.some((entity) => assetPackIndex(entity) === pack.index)
    ? current.filter((entity) => assetPackIndex(entity) !== pack.index)
    : [...current, pack];
}

/** A facet toggle: the facet's id, then the option's. */
type FacetToggleCommand = Extract<Command, { method: "ToggleAssetMenuFacet" }>;

/** Whether a command toggles an option on the Content axis. */
export function isContentFacetCommand(command: Command | null | undefined): command is FacetToggleCommand {
  return command?.method === "ToggleAssetMenuFacet" && command.args[0] === CONTENT_FACET_ID;
}

export type ContentOptionKind = "vanilla" | "mods" | "pack" | "dlc";

/** The game's Content state: the ticked packs and the Base game and Mods toggles. */
export interface ToolbarContentState {
  packs: ToolbarEntity[];
  vanillaSelected: boolean;
  modsSelected: boolean;
}

/** What Clear filters leaves of the game's Content state. */
export const CLEARED_CONTENT: Readonly<ToolbarContentState> = Object.freeze({
  packs: [],
  vanillaSelected: false,
  modsSelected: false,
});

/**
 * The game's Content state once this option's toggle has run. The rail hands the
 * same packs to the game's trigger and announces the whole state to C# just before
 * it, so the two cannot disagree (cm-tzku).
 */
export function contentAfterToggle(
  kind: "pack" | "vanilla" | "mods",
  optionId: string,
  state: Readonly<{ packs: readonly ToolbarEntity[] | null | undefined; vanillaSelected: boolean; modsSelected: boolean }>
): ToolbarContentState {
  const packs = state.packs ? [...state.packs] : [];

  switch (kind) {
    case "pack":
      return { packs: toggleAssetPack(packs, optionId), vanillaSelected: state.vanillaSelected, modsSelected: state.modsSelected };
    case "vanilla":
      return { packs, vanillaSelected: !state.vanillaSelected, modsSelected: state.modsSelected };
    case "mods":
      return { packs, vanillaSelected: state.vanillaSelected, modsSelected: !state.modsSelected };
  }
}

/**
 * Which piece of state owns this option. Content is one axis over four of
 * them, and the prefix is how a click finds its owner without the rail knowing
 * anything about packs or DLC. C# mints the ids — see Domain/Query/ContentOption.cs.
 */
export function contentOptionKind(optionId: string): ContentOptionKind {
  if (optionId === CONTENT_VANILLA) {
    return "vanilla";
  }
  if (optionId === CONTENT_MODS) {
    return "mods";
  }

  return optionId.startsWith(CONTENT_DLC_PREFIX) ? "dlc" : "pack";
}

/**
 * Whether the Content group is showing chips. Three of its owners are the game's
 * (see the header), so Clear filters, which resets only our own facets, has to
 * reset those too while this holds, or it leaves a pack chip standing. When it
 * does not, Content is at rest or ticked only where the game's row shows it lit,
 * and Clear leaves the game alone, unless a rail write is still in flight: its
 * facets have not arrived, so Clear and Reset count it as narrowing.
 */
export function contentGroupNarrows(facets: AssetMenuFacetState | null | undefined): boolean {
  return (facets?.groups ?? []).some((group) => group?.id === CONTENT_FACET_ID && group.narrowing === true);
}
