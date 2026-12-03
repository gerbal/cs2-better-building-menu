import { Button } from "cs2/ui";
import classNames from "classnames";
import { memo, type CSSProperties } from "react";
import { BuildingCatalogEntry, formatBuildingCatalogLabels } from "domain/catalog/buildingCatalog";
import { ASSET_MENU_TABLE_METRICS, type AssetMenuMetric } from "domain/layout/assetMenuLayout";
import {
  formatBuildingLevel,
  formatBuildingMetric,
  METRIC_NOT_APPLICABLE,
  formatCapacity,
  formatLotDimensions,
  hasFootprint, METRIC_NO_DATA,
} from "domain/presentation/assetMenuMetricFormat";
import { shortenTileLabel } from "domain/layout/tileLabel";
import { canPlace } from "domain/presentation/buildingLockState";
import { entryLabel, entryStateAttributes, entryStateWordOf } from "domain/presentation/buildingEntryView";
import { BuildingHoverCard, type HoverCardContext } from "menu/results/BuildingHoverCard/BuildingHoverCard";
import { entryThumbnail, uniqueBadge, unlockMark, type UniqueBadgeClasses } from "menu/results/entryArtwork";
import { BuildingResultDetails } from "./BuildingResultDetails";
import styles from "./assetMenuResults.module.scss";

const UNIQUE_BADGE: UniqueBadgeClasses = { badge: styles.uniqueAsset, unique: styles.uniqueMark, alreadyBuilt: styles.alreadyBuilt };

/** The translated words a row needs; translated once by the view, not per row. */
export interface TableRowLabels {
  place: string;
  inspect: string;
}

export interface TableRowProps {
  entry: BuildingCatalogEntry;
  expanded: boolean;
  /** Whether the row is lit as the armed building; see isArmedEntry. */
  armed: boolean;
  /** Just unlocked: drawn with the game's "new" pip; see UnlockMarks. */
  isNew?: boolean;
  /** Characters the name cell can show before the middle is elided. */
  nameBudget: number;
  labels: TableRowLabels;
  /** What the hover card reads, the same card every view shows; read once by the table. Its separators and state words are the row's too. */
  hoverCard: HoverCardContext;
  /** The metric columns to draw, the header's own: a narrow build menu drops some. All seven when absent. */
  metrics?: readonly AssetMenuMetric[];
  /** The width of one metric column, shared with the header so they line up. */
  columnStyle(metric: AssetMenuMetric): CSSProperties;
  onPlace(entry: BuildingCatalogEntry): void;
  onToggleExpanded(id: number): void;
}

/**
 * One row of the table: the hover-carded Place control holding the identity
 * cell and the metric cells the table draws, the details chevron, and the details
 * themselves when expanded. Memoised: a keystroke re-renders the table, and a
 * row whose props hold still need not follow it.
 */
export const TableRow = memo(function TableRow({
  entry,
  expanded,
  armed,
  isNew = false,
  nameBudget,
  labels,
  hoverCard,
  metrics = ASSET_MENU_TABLE_METRICS,
  columnStyle,
  onPlace,
  onToggleExpanded,
}: TableRowProps) {
  const shows = (metric: AssetMenuMetric) => metrics.includes(metric);
  const { separators } = hoverCard;
  const rawCategoryIdentity = entry.subCategory
    ? `${entry.category} · ${entry.subCategory}`
    : entry.category;
  const name = entryLabel(entry);
  const rowPlaceLabel = `${labels.place}: ${name}`;
  const rowInspectLabel = `${labels.inspect}: ${name}`;
  const stateWord = entryStateWordOf(entry, hoverCard.labels);

  return (
    <div
      className={styles.row}
      // How the scroll anchor finds this row again after the asset menu is rebuilt.
      // An id rather than a position: the window can come back a different
      // length, and an expanded row is height: auto.
      data-catalog-entry={entry.id}
      data-expanded={expanded ? "true" : undefined}
      // Same markers as the grid and the list: the ground says unplaceable,
      // the reason is said in the Place button below.
      {...entryStateAttributes(entry)}
    >
      {/* Wrapping .rowSelect rather than the row: the row also holds the
          details control, which is not this building's description. cs2/ui's
          Tooltip clones its child instead of wrapping it in an element, so
          the flex row is unaffected. No title= alongside it — that would put
          two tooltips on one control. */}
      <BuildingHoverCard entry={entry} context={hoverCard}>
        <Button
          // The Place control is what lights, as the grid's tile is: the
          // details chevron beside it is not this building's.
          className={classNames(styles.rowSelect, armed && styles.rowSelectArmed)}
          variant="icon"
          // The row places, as a click in every other view does. NOT disabled
          // when the entry cannot be: onPlace refuses, and disabling takes the
          // hover card with it — where a locked building says what it awaits.
          onSelect={() => onPlace(entry)}
          aria-label={stateWord ? `${rowPlaceLabel} — ${stateWord}` : rowPlaceLabel}
          data-refused={canPlace(entry) ? undefined : "true"}
          data-expanded={expanded ? "true" : undefined}
          aria-current={armed ? "true" : undefined}
        >
          <div className={styles.identityCell}>
            {/* The badge sits ON the picture here too, at the same ratio the
                grid and the rows use. */}
            <div className={styles.thumbnail}>
              {/* Named, so the silhouette filter can reach the building
                  without also reaching the badge on top of it. */}
              {entryThumbnail(entry, styles.picture)}
              {uniqueBadge(entry, UNIQUE_BADGE)}
              {unlockMark(isNew, styles.newMark)}
            </div>
            <div className={styles.identity}>
              <div className={styles.nameLine}>
                {/* Elide the MIDDLE, not the tail, which is what tells one
                    name from its neighbours; and not the tiles' prefix strip,
                    because this table is flat and multi-theme, so dropping the
                    theme token collides two names. title has the full name. */}
                <div className={styles.name} title={name}>
                  {shortenTileLabel(name, nameBudget)}
                </div>
                {/* The row's own verb, which is Place — or the reason it will
                    not, so a locked row says so where the eye already is
                    rather than only in a tooltip. */}
                <span className={styles.placeHint} aria-hidden="true">
                  {stateWord ?? labels.place}
                </span>
              </div>
              <div className={styles.category} title={rawCategoryIdentity}>
                {formatBuildingCatalogLabels(entry)}
              </div>
            </div>
          </div>
          {shows("cost") && (
            <div className={classNames(styles.metric, styles.metricCost)} style={columnStyle("cost")} data-metric="cost" title={`Cost ${formatBuildingMetric(entry.constructionCost, "cost", separators, entry.costIsPerDistance)}`}>
              {formatBuildingMetric(entry.constructionCost, "cost", separators, entry.costIsPerDistance)}
            </div>
          )}
          {shows("upkeep") && (
            <div className={classNames(styles.metric, styles.metricUpkeep)} style={columnStyle("upkeep")} data-metric="upkeep" title={`Upkeep ${formatBuildingMetric(entry.upkeep, "upkeep", separators, entry.costIsPerDistance)}`}>
              {formatBuildingMetric(entry.upkeep, "upkeep", separators, entry.costIsPerDistance)}
            </div>
          )}
          {shows("workers") && (
            <div className={classNames(styles.metric, styles.metricWorkers)} style={columnStyle("workers")} data-metric="workers" title={`Workers ${formatBuildingMetric(entry.workers, "workers", separators)}`}>
              {formatBuildingMetric(entry.workers, "workers", separators)}
            </div>
          )}
          {shows("capacity") && (
            <div className={classNames(styles.metric, styles.metricCapacity)} style={columnStyle("capacity")} data-metric="capacity" title={`Capacity ${formatCapacity(entry.capacity, entry.category, entry.subCategory, entry.buildingType, separators)}`}>
              {formatCapacity(entry.capacity, entry.category, entry.subCategory, entry.buildingType, separators)}
            </div>
          )}
          {shows("lot") && (
            <div className={classNames(styles.metric, styles.metricLot)} style={columnStyle("lot")} data-metric="lot" title="Lot dimensions">
              {/* A road's lot is 0x0 and a zone has none: a measurement of
                  something that does not exist, so no data rather than "0 × 0"
                  — the rule the tile and the hover card already follow. */}
              {hasFootprint(entry.lotWidth, entry.lotDepth) ? formatLotDimensions(entry.lotWidth, entry.lotDepth) : METRIC_NO_DATA}
            </div>
          )}
          {shows("level") && (
            <div
              className={classNames(styles.metric, styles.metricLevel)}
              style={columnStyle("level")} data-metric="level"
              title={entry.buildingLevel >= 1 ? "Building level" : "No building level"}
            >
              {/* Not the raw number: a service building has no level, and a 0
                  beside a Workers dash meaning "not known" reads as one we
                  failed to read. */}
              {formatBuildingLevel(entry.buildingLevel)}
            </div>
          )}
          {shows("parking") && (
            <div
              className={classNames(styles.parking, styles.metricParking, entry.hasParking && styles.parkingActive)}
              style={columnStyle("parking")} data-metric="parking"
              title={entry.hasParking ? `${entry.parkingSlots} parking bays (approximate)` : "No parking"}
            >
              {/* The count, not a glyph: between two car parks "does it park
                  cars" is yes either way. Not the no-data dash for zero, since
                  no parking is a fact rather than a gap. */}
              {entry.hasParking ? entry.parkingSlots : METRIC_NOT_APPLICABLE}
            </div>
          )}
        </Button>
      </BuildingHoverCard>
      {/* Expanding is its own control, so the row keeps one verb — Place —
          and the chevron says "there is more inside this". */}
      <Button
        className={classNames(styles.rowDetailsButton, expanded && styles.rowDetailsButtonOpen)}
        variant="icon"
        onSelect={() => onToggleExpanded(entry.id)}
        aria-label={rowInspectLabel}
        title={rowInspectLabel}
        data-expanded={expanded ? "true" : undefined}
      >
        {/* The game's own stroke arrow, masked so it takes the button's
            colour. Not the U+2304/U+2303 arrowheads: Noto Sans, the game's UI
            face, does not carry them and draws a missing-glyph box. */}
        <img
          className={styles.rowDetailsGlyph}
          style={{ maskImage: expanded ? "url(Media/Glyphs/StrokeArrowUp.svg)" : "url(Media/Glyphs/StrokeArrowDown.svg)" }}
          alt=""
          aria-hidden="true"
        />
      </Button>
      {expanded && (
        <BuildingResultDetails entry={entry} />
      )}
    </div>
  );
});
