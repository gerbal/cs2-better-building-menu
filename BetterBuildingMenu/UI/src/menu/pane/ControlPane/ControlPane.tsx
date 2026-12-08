import { trigger } from "cs2/api";
import { useValue, useValueOf } from "bindings/panelValue";
import { Button } from "cs2/ui";
import classNames from "classnames";
import type { SortColumn } from "domain/catalog/buildingCatalogContracts";
import { getAssetMenuSortPresentation } from "domain/presentation/assetMenuSortPresentation";
import {
  groupDimensionsFor,
  groupDimensionLabel,
  thenByOptionsFor,
  type GroupDimensionId,
} from "domain/catalog/buildingGroups";
import { ChipRow } from "menu/pane/ChipRow/ChipRow";
import { FilterRail } from "menu/pane/FilterRail/FilterRail";
import { MetricFilters } from "menu/results/AssetMenuResults/MetricFilters";
import { buildFilterChips, removableChipCount } from "domain/filters/filterChips";
import {
  SET_MODS_SELECTED_TRIGGER,
  SET_SELECTED_ASSET_PACKS_TRIGGER,
  SET_VANILLA_SELECTED_TRIGGER,
  TOOLBAR_TRIGGER_GROUP,
  clearAssetMenuFiltersCommand,
  guardToolbarContentToggleCommand,
  resetAssetMenuCommand,
  setAssetMenuViewModeCommand,
  setBuildingCatalogGroupByCommand,
  setBuildingCatalogThenByCommand,
  settleToolbarContentToggleCommand,
  toggleAssetMenuFacetCommand,
  type Command,
} from "domain/commands";
import {
  CLEARED_CONTENT,
  CONTENT_FACET_ID,
  contentAfterToggle,
  contentGroupNarrows,
  contentOptionKind,
  isContentFacetCommand,
} from "domain/filters/assetPackSelection";
import { contentForNextWrite, contentKey, contentWriteInFlight, noteRenderedContent, rememberContentWrite } from "domain/filters/contentWrites";
import { countActiveMetricRanges, metricRangesFromState } from "domain/filters/buildingCatalogRanges";
import { DEFAULT_VIEW_MODE, ViewModeBar } from "menu/results/GroupedResults/ViewModeBar";
import type { CatalogViewMode } from "menu/results/GroupedResults/GroupedResults";
import { setAssetMenuView } from "domain/menu/assetMenuViewStore";
import { useNumberSeparators } from "bindings/gameSettings";
import { useFittedText } from "ui/useFittedText";
import { useLabel } from "ui/useLabel";
import { useViewShape } from "menu/viewShape";
import { memo, useEffect, useState } from "react";
import {
  BuildingCatalog$,
  BuildingCatalogMetricRanges$,
  BuildingCatalogSortColumn$,
  BuildingCatalogSortDescending$,
  AssetMenuFacets$,
  AssetMenuGroupDimensions$,
  BuildingCatalogThenBy$,
  CurrentSearch$,
  SelectedAssetPacks$,
  ModsSelected$,
  VanillaSelected$,
  send,
  sendSort,
  type BuildingCatalogBindingPage,
} from "bindings/bindings";
import styles from "./controlPane.module.scss";

/**
 * The asset menu control plane: a column to the right of the build menu,
 * mirroring vanilla's tool-options column, holding everything that acts on the
 * catalog — what narrows it, how it is grouped and ordered, what shape it draws.
 */
const NO_COLUMNS: string[] = [];
const reorderableOf = (page: BuildingCatalogBindingPage | null | undefined): string[] =>
  page?.reorderableSortColumns ?? NO_COLUMNS;

export const ControlPane = memo(function ControlPane() {
  const label = useLabel();
  const sortColumn = useValue(BuildingCatalogSortColumn$) ?? "Name";
  const descending = useValue(BuildingCatalogSortDescending$) ?? false;
  // The dimension ids that can act on the current menu. C# judges it over the
  // whole menu set; an empty list means it has not said yet.
  const offeredDimensions = useValue(AssetMenuGroupDimensions$) ?? [];
  // What C# grouped this menu's second level by: its pick here, or the menu's default.
  const thenBy = (useValue(BuildingCatalogThenBy$) || "none") as GroupDimensionId;
  // The fields that can actually reorder these results. The picker drops the
  // rest rather than offering a control that cannot act.
  // The page is read for this field alone, so a page that changes nothing else
  // (a scroll, a search) does not redraw the pane. See BuildingCatalogPage.
  const reorderableSortColumns = useValueOf(BuildingCatalog$, reorderableOf);
  const currentSearch = useValue(CurrentSearch$);
  const facets = useValue(AssetMenuFacets$);
  const metricRanges = useValue(BuildingCatalogMetricRanges$);
  const separators = useNumberSeparators();
  const renderedContent = {
    packs: useValue(SelectedAssetPacks$) ?? [],
    vanillaSelected: useValue(VanillaSelected$) ?? false,
    modsSelected: useValue(ModsSelected$) ?? false,
  };
  // Each state the bindings render settles the rail's writes it shows, as it arrives: read
  // only at the next click, a write shown and then undone by the game's own row would look
  // unsent. See domain/filters/contentWrites.
  const renderedContentKey = contentKey(renderedContent);
  useEffect(() => {
    noteRenderedContent(renderedContent);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the key is the state
  }, [renderedContentKey]);

  const [groupPickerOpen, setGroupPickerOpen] = useState(false);
  const [thenByPickerOpen, setThenByPickerOpen] = useState(false);
  const [sortPickerOpen, setSortPickerOpen] = useState(false);

  const { viewMode: viewModeChoice, groupBy } = useViewShape();
  // The store first, so the pick redraws now; then C#, which keeps it for the
  // next session. Only from a click: an effect that sent on a binding change
  // would answer C#'s own echo.
  const pickViewMode = (next: CatalogViewMode): void => {
    setAssetMenuView({ viewMode: next });
    send(setAssetMenuViewModeCommand(next));
  };
  const sortPresentation = getAssetMenuSortPresentation(
    { column: sortColumn, descending },
    reorderableSortColumns
  );
  const dimensionLabel = (id: GroupDimensionId): string =>
    label(`Tooltip.LABEL[BetterBuildingMenu.GroupBy_${id}]`, groupDimensionLabel(id));
  const groupByLabel = dimensionLabel(groupBy);

  const fire = send;

  // Content is ONE axis over four pieces of state, so a click has to find its
  // way back to whichever owns it — three are the game's, and routing there keeps
  // the vanilla row and the rail agreeing. See domain/filters/assetPackSelection.
  const toggleFacetOption = (groupId: string, optionId: string) => {
    if (groupId !== CONTENT_FACET_ID) {
      fire(toggleAssetMenuFacetCommand(groupId, optionId));
      return;
    }

    const kind = contentOptionKind(optionId);
    if (kind === "dlc") {
      fire(toggleAssetMenuFacetCommand(groupId, optionId));
      return;
    }

    // The game's trigger re-arms an asset, so it goes between our guard and our settle, in
    // this one handler so the game's next frame sees the outcome. Built on a write the
    // bindings have not shown yet, if any, or a second quick click undoes the first.
    const after = contentAfterToggle(kind, optionId, contentForNextWrite(renderedContent));
    fire(guardToolbarContentToggleCommand(after));

    switch (kind) {
      case "pack":
        trigger(TOOLBAR_TRIGGER_GROUP, SET_SELECTED_ASSET_PACKS_TRIGGER, after.packs);
        break;
      case "vanilla":
        trigger(TOOLBAR_TRIGGER_GROUP, SET_VANILLA_SELECTED_TRIGGER, after.vanillaSelected);
        break;
      case "mods":
        trigger(TOOLBAR_TRIGGER_GROUP, SET_MODS_SELECTED_TRIGGER, after.modsSelected);
        break;
    }

    fire(settleToolbarContentToggleCommand());
    rememberContentWrite(renderedContent, after);
  };

  // A chip is the same toggle wearing a different hat, so it takes the same
  // route: sending a pack removal through `fire` would address a field we do
  // not own, leaving the chip un-removable.
  const removeChip = (command: Command) => {
    if (isContentFacetCommand(command)) {
      toggleFacetOption(CONTENT_FACET_ID, command.args[1]);
      return;
    }

    fire(command);
  };

  // Whatever of the game's Content state is showing as chips, for Clear filters and
  // Reset menu alike. The guard first, as for any Content toggle: unticking the last
  // pick with nothing armed makes the game arm the category's first asset.
  const clearContent = () => {
    // The facets that say a write narrows arrive with the bindings that show it, so a
    // rail write still in flight counts too.
    if (!contentGroupNarrows(facets) && !contentWriteInFlight(renderedContent)) {
      return;
    }

    const current = contentForNextWrite(renderedContent);
    if (current.packs.length === 0 && !current.vanillaSelected && !current.modsSelected) {
      return;
    }

    fire(guardToolbarContentToggleCommand(CLEARED_CONTENT));
    if (current.packs.length > 0) {
      trigger(TOOLBAR_TRIGGER_GROUP, SET_SELECTED_ASSET_PACKS_TRIGGER, []);
    }
    if (current.vanillaSelected) {
      trigger(TOOLBAR_TRIGGER_GROUP, SET_VANILLA_SELECTED_TRIGGER, false);
    }
    if (current.modsSelected) {
      trigger(TOOLBAR_TRIGGER_GROUP, SET_MODS_SELECTED_TRIGGER, false);
    }
    fire(settleToolbarContentToggleCommand());
    rememberContentWrite(renderedContent, CLEARED_CONTENT);
  };

  // Our facets, then the game's Content state showing as chips.
  const clearFilters = () => {
    fire(clearAssetMenuFiltersCommand());
    clearContent();
  };

  const chips = buildFilterChips({
    facets,
    metricRanges,
    separators,
  });

  const clearLabel = label("Tooltip.LABEL[BetterBuildingMenu.ClearFilters]", "Clear filters");

  const setSort = (column: SortColumn) => sendSort({ column: sortColumn, descending }, column);

  return (
    <div className={styles.pane}>
      {/* Identity first — which menu, which category — above the controls that
          act on it. Here it costs the asset menu no row and is on screen at every
          height the asset menu rests at. */}
      <div className={styles.scope}>
        <ChipRow />
      </div>
      {/* No standing result count here: each grouping heading carries its own,
          and the load-more row says when there is more. */}

      {/* Only while a search is active. The search field is in the asset menu and
          this is the far side of the screen, so naming the query here is the
          one caption that does not restate something already in view. */}
      {currentSearch?.trim() && (
        <div className={styles.searchContext} title={currentSearch}>
          {label("Tooltip.LABEL[BetterBuildingMenu.AssetMenuSearchResults]", "Results for {0}")
            .replace("{0}", currentSearch)}
        </div>
      )}

      {/* The narrowing controls sit beside the results they narrow, not in the
          game's options bank at the screen edge. Vanilla's own Theme stays
          there, being the game's control, so filters do sit on both sides. */}
      <div className={styles.row}>
        <span className={styles.rowLabel}>
          {label("Tooltip.LABEL[BetterBuildingMenu.Filters]", "Filters")}
        </span>
        <div className={styles.rowValue}>
          <FilterRail
            facets={facets}
            metricsActive={countActiveMetricRanges(metricRangesFromState(metricRanges))}
            onToggleOption={toggleFacetOption}
            renderMetrics={() => <MetricFilters />}
          />
        </div>
      </div>

      {/* The record of what the filters did, beside them: apart, each half
          explains the other from across the screen. */}
      {chips.length > 0 && (
        <div className={classNames(styles.row, styles.rowChips)}>
          <span className={styles.rowLabel}>
            {label("Tooltip.LABEL[BetterBuildingMenu.ActiveFilters]", "Active")}
          </span>
          <div className={styles.rowValue}>
            {chips.map((chip) => (
              <div className={styles.chip} key={chip.id}>
                <span className={styles.chipText}>{chip.label}</span>
                <Button
                  className={styles.chipRemove}
                  variant="icon"
                  onSelect={() => chip.remove && removeChip(chip.remove)}
                  aria-label={`${label("Tooltip.LABEL[BetterBuildingMenu.Remove]", "Remove")} ${chip.label}`}
                >
                  ×
                </Button>
              </div>
            ))}
            {removableChipCount(chips) > 1 && (
              <Button
                className={styles.clearAll}
                variant="icon"
                onSelect={clearFilters}
                aria-label={clearLabel}
                title={clearLabel}
              >
                {clearLabel}
              </Button>
            )}
          </div>
        </div>
      )}

      {/* The two controls that reorder rows, in the order they apply: the
          grouping key first, then the sort within each group. */}
      {(
        <>
          <div className={styles.row}>
            <span className={styles.rowLabel}>
              {label("Tooltip.LABEL[BetterBuildingMenu.GroupBy]", "Group by")}
            </span>
            {/* The first grouping, then the level beneath its groups. The second stays
                on screen under None, disabled, so the row keeps its shape. */}
            <div className={styles.rowValue}>
              <Picker
                className={styles.groupPicker}
                summary={groupByLabel}
                open={groupPickerOpen}
                onToggle={() => setGroupPickerOpen((open) => !open)}
                options={groupDimensionsFor(offeredDimensions).map((dimension) => ({
                  key: dimension.id,
                  label: dimensionLabel(dimension.id),
                  selected: dimension.id === groupBy,
                  onSelect: () => {
                    send(setBuildingCatalogGroupByCommand(dimension.id));
                    setGroupPickerOpen(false);
                  },
                }))}
              />
              <Picker
                className={classNames(styles.groupPicker, styles.thenBy)}
                summary={dimensionLabel(thenBy)}
                open={thenByPickerOpen && groupBy !== "none"}
                disabled={groupBy === "none"}
                onToggle={() => setThenByPickerOpen((open) => !open)}
                options={thenByOptionsFor(offeredDimensions, groupBy).map((id) => ({
                  key: id,
                  label: dimensionLabel(id),
                  selected: id === thenBy,
                  onSelect: () => {
                    send(setBuildingCatalogThenByCommand(id));
                    setThenByPickerOpen(false);
                  },
                }))}
              />
            </div>
          </div>

          <div className={styles.row}>
            <span className={styles.rowLabel}>
              {label("Tooltip.LABEL[BetterBuildingMenu.SortBy]", "Sort by")}
            </span>
            <div className={styles.rowValue}>
              <div className={styles.picker}>
                <Button
                  className={styles.pickerSummary}
                  variant="icon"
                  onSelect={() => setSortPickerOpen((open) => !open)}
                  aria-expanded={sortPickerOpen}
                  title={sortPresentation.compact.label}
                >
                  <span className={styles.pickerLabel}>{sortPresentation.compact.label}</span>
                  <span className={styles.caret} aria-hidden="true">▼</span>
                </Button>
                {sortPickerOpen && (
                  <div className={styles.pickerOptions}>
                    {sortPresentation.expanded.map((option) => (
                      <Button
                        key={option.key}
                        className={classNames(
                          styles.pickerOption,
                          option.selected && styles.pickerOptionSelected
                        )}
                        variant="icon"
                        onSelect={() => {
                          setSort(option.key);
                          setSortPickerOpen(false);
                        }}
                        aria-label={option.label}
                      >
                        <span>{option.label}</span>
                      </Button>
                    ))}
                  </div>
                )}
              </div>
              {/* Its own button, deliberately: inside the summary above, a
                  click on it bubbles and opens the picker instead of
                  reversing the order. */}
              <Button
                className={styles.direction}
                variant="icon"
                onSelect={() => setSort(sortColumn)}
                aria-label={label("Tooltip.LABEL[BetterBuildingMenu.ReverseSortButton]", "Reverse sort")}
                title={label("Tooltip.LABEL[BetterBuildingMenu.ReverseSortButton]", "Reverse sort")}
              >
                <span aria-hidden="true">{sortPresentation.compact.indicator}</span>
              </Button>
            </div>
          </div>
        </>
      )}

      {/* The only View control in the mod, so the concept has one home
          whichever menu is open rather than a copy inside each content area. */}
      <div className={styles.row}>
        <span className={styles.rowLabel}>
          {label("Tooltip.LABEL[BetterBuildingMenu.ViewMode]", "View")}
        </span>
        <div className={styles.rowValue}>
          <ViewModeBar value={viewModeChoice} onChange={pickViewMode} />
        </div>
      </div>

      {/* Back to how the menu opens, in one gesture. It clears the backend's query
          state and the view mode, in the UI's store and in the saved setting alike,
          because a half reset looks reset and behaves otherwise. */}
      <div className={styles.row}>
        <span className={styles.rowLabel} />
        <div className={styles.rowValue}>
          <button
            className={styles.resetButton}
            onClick={() => {
              // The view returns to the mode the menu opens in, by the constant so it
              // cannot drift from it, and "" is "no pick" in the settings, so the next
              // session opens there too.
              setAssetMenuView({ viewMode: DEFAULT_VIEW_MODE });
              send(setAssetMenuViewModeCommand(""));
              // The grouping is the query's; ResetAssetMenu clears it.
              send(resetAssetMenuCommand());
              // The game's Content state too, where it shows as chips, as Clear filters does.
              clearContent();
            }}
          >
            {label("Tooltip.LABEL[BetterBuildingMenu.ResetMenu]", "Reset menu")}
          </button>
        </div>
      </div>
    </div>
  );
});

interface PickerOption {
  key: string;
  label: string;
  selected: boolean;
  onSelect: () => void;
}

/** A summary button naming the choice, opening a list of the others upward. */
function Picker({
  summary,
  open,
  onToggle,
  options,
  disabled = false,
  className,
}: {
  summary: string;
  open: boolean;
  onToggle: () => void;
  options: readonly PickerOption[];
  disabled?: boolean;
  className?: string;
}) {
  return (
    <div className={classNames(styles.picker, disabled && styles.pickerDisabled, className)}>
      <Button
        className={styles.pickerSummary}
        variant="icon"
        onSelect={onToggle}
        disabled={disabled}
        aria-expanded={open}
        title={summary}
      >
        <FittedLabel text={summary} />
        {/* U+25BC, not the small U+25BE: the game's font stack has no
            small triangles, so the one mark saying this control opens
            would be the one glyph that would not render. */}
        <span className={styles.caret} aria-hidden="true">▼</span>
      </Button>
      {open && (
        <div className={styles.pickerOptions}>
          {options.map((option) => (
            <Button
              key={option.key}
              className={classNames(styles.pickerOption, option.selected && styles.pickerOptionSelected)}
              variant="icon"
              onSelect={option.onSelect}
              aria-label={option.label}
            >
              <span>{option.label}</span>
            </Button>
          ))}
        </div>
      )}
    </div>
  );
}

/**
 * A summary cut to the width its picker gives it, with the "…" Cohtml never draws
 * for `text-overflow`. The label fills the picker, so its width is the room; a
 * hidden copy of the whole text is what that room is measured against.
 */
function FittedLabel({ text }: { text: string }) {
  const fitted = useFittedText(text);

  return (
    <>
      <span ref={fitted.boxRef} className={styles.pickerLabel}>{fitted.text}</span>
      <span ref={fitted.probeRef} className={styles.pickerProbe} aria-hidden="true">{text}</span>
    </>
  );
}

