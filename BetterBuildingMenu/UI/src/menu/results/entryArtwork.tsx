/**
 * The picture and the unique badge every view draws on a building, each styled
 * with the calling view's own classes. Functions rather than components, so a
 * row draws them inline with nothing more to render.
 */

import classNames from "classnames";
import type { BuildingCatalogEntry } from "domain/catalog/buildingCatalog";
import { canPlace, isEntryAlreadyBuilt, lockedThumbnail } from "domain/presentation/buildingLockState";
import { thumbnailErrorHandler } from "domain/presentation/thumbnailFallback";
import { Vanilla } from "game/vanillaComponents";

/** The building's picture, silhouetted when it cannot be placed. Decoration: the control around it carries the name. */
export function entryThumbnail(entry: BuildingCatalogEntry, className: string): JSX.Element | null {
  return entry.thumbnail
    ? (
      <img
        className={className}
        src={lockedThumbnail(entry, !canPlace(entry))}
        onError={thumbnailErrorHandler(entry.fallbackThumbnail)}
        alt=""
        aria-hidden="true"
      />
    )
    : null;
}

/** A view's classes for the unique badge: the badge's own, then one for each state. */
export interface UniqueBadgeClasses {
  badge: string;
  unique: string;
  alreadyBuilt: string;
}

/**
 * Vanilla's own icons and its own two-state rule: every unique is badged, with a
 * different symbol once the city has one. An <img> rather than a masked glyph,
 * because these are full-colour icons the game ships for exactly this.
 */
export function uniqueBadge(entry: BuildingCatalogEntry, classes: UniqueBadgeClasses): JSX.Element | null {
  if (entry.isUnique !== true) {
    return null;
  }

  const built = isEntryAlreadyBuilt(entry);

  return (
    <img
      className={classNames(classes.badge, built ? classes.alreadyBuilt : classes.unique)}
      src={built ? "Media/Game/Icons/AlreadyBuilt.svg" : "Media/Game/Icons/Unique.svg"}
      alt=""
      aria-hidden="true"
    />
  );
}

/**
 * The game's own "newly unlocked" pip, for an asset UnlockMarks holds. Vanilla's
 * component rather than a copy, so the game's Unlock highlights option hides ours
 * as it hides its own; nothing when the game no longer has it.
 */
export function unlockMark(isNew: boolean, className: string): JSX.Element | null {
  const Badge = isNew ? Vanilla.UnlockHighlightBadge : undefined;

  return Badge ? <Badge className={className} /> : null;
}
