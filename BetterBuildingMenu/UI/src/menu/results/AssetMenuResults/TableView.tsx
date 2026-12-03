import { Button, Scrollable } from "cs2/ui";
import { useLocalization } from "cs2/l10n";
import classNames from "classnames";
import { useMemo, type CSSProperties, type ReactNode } from "react";
import { useValue } from "bindings/panelValue";
import type { BuildingCatalogEntry } from "domain/catalog/buildingCatalog";
import type { SortColumn } from "domain/catalog/buildingCatalogContracts";
import { getAssetMenuMetricLabel } from "domain/layout/assetMenuLayout";
import type { AssetMenuDensityTier, AssetMenuMetric } from "domain/layout/assetMenuLayout";
import {
  ASSET_MENU_COLUMN_SORT,
  getAssetMenuColumnSortIndicator,
} from "domain/presentation/assetMenuSortPresentation";
import { flattenGroupedRows, takeRows } from "domain/catalog/buildingGroups";
import { isArmedEntry } from "domain/presentation/buildingEntryView";
import { resolveVanillaLabel, vanillaCategoryNameKeys } from "domain/presentation/vanillaServiceLabels";
import { useHoverCardContext } from "menu/results/BuildingHoverCard/BuildingHoverCard";
import { useLabel } from "ui/useLabel";
import { ActivePrefabId$ } from "bindings/bindings";
import { TableRow, type TableRowLabels } from "./TableRow";
import styles from "./assetMenuResults.module.scss";
import { useNewUnlocks } from "bindings/unlockMarks";

const metricColumns: Array<{
  key: AssetMenuMetric;
  localizationKey: string;
  fallback: string;
  className: string;
}> = [
  { key: "cost", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Cost]", fallback: "Cost", className: "metricCost" },
  { key: "upkeep", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Upkeep]", fallback: "Upkeep", className: "metricUpkeep" },
  { key: "workers", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Workers]", fallback: "Workers", className: "metricWorkers" },
  { key: "capacity", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Capacity]", fallback: "Capacity", className: "metricCapacity" },
  { key: "lot", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Lot]", fallback: "Lot", className: "metricLot" },
  { key: "level", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Level]", fallback: "Level", className: "metricLevel" },
  { key: "parking", localizationKey: "Tooltip.LABEL[BetterBuildingMenu.Parking]", fallback: "Parking", className: "metricParking" },
];

export interface TableViewProps {
  /** The whole page: the group headings and their counts are built from it. */
  items: BuildingCatalogEntry[];
  /** How many of its rows to draw; see useCatalogWindow. All of them when absent. */
  drawCount?: number;
  /** What to draw when there are no rows: the indexing notice, the scope notice, or the empty message. */
  emptyState: ReactNode;
  density: AssetMenuDensityTier;
  /** The metric columns to draw, in order: a narrow build menu drops some (visibleTableMetrics). */
  metrics: readonly AssetMenuMetric[];
  /** The width of one metric column; the header and every row read the same numbers. */
  columnStyle(metric: AssetMenuMetric): CSSProperties;
  nameBudget: number;
  sortColumn: SortColumn;
  descending: boolean;
  onSort(column: SortColumn): void;
  expandedId: number | null;
  onToggleExpanded(id: number): void;
  onPlace(entry: BuildingCatalogEntry): void;
  /** The end of the feed, rendered as the last child inside the scroll. */
  footer: ReactNode;
}

/**
 * Table view: a fixed column header over a scrolling list of group headings and
 * rows. The one view that cannot use GroupedResults — a scrolling section per
 * group breaks the shared column geometry — so flattenGroupedRows interleaves.
 */
/** The page's lines, headings built from all of it, cut after the rows drawn. */
function drawnLines(items: BuildingCatalogEntry[], drawCount: number | undefined) {
  const lines = flattenGroupedRows(items, (entry) => String(entry.id));
  return drawCount === undefined ? lines : takeRows(lines, drawCount);
}

export const TableView = ({
  items,
  drawCount,
  emptyState,
  density,
  metrics,
  columnStyle,
  nameBudget,
  sortColumn,
  descending,
  onSort,
  expandedId,
  onToggleExpanded,
  onPlace,
  footer,
}: TableViewProps) => {
  const { translate } = useLocalization();
  const label = useLabel();
  // Read once for every row, which is what the hook asks of its caller. Its
  // separators are the player's own marks, so our columns agree with the
  // numbers the game is drawing elsewhere on the same screen.
  const hoverCard = useHoverCardContext();
  // Read once for every row too, as the grid does for its tiles.
  const activePrefabId = useValue(ActivePrefabId$);
  const newUnlocks = useNewUnlocks();
  // Memoised so the rows' props hold still between renders.
  const labels: TableRowLabels = useMemo(() => ({
    place: label("Tooltip.LABEL[BetterBuildingMenu.Place]", "Place"),
    inspect: label("Tooltip.LABEL[BetterBuildingMenu.Inspect]", "Details"),
  }), [label]);

  return (
    <>
      {/* The rows scroll and this header does not, so the scrollbar would
          leave every value sitting left of its heading. The gutter is reserved
          unconditionally, because a few rem of padding cannot desync while a
          has-more test standing in for a will-this-overflow test can. */}
      <div className={styles.columnHeader} data-rows-scrollable="true">
        {/* "Name", not "Building": the sort control offers a field called
            Name and sorting by it reorders THIS column, and the column holds
            roads, props and zones, none of which are buildings. */}
        <span className={styles.identityHeader}>{label("Tooltip.LABEL[BetterBuildingMenu.Name]", "Name")}</span>
        {metricColumns.filter((column) => metrics.includes(column.key)).map((column) => {
          const fullLabel = label(column.localizationKey, column.fallback);
          const indicator = getAssetMenuColumnSortIndicator(column.key, { column: sortColumn, descending });
          const sortTarget = ASSET_MENU_COLUMN_SORT[column.key];
          const headerTitle = indicator === ""
            ? `${fullLabel} — ${label("Tooltip.LABEL[BetterBuildingMenu.SortByColumn]", "sort by this column")}`
            : `${fullLabel} — ${label("Tooltip.LABEL[BetterBuildingMenu.ReverseSort]", "reverse this sort")}`;

          return (
            <Button
              key={column.key}
              className={classNames(styles.metricHeader, styles[column.className], indicator !== "" && styles.metricHeaderSorted)}
              style={columnStyle(column.key)}
              data-metric={column.key}
              variant="icon"
              onSelect={() => onSort(sortTarget)}
              title={headerTitle}
              aria-label={headerTitle}
              data-sort-indicator={indicator}
            >
              {getAssetMenuMetricLabel(column.key, density, fullLabel)}
              {indicator !== "" && <span className={styles.metricHeaderIndicator} aria-hidden="true">{indicator}</span>}
            </Button>
          );
        })}
      </div>

      {/* No data-* marker on this one: cs2/ui's Scrollable drops props it does
          not know, so it would never reach the DOM. The scroll container is
          found by walking up from a row instead — see catalogDom.ts. */}
      <Scrollable
        className={styles.rows}
        vertical
        trackVisibility="scrollable"
      >
        {items.length === 0 && emptyState}
        {drawnLines(items, drawCount).map((line) => {
          if (line.kind === "heading") {
            return (
              <div
                key={line.key}
                className={styles.tableGroupHeading}
                data-group-depth={line.depth}
              >
                <span className={styles.tableGroupLabel}>
                  {line.labelId === undefined
                    ? line.label
                    : resolveVanillaLabel(
                      vanillaCategoryNameKeys(line.labelId),
                      (key) => translate(key, null),
                      line.label
                    )}
                </span>
                <span className={styles.tableGroupCount}>{line.count}</span>
              </div>
            );
          }

          return (
            <TableRow
              key={line.entry.id}
              entry={line.entry}
              expanded={expandedId === line.entry.id}
              armed={isArmedEntry(line.entry, activePrefabId)}
              isNew={newUnlocks.has(line.entry.id)}
              nameBudget={nameBudget}
              labels={labels}
              hoverCard={hoverCard}
              metrics={metrics}
              columnStyle={columnStyle}
              onPlace={onPlace}
              onToggleExpanded={onToggleExpanded}
            />
          );
        })}
        {footer}
      </Scrollable>
    </>
  );
};
