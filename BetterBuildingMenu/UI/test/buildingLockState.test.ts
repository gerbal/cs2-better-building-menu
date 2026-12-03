import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { canPlace, entryStateWord, isEntryAlreadyBuilt, isEntryLocked, listLockConditions } from "../src/domain/presentation/buildingLockState.ts";

describe("lock state", () => {
  it("reports a locked entry as locked", () => {
    assert.equal(isEntryLocked({ isLocked: true }), true);
    assert.equal(canPlace({ isLocked: true }), false);
  });

  it("reports an unlocked entry as placeable", () => {
    assert.equal(isEntryLocked({ isLocked: false }), false);
    assert.equal(canPlace({ isLocked: false }), true);
  });

  it("treats an absent flag as placeable, because absent is not locked", () => {
    // Zones reach the catalog through zoneAsCatalogEntry, which builds an entry
    // with no isLocked at all. Defaulting to locked would make every zone
    // unbuildable, which is a far worse failure than missing a lock badge.
    assert.equal(isEntryLocked({}), false);
    assert.equal(canPlace({}), true);
  });

  it("survives a null or undefined entry rather than throwing in a render path", () => {
    assert.equal(isEntryLocked(null), false);
    assert.equal(isEntryLocked(undefined), false);
    assert.equal(canPlace(null), true);
  });

  it("does not treat a truthy non-boolean as locked", () => {
    // The value arrives across a C#/JS binding. Only a real true means locked;
    // anything else is a contract violation we should not act on.
    assert.equal(isEntryLocked({ isLocked: "true" } as unknown as { isLocked?: boolean }), false);
    assert.equal(isEntryLocked({ isLocked: 1 } as unknown as { isLocked?: boolean }), false);
  });
});

describe("lock conditions", () => {
  const names = ["", "Tiny Village", "Small Village", "Large Village", "Grand Village", "Small City"];

  it("says nothing at all for an unlocked entry", () => {
    assert.deepEqual(listLockConditions({ isLocked: false, unlockMilestone: 3 }, names, "Locked"), []);
  });

  it("names the milestone the game names", () => {
    assert.deepEqual(listLockConditions({ isLocked: true, unlockMilestone: 5 }, names, "Locked"), ["Small City"]);
  });

  it("lists the milestone AND the other conditions, milestone first", () => {
    // Knowing one of three gates is not knowing what to do. Milestone leads
    // because it is the coarsest and clears first.
    const reason = listLockConditions(
      { isLocked: true, unlockMilestone: 1, unlockRequirements: ["Advanced Waste Management"] },
      names,
      "Locked"
    );

    assert.deepEqual(reason, ["Tiny Village", "Advanced Waste Management"]);
  });

  it("falls back to the requirement when there is no milestone — the signature-building case", () => {
    const reason = listLockConditions(
      { isLocked: true, unlockMilestone: 0, unlockRequirements: ["Build 5 High Density Residential"] },
      names,
      "Locked"
    );

    assert.deepEqual(reason, ["Build 5 High Density Residential"]);
  });

  it("lists every condition rather than hiding them behind a count", () => {
    const reason = listLockConditions(
      { isLocked: true, unlockRequirements: ["Population 5,000", "Two Universities", "A Harbour"] },
      names,
      "Locked"
    );

    assert.deepEqual(reason, ["Population 5,000", "Two Universities", "A Harbour"]);
  });

  it("does not print the same condition twice when two branches reach it", () => {
    const reason = listLockConditions(
      { isLocked: true, unlockRequirements: ["Population 5,000", "Population 5,000"] },
      names,
      "Locked"
    );

    assert.deepEqual(reason, ["Population 5,000"]);
  });

  it("admits it does not know rather than inventing a reason", () => {
    // Plenty of assets carry no UnlockRequirement buffer at all.
    assert.deepEqual(listLockConditions({ isLocked: true }, names, "Locked"), ["Locked"]);
  });

  it("leaves out a milestone the city has already reached", () => {
    // The Hospital after Tiny Village: still locked, but only by its tech node.
    // Naming the reached milestone read as "you still need Tiny Village".
    const entry = { isLocked: true, unlockMilestone: 1, unlockRequirements: ["Healthcare & Deathcare tech, 2 pts"] };

    assert.deepEqual(listLockConditions(entry, names, "Locked", 1), ["Healthcare & Deathcare tech, 2 pts"]);
    assert.deepEqual(listLockConditions(entry, names, "Locked", 3), ["Healthcare & Deathcare tech, 2 pts"]);
  });

  it("still names a milestone the city has not reached", () => {
    const entry = { isLocked: true, unlockMilestone: 3, unlockRequirements: ["Advanced Waste Management"] };

    assert.deepEqual(listLockConditions(entry, names, "Locked", 2), ["Large Village", "Advanced Waste Management"]);
  });

  it("falls back to the locked word when the reached milestone was the only reason it knew", () => {
    assert.deepEqual(listLockConditions({ isLocked: true, unlockMilestone: 2 }, names, "Locked", 2), ["Locked"]);
  });

  it("does not index past the milestone table it was given", () => {
    assert.deepEqual(listLockConditions({ isLocked: true, unlockMilestone: 99 }, names, "Locked"), ["Locked"]);
    assert.deepEqual(listLockConditions({ isLocked: true, unlockMilestone: 2 }, null, "Locked"), ["Locked"]);
  });
});

describe("already built", () => {
  it("is not locked, and must not be drawn as if it were", () => {
    // The progression allows it; the city simply has one. A padlock would say
    // "you cannot have this yet" about a building the player already owns.
    const built = { isLocked: false, isAlreadyBuilt: true };

    assert.equal(isEntryLocked(built), false);
    assert.equal(isEntryAlreadyBuilt(built), true);
  });

  it("cannot be placed", () => {
    // An already-built unique that renders as an ordinary buildable one arms a
    // placement the game then refuses, which reads as the menu being broken
    // rather than as "you already have it".
    assert.equal(canPlace({ isLocked: false, isAlreadyBuilt: true }), false);
    assert.equal(canPlace({ isLocked: true, isAlreadyBuilt: false }), false);
    assert.equal(canPlace({ isLocked: false, isAlreadyBuilt: false }), true);
  });

  it("treats a missing flag as buildable", () => {
    // Old payloads carry no isAlreadyBuilt. Absent must not mean built, or a
    // stale binding would empty the menu of everything placeable.
    assert.equal(isEntryAlreadyBuilt({ isLocked: false }), false);
    assert.equal(canPlace({ isLocked: false }), true);
  });
});

describe("one state word for all four view modes", () => {
  it("names the reason an asset cannot be placed", () => {
    assert.equal(entryStateWord({ isLocked: true }, "Locked", "Already built"), "Locked");
    assert.equal(
      entryStateWord({ isLocked: false, isAlreadyBuilt: true }, "Locked", "Already built"),
      "Already built"
    );
  });

  it("returns null when the asset can be placed", () => {
    // Null rather than an empty string: the caller appends " — <word>" only
    // when there is a word, and "" leaves a dangling dash.
    assert.equal(entryStateWord({ isLocked: false, isAlreadyBuilt: false }, "L", "B"), null);
    assert.equal(entryStateWord({}, "L", "B"), null);
    assert.equal(entryStateWord(null, "L", "B"), null);
  });

  it("prefers locked when both somehow read true", () => {
    // Same ordering as BuildingCatalogFacetSelection.Availability.Of. A locked unique
    // cannot have been built, so if both are set the data is wrong and Locked is the
    // safer claim.
    assert.equal(entryStateWord({ isLocked: true, isAlreadyBuilt: true }, "Locked", "Built"), "Locked");
  });
});
