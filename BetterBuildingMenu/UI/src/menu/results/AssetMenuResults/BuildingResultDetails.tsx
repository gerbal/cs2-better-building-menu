import { useLocalization } from "cs2/l10n";

import type { BuildingCatalogEntry } from "domain/catalog/buildingCatalog";
import { useNumberSeparators } from "bindings/gameSettings";
import { useLabel } from "ui/useLabel";
import { getBuildingDetailMetrics } from "domain/presentation/assetMenuMetricFormat";
import {
  getBuildingExtensionLabels,
  getBuildingProvenanceChips,
  resolveAssetDescription,
} from "domain/presentation/assetMenuRowDetails";

import styles from "./assetMenuResults.module.scss";

interface BuildingResultDetailsProps {
  entry: BuildingCatalogEntry;
}

/**
 * Everything the indexer knows about one result, ready to draw under it, so a
 * building says the same things in every view. It COMPUTES rather than
 * receives — an entry in, a block out — which is what lets every view open it.
 */
export const BuildingResultDetails = ({ entry }: BuildingResultDetailsProps) => {
  const { translate } = useLocalization();
  const label = useLabel();
  const separators = useNumberSeparators();

  const detailMetrics = getBuildingDetailMetrics(entry, separators);
  const extensionLabels = getBuildingExtensionLabels(entry.supportedUpgrades);
  const provenanceChips = getBuildingProvenanceChips(entry, (key) => translate(key, null));
  const description = resolveAssetDescription(entry.prefabName, translate);
  const upgradesLabel = label("Tooltip.LABEL[BetterBuildingMenu.Upgrades]", "Upgrades");
  const noDetailsLabel = label("Tooltip.LABEL[BetterBuildingMenu.NoDetailMetrics]", "No further data for this building");

  return (
    <div className={styles.rowDetails}>
      {/* The game's own copy for this prefab, free: the entry carries
          prefabName and the game keys descriptions by it. */}
      {description && <div className={styles.rowDescription}>{description}</div>}

      <div className={styles.rowDetailMetrics}>
        {detailMetrics.length === 0 ? (
          <span className={styles.rowDetailEmpty}>{noDetailsLabel}</span>
        ) : (
          detailMetrics.map((detail) => (
            <span className={styles.rowDetail} key={detail.key}>
              <span className={styles.rowDetailLabel}>{detail.label}</span>
              <span className={styles.rowDetailValue}>{detail.value}</span>
            </span>
          ))
        )}
      </div>

      {extensionLabels.length > 0 && (
        <div className={styles.rowFlagGroup} data-flag-group="extensions">
          <span className={styles.rowDetailLabel}>{upgradesLabel}</span>
          {extensionLabels.map((label) => (
            <span className={styles.rowFlag} key={label}>{label}</span>
          ))}
        </div>
      )}

      {provenanceChips.length > 0 && (
        <div className={styles.rowFlagGroup} data-flag-group="provenance">
          {provenanceChips.map((chip) => (
            <span className={styles.rowProvenance} key={chip.label}>
              <span className={styles.rowDetailLabel}>{chip.label}</span>
              <span className={styles.rowDetailValue}>{chip.value}</span>
            </span>
          ))}
        </div>
      )}
    </div>
  );
};
