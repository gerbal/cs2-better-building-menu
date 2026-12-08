// Writes, for each binding group src/game/gameBindings.ts names, which of the
// manifest's names in it the game's UI bundle binds or triggers, to
// test/fixtures/gameBindings.json; a name the bundle no longer uses is left out.
// test/gameBindings.test.ts checks every manifest entry against it, so a game
// update that renames a binding or trigger this mod reaches for fails a test, in
// CI too, where no game is installed. Only the manifest's names are kept: the
// repository is public, and the rest of the bundle's layout is the game's.
//
// Run after a game update, and after adding a binding to the manifest:
//   node tools/snapshot-game-bindings.mjs [path/to/index.js]
// Default path: the Steam install's Cities2_Data/Content/Game/UI/index.js.
//
// The bundle names each group once, as `<var>="<group>"`, and binds or triggers
// through it as `<helper>(<var>,"<name>"`; the literal group is matched as well.
import { readFileSync, writeFileSync } from "node:fs";
import { homedir } from "node:os";
import { join } from "node:path";

const manifest = readFileSync(new URL("../src/game/gameBindings.ts", import.meta.url), "utf8");
const wanted = new Map();
for (const [, group, name] of manifest.matchAll(/group: "([^"]+)", name: "([^"]+)"/g)) {
  wanted.set(group, new Set([...(wanted.get(group) ?? []), name]));
}

const source = process.argv[2]
  ?? join(homedir(), ".local/share/Steam/steamapps/common/Cities Skylines II/Cities2_Data/Content/Game/UI/index.js");
const bundle = readFileSync(source, "utf8");
const escape = (text) => text.replace(/[$]/g, "\\$&");
const groups = {};

for (const [group, names] of [...wanted].sort(([a], [b]) => a.localeCompare(b))) {
  const vars = [...bundle.matchAll(new RegExp(`([A-Za-z_$][\\w$]*)="${group}"`, "g"))].map((match) => escape(match[1]));
  const via = [...new Set(vars), `"${group}"`].join("|");
  const used = new Set([...bundle.matchAll(new RegExp(`[A-Za-z_$][\\w$]*\\((?:${via}),"([A-Za-z_$][\\w$]*)"`, "g"))].map((match) => match[1]));

  groups[group] = [...names].filter((name) => used.has(name)).sort();
}

const lines = Object.entries(groups).map(([group, names]) => `  ${JSON.stringify(group)}: ${JSON.stringify(names)}`);
const out = new URL("../test/fixtures/gameBindings.json", import.meta.url);
const found = Object.values(groups).reduce((sum, names) => sum + names.length, 0);
const total = [...wanted.values()].reduce((sum, names) => sum + names.size, 0);

writeFileSync(out, `{\n${lines.join(",\n")}\n}\n`);
console.log(`${found} of the manifest's ${total} bindings found in ${source}`);
