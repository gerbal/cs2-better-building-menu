import assert from "node:assert/strict";
import { describe, it } from "node:test";
import { spawnSync } from "node:child_process";
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

/**
 * build.sh package copies the UI build's images/ wholesale, so whatever an older
 * build left there ships. 0.2.10's upload carried 13 icons the bundle had
 * stopped naming. Two guards: the build clears its own images before writing,
 * and the package refuses an image nothing in it refers to.
 */
const checker = fileURLToPath(new URL("../tools/check-package-images.mjs", import.meta.url));

type Package = { mjs?: string; css?: string; dll?: Buffer; images: string[] };

const check = (pkg: Package) => {
  const dir = mkdtempSync(join(tmpdir(), "bbm-package-"));
  try {
    writeFileSync(join(dir, "BetterBuildingMenu.mjs"), pkg.mjs ?? "");
    writeFileSync(join(dir, "BetterBuildingMenu.css"), pkg.css ?? "");
    writeFileSync(join(dir, "BetterBuildingMenu.dll"), pkg.dll ?? Buffer.alloc(0));
    for (const image of pkg.images) {
      mkdirSync(dirname(join(dir, "images", image)), { recursive: true });
      writeFileSync(join(dir, "images", image), "<svg/>");
    }
    return spawnSync(process.execPath, [checker, dir, "BetterBuildingMenu"], { encoding: "utf8" });
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
};

// The shapes the real artifacts take: webpack prefixes its public path at run
// time, the stylesheet carries it, and a C# attribute argument is UTF-8 in the DLL.
const mjs = 'e.exports=n.p+"images/BetterBuildingMenu/find.svg";src:"coui://betterbuildingmenu/LockRaster.png"';
const css = ".a{background-image:url(coui://ui-mods/images/BetterBuildingMenu/lock.svg)}";
const dll = Buffer.concat([Buffer.from([0, 1, 2]), Buffer.from("coui://betterbuildingmenu/ZoneResidentialMixed.svg", "utf8"), Buffer.from([0])]);
const live = ["BetterBuildingMenu/find.svg", "BetterBuildingMenu/lock.svg", "LockRaster.png", "ZoneResidentialMixed.svg"];

describe("the package's image check", () => {
  it("passes a package whose every image the bundle, stylesheet or DLL names", () => {
    const result = check({ mjs, css, dll, images: live });
    assert.equal(result.status, 0, result.stderr);
  });

  it("fails a package carrying an image nothing names, and says which", () => {
    const result = check({ mjs, css, dll, images: [...live, "BetterBuildingMenu/gauge.svg"] });
    assert.equal(result.status, 1);
    assert.match(result.stderr, /images\/BetterBuildingMenu\/gauge\.svg/);
    assert.doesNotMatch(result.stderr, /find\.svg|lock\.svg|LockRaster|ZoneResidentialMixed/);
  });

  it("does not take a longer name as a reference to a shorter one", () => {
    // panel-right-off.svg contains panel-right; unlock.svg contains lock.svg.
    const result = check({
      mjs: '"images/BetterBuildingMenu/panel-right-off.svg";"images/BetterBuildingMenu/unlock.svg"',
      images: ["BetterBuildingMenu/panel-right-off.svg", "BetterBuildingMenu/unlock.svg", "BetterBuildingMenu/panel-right.svg", "BetterBuildingMenu/lock.svg"],
    });
    assert.equal(result.status, 1);
    assert.match(result.stderr, /panel-right\.svg/);
    assert.match(result.stderr, /images\/BetterBuildingMenu\/lock\.svg/);
  });

  it("finds a name the DLL holds as a UTF-16 string literal", () => {
    const result = check({ dll: Buffer.from("coui://betterbuildingmenu/ZoneResidentialMixed.svg", "utf16le"), images: ["ZoneResidentialMixed.svg"] });
    assert.equal(result.status, 0, result.stderr);
  });

  it("passes a package with no images at all", () => {
    assert.equal(check({ mjs, css, dll, images: [] }).status, 0);
  });
});

describe("the UI build's cleaning", () => {
  // OUTPUT_DIR can be the game's Mods/<id>, which also holds the DLL and the
  // runtime-hosted images: only webpack's own image folder is its to clear.
  const require = createRequire(import.meta.url);
  const config = require("../webpack.config.js")({}, { mode: "production" });
  const keep = config.output?.clean?.keep as ((path: string) => boolean) | undefined;

  it("clears a stale image from webpack's own folder", () => {
    assert.equal(typeof keep, "function");
    assert.equal(keep?.("images/BetterBuildingMenu/gauge.svg"), false);
  });

  it("keeps everything else in the output directory", () => {
    assert.equal(typeof keep, "function");
    for (const path of ["BetterBuildingMenu.dll", "modinfo.json", "images/LockRaster.png", "images/ZoneResidentialMixed.svg", "images", "BetterBuildingMenu.mjs.LICENSE.txt"]) {
      assert.equal(keep?.(path), true, path);
    }
  });
});
