// Writes the custom properties the game's own stylesheet defines to
// test/fixtures/gameCssVariables.json, which the stylesheet guard checks every
// var(--x) against. Cohtml drops a declaration whose variable is undefined and
// logs a warning per element on every style pass, so a name the game does not
// define is a silent bug (the Load more button drew no background for months).
//
// Run after a game update:  node tools/snapshot-game-css-vars.mjs [path/to/index.css]
// Default path: the Steam install's Cities2_Data/Content/Game/UI/index.css.
import { readFileSync, writeFileSync } from "node:fs";
import { homedir } from "node:os";
import { join } from "node:path";

const source = process.argv[2]
  ?? join(homedir(), ".local/share/Steam/steamapps/common/Cities Skylines II/Cities2_Data/Content/Game/UI/index.css");
const css = readFileSync(source, "utf8");
const names = [...new Set([...css.matchAll(/(--[A-Za-z0-9_-]+)\s*:/g)].map((match) => match[1]))].sort();
const out = new URL("../test/fixtures/gameCssVariables.json", import.meta.url);

writeFileSync(out, `${JSON.stringify(names, null, 2)}\n`);
console.log(`${names.length} variables from ${source}`);
