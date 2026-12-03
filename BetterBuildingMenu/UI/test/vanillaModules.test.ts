import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { describe, it } from "node:test";
import { fileURLToPath } from "node:url";
import { VANILLA_MODULES } from "../src/game/vanillaModules.ts";

const here = dirname(fileURLToPath(import.meta.url));
const src = resolve(here, "../src");
const MANIFEST = join("game", "vanillaModules.ts");

// The game's own bundle as of the last snapshot: for each module the manifest
// names, its export names. Refresh after a game update, and after adding a
// module to the manifest, with `node tools/snapshot-game-modules.mjs`.
const game: Record<string, string[]> = JSON.parse(readFileSync(join(here, "fixtures/gameModules.json"), "utf8"));

const sources = readdirSync(src, { recursive: true, encoding: "utf8" })
  .filter((name) => /\.tsx?$/.test(name) && !name.endsWith(".d.ts") && name !== MANIFEST)
  .map((name) => ({ name, code: readFileSync(join(src, name), "utf8") }));

describe("the vanilla module manifest", () => {
  it("names only modules and exports the game's bundle has", () => {
    // What the 1.7.0 audit did by hand: a game update that moves one of these
    // turns into a menu that silently draws less, so it fails here first.
    const gone = Object.entries(VANILLA_MODULES)
      .filter(([, { path, name }]) => !game[path]?.includes(name))
      .map(([key, { path, name }]) => `${key}: ${path}#${name}${game[path] ? ` (has ${game[path].join(", ")})` : " (not in the snapshot: run tools/snapshot-game-modules.mjs)"}`);

    assert.deepEqual(gone, []);
  });

  it("is the only place src names a game module", () => {
    const strays = sources
      .flatMap(({ name, code }) => [...code.matchAll(/["'`](game-ui\/[^"'`]+)["'`]/g)].map((match) => `${name}: ${match[1]}`));

    assert.deepEqual(strays, [], "add the module to src/game/vanillaModules.ts and reach it by key");
  });

  it("holds no entry src never reaches", () => {
    // 8 of the old resolver's 13 entries were dead; a key is used where src
    // passes it by name or reads it off the manifest.
    const unused = Object.keys(VANILLA_MODULES)
      .filter((key) => !sources.some(({ code }) => new RegExp(`["'\`]${key}["'\`]|\\.${key}\\b`).test(code)));

    assert.deepEqual(unused, []);
  });
});
