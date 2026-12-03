// Writes, for each module src/game/vanillaModules.ts names, the export names
// the game's UI bundle registers for it, to test/fixtures/gameModules.json; a
// module the bundle no longer has is left out. test/vanillaModules.test.ts
// checks every manifest entry against it, so a game update that moves or
// renames a module this mod reaches for fails a test, in CI too, where no game
// is installed. Only the manifest's modules are kept: the repository is
// public, and the rest of the bundle's layout is the game's, not ours.
//
// Run after a game update, and after adding a module to the manifest:
//   node tools/snapshot-game-modules.mjs [path/to/index.js]
// Default path: the Steam install's Cities2_Data/Content/Game/UI/index.js.
//
// The bundle registers each module as `"<path>",{get <name>(){…},set <name>(e){…},…}`;
// the object ends at its first `})`, since a getter's body is `{return x}` and a
// setter's `{x=e}` or `{Object.assign(x,e)}`.
import { readFileSync, writeFileSync } from "node:fs";
import { homedir } from "node:os";
import { join } from "node:path";

const manifest = readFileSync(new URL("../src/game/vanillaModules.ts", import.meta.url), "utf8");
const wanted = new Set([...manifest.matchAll(/path: "(game-ui\/[^"]+)"/g)].map((match) => match[1]));

const source = process.argv[2]
  ?? join(homedir(), ".local/share/Steam/steamapps/common/Cities Skylines II/Cities2_Data/Content/Game/UI/index.js");
const bundle = readFileSync(source, "utf8");
const modules = {};

for (const match of bundle.matchAll(/"(game-ui\/[^"]+)",\{get /g)) {
  if (!wanted.has(match[1])) continue;

  const start = match.index + match[0].length - "get ".length;
  const body = bundle.slice(start, bundle.indexOf("})", start));
  const names = [...body.matchAll(/(?:^|,)get ([A-Za-z_$][\w$]*)\(\)/g)].map((name) => name[1]);

  modules[match[1]] = [...new Set([...(modules[match[1]] ?? []), ...names])].sort();
}

const sorted = Object.fromEntries(Object.entries(modules).sort(([a], [b]) => a.localeCompare(b)));
const lines = Object.entries(sorted).map(([path, names]) => `  ${JSON.stringify(path)}: ${JSON.stringify(names)}`);
const out = new URL("../test/fixtures/gameModules.json", import.meta.url);

writeFileSync(out, `{\n${lines.join(",\n")}\n}\n`);
console.log(`${lines.length} of the manifest's ${wanted.size} modules found in ${source}`);
