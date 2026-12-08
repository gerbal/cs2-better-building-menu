import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { describe, it } from "node:test";
import { fileURLToPath } from "node:url";
import { GAME_BINDINGS } from "../src/game/gameBindings.ts";

const here = dirname(fileURLToPath(import.meta.url));
const src = resolve(here, "../src");
const MANIFEST = join("game", "gameBindings.ts");

// The game's own bundle as of the last snapshot: for each group the manifest
// names, which of its names the bundle binds or triggers. Refresh after a game
// update, and after adding a binding, with `node tools/snapshot-game-bindings.mjs`.
const game: Record<string, string[]> = JSON.parse(readFileSync(join(here, "fixtures/gameBindings.json"), "utf8"));

const sources = readdirSync(src, { recursive: true, encoding: "utf8" })
  .filter((name) => /\.tsx?$/.test(name) && !name.endsWith(".d.ts") && name !== MANIFEST)
  .map((name) => ({ name, code: readFileSync(join(src, name), "utf8") }));

describe("the game binding manifest", () => {
  it("names only bindings and triggers the game's bundle uses", () => {
    // A renamed one fails nowhere else: the binding keeps its default and the
    // trigger reaches no handler, so the rail just stops showing or writing a tick.
    const gone = Object.entries(GAME_BINDINGS)
      .filter(([, { group, name }]) => !game[group]?.includes(name))
      .map(([key, { group, name }]) => `${key}: ${group}.${name}${game[group] ? "" : " (group not in the snapshot: run tools/snapshot-game-bindings.mjs)"}`);

    assert.deepEqual(gone, [], "the game renamed or dropped these: find the new name in its index.js");
  });

  it("is the only place src names a binding group", () => {
    // This mod's own group is mod.id; anything written out as a string is the
    // game's, or another mod's, and belongs in the manifest or a named constant.
    const strays = sources.flatMap(({ name, code }) =>
      [...code.matchAll(/\b(bindValue|trigger)\s*(?:<[^>()]*(?:<[^>()]*>[^>()]*)*>)?\(\s*["'`]([^"'`]+)["'`]/g)]
        .map((match) => `${name}: ${match[1]}("${match[2]}", …)`));

    assert.deepEqual(strays, [], "add the binding to src/game/gameBindings.ts and reach it by key");
  });

  it("holds no entry src never reaches", () => {
    const unused = Object.keys(GAME_BINDINGS)
      .filter((key) => !sources.some(({ code }) => new RegExp(`GAME_BINDINGS\\.${key}\\b`).test(code)));

    assert.deepEqual(unused, []);
  });
});
