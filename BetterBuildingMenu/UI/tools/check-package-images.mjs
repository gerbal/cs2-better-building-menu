// Fails a package that carries an image nothing in it refers to. build.sh
// package merges the UI build's images/ with Resources/Images, and anything
// either left there ships: 0.2.10's upload carried 13 icons the bundle had
// stopped naming, left in UI/build by older builds.
//
//   node tools/check-package-images.mjs <package dir> <mod name>
//
// An image at images/<path> is reachable two ways, and counts as referenced when
// the bundle, the stylesheet or the DLL spells either:
//   - images/<path>: webpack's asset path, behind its coui://ui-mods/ public path;
//   - coui://<mod name, lower case>/<path>: the host Mod.cs registers over images/.
// The DLL is searched as UTF-8, how a C# attribute argument is stored, and as
// UTF-16, how a string literal is. Exits 0 when every image is named, 1 listing
// the ones that are not, and 2 when the check cannot run.
import { readFileSync, readdirSync } from "node:fs";
import { join, relative } from "node:path";

const [packageDir, modName] = process.argv.slice(2);
if (!packageDir || !modName) {
  console.error("usage: check-package-images.mjs <package dir> <mod name>");
  process.exit(2);
}

let sources;
try {
  sources = [".mjs", ".css", ".dll"].map((extension) => readFileSync(join(packageDir, modName + extension)));
} catch (error) {
  console.error(`ERROR: the image check could not read the package: ${error.message}`);
  process.exit(2);
}

const names = (text) => sources.some((source) => source.includes(text, 0, "utf8") || source.includes(text, 0, "utf16le"));

const root = join(packageDir, "images");
let images;
try {
  images = readdirSync(root, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile())
    .map((entry) => relative(root, join(entry.parentPath, entry.name)).split("\\").join("/"));
} catch (error) {
  if (error.code !== "ENOENT") {
    console.error(`ERROR: the image check could not list the package's images: ${error.message}`);
    process.exit(2);
  }
  images = [];
}

const host = `coui://${modName.toLowerCase()}/`;
const unreferenced = images.filter((image) => !names(`images/${image}`) && !names(host + image)).sort();

if (unreferenced.length > 0) {
  console.error(`ERROR: the package carries ${unreferenced.length} image(s) nothing in it refers to:`);
  for (const image of unreferenced) console.error(`  images/${image}`);
  process.exit(1);
}
