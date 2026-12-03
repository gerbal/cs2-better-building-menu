import { fontSizeRatio } from "./textScale";
import sizes from "./assetMenuLayout.module.scss";
import {
  ASSET_MENU_CATALOG_DEFAULT,
  ASSET_MENU_CATALOG_FILL_SNAP,
  ASSET_MENU_CATALOG_MIN_WIDTH,
  ASSET_MENU_DEFAULT_HEIGHT,
  ASSET_MENU_MAX_HEIGHT,
  ASSET_MENU_MIN_HEIGHT,
} from "../sharedContracts.generated";

/**
 * A length assetMenuGeometry.scss states, exported by assetMenuLayout.module.scss,
 * in rem; NaN when there is no such length. The stylesheets draw these, so they
 * hold the numbers and the arithmetic here reads them rather than a copy.
 */
function sheetRem(name: string): number {
  const length = /^(\d+(?:\.\d+)?)rem$/.exec(sizes[name] ?? "");
  return length ? Number(length[1]) : Number.NaN;
}

/**
 * Geometry shared by the asset menu resize affordance and its contract
 * tests. Values are in the same rem-like units as the width binding.
 */
export const ASSET_MENU_CHROME_WIDTH = 35;
export const ASSET_MENU_MIN_WIDTH = 700 + ASSET_MENU_CHROME_WIDTH;
// The asset menu shell is bottom-aligned above the native toolbar. Reserve space
// for that toolbar, the shell chrome, and a small top/bottom safety margin so
// the catalog cannot push the shell's title/search bar outside a short view.
export const ASSET_MENU_VIEWPORT_RESERVE = 210;

export type AssetMenuDensityTier = "compact" | "default" | "expanded";
export type AssetMenuMetric = "cost" | "upkeep" | "workers" | "capacity" | "lot" | "level" | "parking";

export interface AssetMenuRowGeometry {
  rowHeight: number;
  selectorHeight: number;
  identityHeight: number;
  selectorVerticalPadding: number;
}

const rowGeometryByTier: Record<AssetMenuDensityTier, AssetMenuRowGeometry> = {
  compact: { rowHeight: 84, selectorHeight: 80, identityHeight: 72, selectorVerticalPadding: 2 },
  default: { rowHeight: 92, selectorHeight: 88, identityHeight: 72, selectorVerticalPadding: 2 },
  expanded: { rowHeight: 92, selectorHeight: 88, identityHeight: 72, selectorVerticalPadding: 2 },
};

const compactMetricLabels: Record<AssetMenuMetric, string> = {
  cost: "Cost",
  upkeep: "Upk",
  workers: "Wkr",
  capacity: "Cap",
  lot: "Lot",
  level: "Lvl",
  parking: "Park",
};

/** Map the assembly's outer width to the deterministic visual density tier. */
export function getAssetMenuDensity(outerWidth: number): AssetMenuDensityTier {
  if (outerWidth < 800) return "compact";
  if (outerWidth < 1000) return "default";
  return "expanded";
}

export function getAssetMenuRowGeometry(tier: AssetMenuDensityTier): AssetMenuRowGeometry {
  return rowGeometryByTier[tier];
}

/** Return a compact header label while keeping localized full labels available to callers. */
export function getAssetMenuMetricLabel(
  metric: AssetMenuMetric,
  tier: AssetMenuDensityTier,
  fullLabel: string,
): string {
  return tier === "compact" ? compactMetricLabels[metric] : fullLabel;
}

/** Keep compact panels dense while restoring readable metric text at normal widths. */
export function getAssetMenuMetricTextScale(tier: AssetMenuDensityTier): "compact" | "readable" {
  return tier === "compact" ? "compact" : "readable";
}

/**
 * What each metric column costs at a comfortable width: the widest content each
 * one draws plus the right gutter the numeric columns carry, sized so nothing
 * clips.
 */
export const ASSET_MENU_COLUMN_MAX: Record<AssetMenuMetric, number> = {
  cost: 100,
  // The widest figure here is a road's per-kilometre-per-month cost, in the
  // game's own template, and it does not scale with the build menu. The minimum
  // below holds the same figure for the same reason.
  upkeep: 116,
  workers: 62,
  capacity: 122,
  lot: 88,
  level: 46,
  parking: 52,
};

/**
 * What each column may be squeezed to before the name gives up any more. These
 * clip the rare widest value and fit the common one, and never fall below what
 * a two-digit figure and its gutter need.
 */
export const ASSET_MENU_COLUMN_MIN: Record<AssetMenuMetric, number> = {
  cost: 76,
  // Holds the per-kilometre-per-month figure at any width — see above.
  upkeep: 116,
  workers: 48,
  capacity: 88,
  lot: 68,
  level: 38,
  parking: 44,
};

/**
 * What the identity column is expected to keep at the narrowest build menu. A budget,
 * not a CSS min-width: in Cohtml a min-width on a flex item disables its
 * flex-grow, so this floor has to be left over by the column minima instead.
 */
export const ASSET_MENU_IDENTITY_MIN = 180;

/**
 * Everything in a table row that is not the name, in rem: the trailing reserve,
 * the rows' scrollbar, the select padding and the thumbnail with its margin.
 */
export const ASSET_MENU_TABLE_ROW_FURNITURE = sheetRem("tableRowFurniture");

/**
 * What the control pane takes out of the assembly: its own width plus the margin
 * beside it. Here because both the asset menu and the table subtract it from the
 * width binding, which measures the whole assembly and not the build menu.
 */
export const CONTROL_PANE_TOTAL = sheetRem("paneTotal");

/**
 * What the build menu spends around the table's rows: the row viewport's
 * scrollbar, the rows' own padding and the build menu's inner margins — the gap
 * between the build menu's width and a row's.
 */
export const ASSET_MENU_TABLE_CHROME = 30;

/**
 * The name column's basis: the room a row keeps for it before the metric
 * columns take theirs, and what it must keep as the build menu narrows.
 */
export const ASSET_MENU_TABLE_NAME_BASIS = 260;

/**
 * The room the metric columns really have: the assembly less the control pane,
 * the build menu's chrome, the row's furniture and the name's basis. Never negative
 * — a narrow build menu runs the arithmetic out and the columns sit at their minima.
 */
export function tableColumnRoom(outerWidth: number): number {
  const room = outerWidth
    - ASSET_MENU_CHROME_WIDTH
    - CONTROL_PANE_TOTAL
    - ASSET_MENU_TABLE_CHROME
    - ASSET_MENU_TABLE_ROW_FURNITURE
    - ASSET_MENU_TABLE_NAME_BASIS;
  return Math.max(room, 0);
}

/** The widths of the metric columns the table draws; a column it drops has none. */
export type AssetMenuColumnWidths = Partial<Record<AssetMenuMetric, number>>;

const sumWidths = (widths: AssetMenuColumnWidths): number =>
  Object.values(widths).reduce<number>((total, width) => total + (width ?? 0), 0);

/** The metric columns, in the order the table draws them. */
export const ASSET_MENU_TABLE_METRICS: readonly AssetMenuMetric[] = [
  "cost", "upkeep", "workers", "capacity", "lot", "level", "parking",
];

/** The order the table gives its columns up when the build menu is too narrow for all of them: the least asked-for first. */
export const ASSET_MENU_COLUMN_DROP_ORDER: readonly AssetMenuMetric[] = [
  "parking", "level", "lot", "workers", "capacity", "upkeep", "cost",
];

/**
 * The metric columns the table draws at this width: of those the listing has a
 * figure for, as many as fit beside the name at their comfortable widths, grown
 * by the text scale, so a figure is never clipped. A narrow build menu drops the
 * least asked-for first; the column the table is sorted by always stays, and so
 * does at least one.
 *
 * Not the column minima: at the minima a network's per-km cost ("¢3,500 /km")
 * clips in every row.
 *
 * `filled` is what C# found a figure for over every row in view, not just the
 * page (cm-fc7x): Roads fills cost and upkeep and nothing else, and five columns
 * of marks said nothing. A column nothing fills goes even when sorted by — a sort
 * carried over from another menu ties every row, and the pane's picker still
 * names it. An id the table has no column for is ignored.
 */
export function visibleTableMetrics(
  outerWidth: number,
  textScale = 1,
  sorted: AssetMenuMetric | null = null,
  filled: readonly string[] = ASSET_MENU_TABLE_METRICS
): AssetMenuMetric[] {
  const room = tableColumnRoom(Number.isFinite(outerWidth) ? outerWidth : ASSET_MENU_MIN_WIDTH);
  const textRatio = fontSizeRatio("s", textScale);
  const kept = new Set<AssetMenuMetric>(ASSET_MENU_TABLE_METRICS.filter((metric) => filled.includes(metric)));
  const needs = () => [...kept].reduce((total, metric) => total + ASSET_MENU_COLUMN_MAX[metric], 0) * textRatio;

  for (const metric of ASSET_MENU_COLUMN_DROP_ORDER) {
    if (needs() <= room || kept.size === 1) break;
    if (metric !== sorted) kept.delete(metric);
  }

  return ASSET_MENU_TABLE_METRICS.filter((metric) => kept.has(metric));
}

/**
 * The metric column widths, moving between minimum and comfortable by the ROOM
 * beside the name — every metric cell is flex: 0 0 auto and the name is the
 * only item that yields. The figures scale, so the room is read unscaled. Only
 * the columns given are sized: the ones the table draws (visibleTableMetrics).
 */
export function getAssetMenuColumnWidths(
  outerWidth: number,
  textScale = 1,
  metrics: readonly AssetMenuMetric[] = ASSET_MENU_TABLE_METRICS
): AssetMenuColumnWidths {
  const width = Number.isFinite(outerWidth) ? outerWidth : ASSET_MENU_MIN_WIDTH;
  const textRatio = fontSizeRatio("s", textScale);
  const room = tableColumnRoom(width);

  // How far along from the minimum set to the comfortable set the room
  // reaches, read in unscaled units since the figures grow with the text.
  const minTotal = metrics.reduce((total, metric) => total + ASSET_MENU_COLUMN_MIN[metric], 0);
  const span = metrics.reduce((total, metric) => total + ASSET_MENU_COLUMN_MAX[metric], 0) - minTotal;
  // A degenerate range would divide by zero; every column simply gets its
  // comfortable width, which is what a single supported set deserves.
  const share = span <= 0
    ? 1
    : Math.max(0, Math.min(1, (room / textRatio - minTotal) / span));

  const base: AssetMenuColumnWidths = {};
  for (const metric of metrics) {
    const min = ASSET_MENU_COLUMN_MIN[metric];
    const max = ASSET_MENU_COLUMN_MAX[metric];
    base[metric] = min + (max - min) * share;
  }

  // The figures grow with the text scale as far as the room allows and no
  // further: a set already at its minima cannot also grow. What does not fit
  // clips inside its cell, which beats squeezing the name away.
  const baseTotal = sumWidths(base);
  const grow = room > 0 && baseTotal > 0
    ? Math.min(textRatio, Math.max(1, room / baseTotal))
    : 1;

  const widths: AssetMenuColumnWidths = {};
  for (const metric of metrics) {
    // Whole units: a fractional width lands on a different pixel in the header
    // than in the rows, and the columns stop lining up.
    widths[metric] = Math.round((base[metric] ?? 0) * grow);
  }

  return widths;
}

/**
 * The tallest the catalog can be on this screen: its height in rem, less the
 * bottom bar, the menu's own chrome and a margin (ASSET_MENU_VIEWPORT_RESERVE),
 * inside the drag's range. Measured, because a rem is not a fixed share of the
 * screen: 1/1080 of its height with the game's interface scaling on, a pixel
 * with it off, so a 720p screen is 720 rem tall and a 960 rem menu would run
 * off its top. NaN, before the first reading, caps nothing.
 */
export function getAssetMenuCatalogMaxHeight(viewportHeightRem: number): number {
  if (!Number.isFinite(viewportHeightRem) || viewportHeightRem <= 0) return ASSET_MENU_MAX_HEIGHT;
  return Math.max(
    ASSET_MENU_MIN_HEIGHT,
    Math.min(ASSET_MENU_MAX_HEIGHT, Math.floor(viewportHeightRem - ASSET_MENU_VIEWPORT_RESERVE)),
  );
}

/** The catalog's height range: AssetMenuHeight's, generated into sharedContracts.generated.ts. */
export { ASSET_MENU_DEFAULT_HEIGHT, ASSET_MENU_MAX_HEIGHT, ASSET_MENU_MIN_HEIGHT };

/**
 * Clamp a dragged height to that range. Non-finite resolves to the default
 * rather than passing through: the value goes straight into an inline style,
 * and `height: NaNrem` leaves the catalog unsized rather than merely wrong.
 */
export function clampAssetMenuHeight(height: number, ceiling: number = ASSET_MENU_MAX_HEIGHT): number {
  if (!Number.isFinite(height)) return ASSET_MENU_DEFAULT_HEIGHT;
  // The screen's cap (getAssetMenuCatalogMaxHeight) lowers the range's top, never its floor.
  const top = Number.isFinite(ceiling) ? Math.max(ASSET_MENU_MIN_HEIGHT, Math.min(ASSET_MENU_MAX_HEIGHT, ceiling)) : ASSET_MENU_MAX_HEIGHT;
  return Math.max(ASSET_MENU_MIN_HEIGHT, Math.min(top, height));
}

/**
 * The height a drag from `startY` to `currentY` should produce. The asset menu is
 * bottom-anchored with the handle on its top edge, so dragging up makes it
 * taller — the sign flip is why this is a function and not an addition.
 *
 * `pxPerRem` is measured when the drag starts: the game scales rem with the
 * resolution, so a fixed ratio moves the edge faster or slower than the cursor
 * on every screen but one.
 */
export function draggedAssetMenuHeight(
  startHeight: number,
  startY: number,
  currentY: number,
  pxPerRem?: number
): number {
  const delta = Number.isFinite(startY) && Number.isFinite(currentY) ? startY - currentY : 0;
  const scale = pxPerRem !== undefined && Number.isFinite(pxPerRem) && pxPerRem > 0 ? pxPerRem : REM_IN_PX_AT_720P;
  return clampAssetMenuHeight(startHeight + delta / scale);
}

/**
 * Pixels per rem at 1280x720, where the UI's 1920-wide design is drawn at 2/3.
 * Only the fallback for a drag whose measurement failed.
 */
export const REM_IN_PX_AT_720P = 2 / 3;

/**
 * Whether a press starts a drag: the left button only, as the game's own drags
 * have it. A press that names no button counts as the left.
 */
export function isPrimaryPress(event: { button?: number } | null | undefined): boolean {
  return event?.button === undefined || event.button === 0;
}

/** The resize strip's height, which a drag measures rem against. */
export const ASSET_MENU_RESIZE_HANDLE_HEIGHT = sheetRem("handleHeight");

/**
 * Pixels per rem from an element of known rem length as drawn, its height or its
 * width, or undefined when the rect is not a real measurement. Measured on
 * something already laid out: Cohtml answers a rect asked for before layout with
 * zeroes.
 */
export function pxPerRemFrom(lengthPx: number | null | undefined, lengthRem: number): number | undefined {
  if (typeof lengthPx !== "number" || !Number.isFinite(lengthPx) || lengthPx <= 0 || !(lengthRem > 0)) {
    return undefined;
  }

  return lengthPx / lengthRem;
}

/** The build menu's width range and its default: AssetMenuCatalogWidth's, generated. */
export { ASSET_MENU_CATALOG_DEFAULT, ASSET_MENU_CATALOG_FILL_SNAP, ASSET_MENU_CATALOG_MIN_WIDTH };

/**
 * The stored width that fills the room with the pane hidden. Wider than any band
 * can be, so it is at the room or beyond it on every screen and at every text
 * scale, and the room is what draws. It was once the band's own width at 1920
 * wide, which left a wider screen's extra room unfilled.
 */
export const ASSET_MENU_CATALOG_FULL = 100000;

/**
 * What full was before it outgrew every band: the band's width at 1920, which
 * settings saved before 0.2.9 may hold. A drag never stored that width meaning
 * anything else, because one ending that near the room snapped to full.
 */
const LEGACY_CATALOG_FULL = 1476;

/** Vanilla's tool-side column at the game's own text size, which the row starts beside. */
export const VANILLA_TOOL_COLUMN_WIDTH = 380;

/**
 * The screen's width in rem that C#'s AssetMenuWidth was measured at: a 16:9
 * screen with the game's interface scaling on, which sizes a rem as 1/1080 of
 * the height.
 */
export const ASSET_MENU_DESIGN_VIEWPORT_WIDTH = 1920;

/**
 * The screen's width in rem: the window's width over a probe of known rem width,
 * both in the same pixels, so it holds however the engine scales its canvas.
 * NaN until both are real lengths, which Cohtml gives only after layout.
 *
 * The game does not keep a screen 1920 wide: interface scaling off sets a rem to
 * one pixel (1440p is then 2560 wide), and with it on, a screen wider than 16:9
 * is wider than 1920 too.
 */
export function viewportWidthRem(
  windowWidthPx: number | null | undefined,
  probeWidthPx: number | null | undefined,
  probeWidthRem: number,
): number {
  if (
    typeof windowWidthPx !== "number" || !Number.isFinite(windowWidthPx) || windowWidthPx <= 0 ||
    typeof probeWidthPx !== "number" || !Number.isFinite(probeWidthPx) || probeWidthPx <= 0 ||
    !(probeWidthRem > 0)
  ) {
    return Number.NaN;
  }

  return windowWidthPx * probeWidthRem / probeWidthPx;
}

/**
 * The band the row may fill: C#'s width and the chrome, less what vanilla's tool
 * column gains with the text scale, and give or take what the screen has beyond
 * or short of the 1920 that width was measured at. The column grows by half the
 * scale's increase and pushes the row right, while the social icons stay put at
 * the screen's edge; the columns either side keep their widths as the screen
 * changes, so the difference is all the band's. Never narrower than the narrowest
 * build menu and the pane: a screen too narrow for that overflows, as vanilla's
 * own columns would.
 */
export function assetMenuBandWidth(cSharpWidth: number, textScale: number, viewportWidth?: number): number {
  const scale = Number.isFinite(textScale) && textScale > 1 ? textScale : 1;
  const screen = viewportWidth !== undefined && Number.isFinite(viewportWidth) && viewportWidth > 0
    ? viewportWidth
    : ASSET_MENU_DESIGN_VIEWPORT_WIDTH;
  const band = cSharpWidth + ASSET_MENU_CHROME_WIDTH - VANILLA_TOOL_COLUMN_WIDTH * (scale - 1) / 2
    + (screen - ASSET_MENU_DESIGN_VIEWPORT_WIDTH);

  return Math.max(band, ASSET_MENU_CATALOG_MIN_WIDTH + CONTROL_PANE_TOTAL);
}

/** The width strip's width, which a width drag measures rem against. */
export const ASSET_MENU_WIDTH_HANDLE_WIDTH = sheetRem("widthHandleWidth");

/** The strip's grab area across the gap beside the pane, which a press there measures against. */
export const ASSET_MENU_WIDTH_HANDLE_REACH = sheetRem("widthHandleReach");

/**
 * The room the build menu has: the band, less the control pane while it is
 * shown. The width strip lies inside the menu, so without the pane the menu may
 * take the whole band.
 */
export function catalogRoom(bandWidth: number, paneShown: boolean): number {
  return paneShown ? bandWidth - CONTROL_PANE_TOTAL : bandWidth;
}

/**
 * The width the build menu draws at. The default is the room beside the pane,
 * shown or hidden, so the toggle changes nothing it has room for. Any other width
 * is held at the minimum or above and at the room or below: a width wider than
 * the room beside the pane draws narrower while the pane is shown and comes back
 * when it goes.
 */
export function resolveCatalogWidth(
  chosen: number,
  bandWidth: number,
  paneShown: boolean
): number {
  const room = catalogRoom(bandWidth, paneShown);
  if (chosen === LEGACY_CATALOG_FULL) return room;
  if (!Number.isFinite(chosen) || chosen <= ASSET_MENU_CATALOG_DEFAULT) {
    return Math.min(room, catalogRoom(bandWidth, true));
  }
  return Math.min(room, Math.max(ASSET_MENU_CATALOG_MIN_WIDTH, chosen));
}

/** What filling the room in view stores: the default beside the pane, full without it. */
export function filledCatalogWidth(paneShown: boolean): number {
  return paneShown ? ASSET_MENU_CATALOG_DEFAULT : ASSET_MENU_CATALOG_FULL;
}

/**
 * The width a drag from `startX` to `currentX` asks for. The strip is on the right
 * edge, so moving right widens. Clamped here rather than resolved, because a drag
 * far to the left would otherwise reach zero, which reads as fill.
 */
export function draggedCatalogWidth(
  startWidth: number,
  startX: number,
  currentX: number,
  bandWidth: number,
  paneShown: boolean,
  pxPerRem?: number
): number {
  const delta = Number.isFinite(startX) && Number.isFinite(currentX) ? currentX - startX : 0;
  const scale = pxPerRem !== undefined && Number.isFinite(pxPerRem) && pxPerRem > 0 ? pxPerRem : REM_IN_PX_AT_720P;
  const raw = startWidth + delta / scale;
  if (!Number.isFinite(raw)) return startWidth;
  return Math.min(catalogRoom(bandWidth, paneShown), Math.max(ASSET_MENU_CATALOG_MIN_WIDTH, raw));
}

/** What a drag that ended at `width` stores: the room filled when it ended against the room, else the width. */
export function releasedCatalogWidth(width: number, bandWidth: number, paneShown: boolean): number {
  return width >= catalogRoom(bandWidth, paneShown) - ASSET_MENU_CATALOG_FILL_SNAP ? filledCatalogWidth(paneShown) : width;
}

/**
 * The row's width: the build menu, and the pane beside it while shown. Sized to
 * what it holds, so no empty stretch of the row is left to take the mouse.
 */
export function assetMenuRowWidth(menuWidth: number, paneShown: boolean): number {
  return paneShown ? menuWidth + CONTROL_PANE_TOTAL : menuWidth;
}

/**
 * The width the catalog's table arithmetic takes. Its functions were tuned
 * against the whole row with the pane in it, and they subtract the pane
 * themselves, so they get the build menu plus the pane, whether or not the pane
 * is shown.
 */
export function catalogLayoutWidth(menuWidth: number): number {
  return menuWidth + CONTROL_PANE_TOTAL;
}
