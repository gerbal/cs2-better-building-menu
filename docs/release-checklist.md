# Release checklist

What to run before a release, and the live check that goes with it. The
maintainer uploads the package to Paradox Mods with the game's own
`ModPublisher`, which reads `BetterBuildingMenu/Properties/PublishConfiguration.xml`.

## Version

The version is stated in five places, and all five change together:

- `<Version>` in `BetterBuildingMenu/BetterBuildingMenu.csproj`;
- `modinfo.json`;
- `BetterBuildingMenu/UI/mod.json`;
- `ModVersion` in `BetterBuildingMenu/Properties/PublishConfiguration.xml`;
- a new first entry in `BetterBuildingMenu/Changelog.json`.

Then REPLACE the body of `<ChangeLog>` in `PublishConfiguration.xml` with that
entry's text. The element holds one version's notes, not a running history:
the store shows it under the version, so an older section left in it is
published as part of the new version's notes. `npm test` in
`BetterBuildingMenu/UI` fails until all five agree and the `<ChangeLog>` opens
with the new number. If the game's minor version has moved, update
`GameVersion` too.

## After a game update

The UI tests check the mod against two snapshots of the game's own UI, which
CI cannot read for itself. Refresh both from the updated install, then run
`npm test` in `BetterBuildingMenu/UI`:

```sh
node tools/snapshot-game-modules.mjs    # module paths and exports, from index.js
node tools/snapshot-game-css-vars.mjs   # CSS variables, from index.css
```

A failure in `vanillaModules.test.ts` names each module or export in
`src/game/vanillaModules.ts` the game has moved or renamed; one in
`stylesheetContracts.test.ts` names each CSS variable it no longer defines.

The C# tests transcribe the toolbar's own rules rather than run them, so they
stay green when the game changes one. Decompile the updated `Game.dll` (ILSpy,
say) and compare these members of `Game.UI.InGame.ToolbarUISystem` with the
previous version's, one by one:

| Members | What in BBM depends on them |
|---|---|
| `IsModAsset` | `VanillaAssetFacts.From` |
| `IsMatchingPack` | `ArmedPackPin`, `ContentToggleGuard.KeepsCard`, and the transcription in `ArmedPackPinTests` |
| `IsMatchingTheme` | Nothing copies it, but it decides when `SelectAsset` calls `FilterThemesByAsset`, which `GameToolbarSelection`'s theme push and `ContentHalfVisible` rely on |
| `IsMatchingAssetCategory` | `ArmedMenuPin`, which writes the `UIAdditionalGroupElement` groups it reads |
| `FilterByThemes`, `FilterByPacks` | `VanillaToolbarFilter` |
| `FilterPacksByAsset`, `FilterThemesByAsset` | `KeepsCard`'s rule for a cut that changes nothing, and `GameToolbarSelection`'s push of a list rewritten in place |
| `SetSelectedAssetPacks`, `SetVanillaSelected`, `SetModsSelected` | `ContentToggleGuard`, and the rail's guard and settle around them |
| `SelectAsset`, `Apply`, `OnUpdate` | `GameToolbarSelection`, and what the toolbar re-arms each frame |
| `BindPacks`, `GetAssetSourcesInCategory` | `AssetPackReach`: which packs the game's row lists |
| `UpdateHighlights`, `m_ToolbarGroupsBinding`, `m_AssetMenuCategoriesBinding` | `RefreshVanillaToolbarBindings`, which re-sends the toolbar's unlock highlights |
| `BindAssetCategories`, `GetSortedCategories`, `BindAssets` | The menu walk `TryIndexVanillaMenuPlacements` and `SortedCategories`: the menus, their category tabs and what each lists. `[MENU-AUDIT]` compares the index with this walk, so it cannot catch a change here. Also `BuildingCatalogSortColumns.Default`, which sorts by `BuildingCatalogEntry.UIOrder` as `BindAssets` sorts a category by priority; `DefaultSortOrderTests` checks only BBM's own rule |
| `GetSortedToolbarGroups`, the member sort in `ProcessToolbarBinding` | `ToolbarOrder`: the menus in the bottom bar's order |
| `FilterOutUpgrades` | `EntryBuilder`'s `IsServiceUpgrade`, the upgrade drop in `BuildingCatalogQueryEngine` and `BuildingCatalogAdapter`, and the walk's own skip in `CategoryTree` |
| The `toolbar` binding and trigger names `OnCreate` registers: `selectedAssetMenu`, `selectedThemes`, `selectedAssetPacks`, `assetPacks`, `vanillaSelected`, `modsSelected`, `hasVanillaAssets`, `hasModAssets`; `clearAssetSelection`, `setSelectedAssetPacks`, `setVanillaSelected`, `setModsSelected` | `bindings.ts` and `commands.ts`, which bind and fire them by string. After a rename a binding keeps its default and a trigger reaches no handler, with no error and no failing test |

Then the Pack row in the game's own UI, `mouse-tool-options.tsx`, which decides
when the row draws Base game and Mods (`AssetPackReach.DrawsVanilla`). The
private members BBM reflects are pinned by `GameToolbarSelectionTests` and
`UnlockHighlightFieldTests`, which fail on a rename or a changed type; a changed
body fails nothing.

## Build and test

From the repository root:

```sh
./build.sh backend                       # C# mod, Debug
./build.sh test                          # xUnit on net10; starts no game process
(cd BetterBuildingMenu/UI && npm ci --ignore-scripts && npm test)
CS2_BUILD_CONFIG=Release ./build.sh all
./build.sh package
```

- The UI step typechecks the source and tests, lints, then runs the unit and
  render suites.
- `package` writes `artifacts/BetterBuildingMenu/` from the Release build unless
  `CS2_BUILD_CONFIG` names another, and prints which DLL it packaged. With no Release
  build on disk it stops rather than package the Debug one. It also stops, listing
  them, if `images/` holds a file the bundle, stylesheet or DLL never names.

## Deploy

Copy `artifacts/BetterBuildingMenu/` into the game's `Mods/` directory.

## Live check

On a developed save:

1. **Logs.** The mod's log (`BetterBuildingMenu.log`, in the game's `Logs`
   folder) shows one `Full prefab indexing: … prefabs (… locked) in …s` line
   for the load and no exceptions. `UI.log` shows no JS errors.
2. **Audit.** The audit is logged at Debug, which a Debug build turns on. For
   a release build, launch the game with `-logsEffectiveness=Debug`, or in
   developer mode set the `BetterBuildingMenu` logger to Debug in the debug
   panel's Logs tab and load the save again. Then `[MENU-COVERAGE]` reports
   `0 missing from the index`, and the `[MENU-AUDIT]` census line does not end
   in `NOT CLEAN`.
3. **Menus.** Open Roads, Zones, Landscaping and a service menu. For each:
   - the asset menu replaces the grid, with the category strip across the top;
   - tiles draw their icons, with no placeholders;
   - a search finds an asset, and Enter arms the best match;
   - a long menu offers Load more.
4. **Views.** Switch through grid, list, cards and table, and drag the
   resize edge.
5. **Place.** Arm an asset from a tile and place it. Escape closes the asset menu.
6. **Options.** Flip each option under Options › Better Building Menu with a
   menu open, and see it take effect.
7. **Upgrades.** On a release that touches them, open the upgrades picker from
   a placed service building.
