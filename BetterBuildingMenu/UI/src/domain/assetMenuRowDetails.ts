/**
 * The context an expanded catalog row shows beyond its projected numbers: the
 * game's description, the upgrades, and where the building comes from. Not the
 * engine's BuildingFlags, which were cut with the Placement facet (cm-0rp6.10):
 * names like "Has low voltage node" are engine internals, in English only.
 */

export interface BuildingProvenanceChip {
  label: string;
  value: string;
}

/**
 * The localization keys the game itself uses for a prefab's description, tried
 * in order. Built from `prefabName`, which every entry already carries, so the
 * description costs no backend projection.
 */
export function getBuildingDescriptionKeys(prefabName: string | null | undefined): string[] {
  const name = prefabName?.trim();
  if (!name) return [];

  return [`Assets.DESCRIPTION[${name}]`, `Assets.UPGRADE_DESCRIPTION[${name}]`];
}

/**
 * The game's own sentence about an asset, or null when it has none. `translate`
 * echoes a missing key back rather than returning null, so the prefix check is
 * what stops a raw key rendering as prose. Two callers have to agree on this.
 */
export function resolveAssetDescription(
  prefabName: string | null | undefined,
  translate: (key: string, fallback: string) => string | null,
): string | null {
  for (const key of getBuildingDescriptionKeys(prefabName)) {
    const text = translate(key, "")?.trim();

    if (text && !text.startsWith("Assets.")) {
      // The game's text carries a CRLF between its sentences and this engine
      // cannot honour it — `white-space: pre-line` computes to `normal` — so
      // the break is collapsed here and what is returned is what is drawn.
      return text.replace(/\s+/g, " ").trim();
    }
  }

  return null;
}

/**
 * How much description a three-line hover card holds. A character count rather
 * than a width, because the game scales container and glyphs together, so the
 * characters per line hold across resolutions; the CSS max-height still clips.
 */
export const ASSET_DESCRIPTION_CLAMP_CHARS = 150;

/**
 * Cut a description to the card's three lines, and say so in the TEXT: Cohtml
 * has no `-webkit-line-clamp` and computes a gradient mask to `none`, so a CSS
 * clip alone reads as a fault. On a word boundary, or it reads as corruption.
 */
export function clampAssetDescription(
  text: string | null | undefined,
  maxChars: number = ASSET_DESCRIPTION_CLAMP_CHARS,
): string | null {
  const full = text?.trim();

  if (!full) {
    return null;
  }

  const budget = Number.isFinite(maxChars) ? Math.max(1, Math.floor(maxChars)) : ASSET_DESCRIPTION_CLAMP_CHARS;

  if (full.length <= budget) {
    return full;
  }

  const cut = full.slice(0, budget);
  const lastSpace = cut.lastIndexOf(" ");
  // A single word longer than the whole budget has no boundary to cut on, and
  // half of it is still better than none of it.
  const word = lastSpace > 0 ? cut.slice(0, lastSpace) : cut;

  // Prefer a whole sentence, since a dangling first word of the next one reads
  // as a fault. Only in the back half of the budget: further back, honouring
  // the sentence throws away a line of text to save a word.
  const sentence = lastSentenceEnd(word);
  const head = sentence >= budget / 2 ? word.slice(0, sentence) : word;

  return `${head.replace(/[\s,.;:]+$/, "")}…`;
}

/** Index of the last sentence terminator, or -1. */
function lastSentenceEnd(text: string): number {
  for (let i = text.length - 1; i >= 0; i--) {
    const char = text[i];

    // Followed by a space or nothing, so a decimal point or an abbreviation
    // mid-word is not mistaken for the end of a thought.
    if ((char === "." || char === "!" || char === "?") && (i === text.length - 1 || text[i + 1] === " ")) {
      return i;
    }
  }

  return -1;
}

export function getBuildingExtensionLabels(extensions: readonly string[] | null | undefined): string[] {
  if (!extensions?.length) return [];

  return extensions.map((extension) => extension.trim()).filter((extension) => extension.length > 0);
}

export function getBuildingProvenanceChips(
  entry: {
    dlcId?: string | null;
    sourceLabel?: string | null;
    theme?: string | null;
    assetPacks?: readonly string[] | null;
    provenance?: string | null;
  },
  translate?: (key: string) => string | null
): BuildingProvenanceChip[] {
  // In the game's own words where it has them, the way its own filters name
  // these. Not through our facets: Source and Theme are not facets any more
  // (cm-0rp6.9), since the game's row has Vanilla, Mods and Theme. A key the
  // dictionary lacks may come back as itself, which is no name.
  const named = (key: string, raw: string): string => {
    const text = translate?.(key)?.trim();
    return text && text !== key ? text : raw;
  };

  // Vanilla's pack filter titles a pack with Assets.NAME[<pack prefab name>].
  const packs = (entry.assetPacks ?? [])
    .map((pack) => pack.trim())
    .filter((pack) => pack.length > 0)
    .map((pack) => named(`Assets.NAME[${pack}]`, pack));
  // And its theme filter a theme with Assets.THEME[<theme prefab name>].
  const theme = (entry.theme ?? "").trim();

  // Colossal.PSI.Common.DlcId's sentinels. None is a DLC, and the Source chip
  // already says where a base-game asset came from, so they draw no chip.
  const dlcId = (entry.dlcId ?? "").trim();
  const isDlcSentinel = dlcId === "-2009" || dlcId === "-1" || dlcId === "-1111";
  // The adapter's title for the DLC, resolved once per id.
  const dlcName = isDlcSentinel ? "" : entry.sourceLabel?.trim() || dlcId;

  const chips: BuildingProvenanceChip[] = [
    { label: "DLC", value: dlcName },
    { label: "Theme", value: theme && named(`Assets.THEME[${theme}]`, theme) },
    { label: "Pack", value: packs.join(", ") },
    { label: "Source", value: sourceWords(entry.provenance) },
  ];

  return chips.filter((chip) => chip.value.length > 0);
}

/** The adapter's two provenance values in the words the Group by Source headings use. */
function sourceWords(provenance: string | null | undefined): string {
  const value = (provenance ?? "").trim();

  switch (value.toLowerCase()) {
    case "vanilla":
      return "Base game";
    case "custom":
      return "Custom content";
    default:
      return value;
  }
}

/**
 * What a building gives the city, in the game's own words, so there is no second
 * vocabulary to invent. LEISURE_TYPE is the fuller word but covers only seven
 * types; LEISURE_APPEAL_TYPE covers every LeisureType, including the five 1.7.0
 * added (CityPark2 is "City Park"). The last resort splits the enum name rather
 * than guess a nicer word.
 */
export function leisureLabel(
  leisureType: string | null | undefined,
  translate: (key: string, fallback: string | null) => string | null,
): string {
  const name = (leisureType ?? "").trim();

  if (name === "") {
    return "";
  }

  const spelled = name.replace(/([a-z0-9])([A-Z])/g, "$1 $2");

  return (
    translate(`Properties.LEISURE_TYPE[${name}]`, null) ??
    translate(`Properties.LEISURE_APPEAL_TYPE[${name}]`, null) ??
    spelled
  );
}
