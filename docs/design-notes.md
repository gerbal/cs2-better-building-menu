# Design notes

Rationale that is too long for a code comment. The code carries one-line pointers to the headings below.

## Escape closes the asset menu unconditionally

Every Escape with the asset menu open (and Find It's own panel not up) closes it,
by clearing the *game's* toolbar selection rather than hiding our asset menu, reusing
the path the toolbar button takes — `VanillaMenuWatcher`'s close branch picks up the
resulting null, so the asset menu has one way to close rather than two.
`ClearAssetSelection` nulls menu, category and asset together, so no vanilla grid
appears in the gap.

Closing on every press is the point. Vanilla keeps its menu open when a tool is
cancelled, and matching that would mean holding on the press that disarms the tool
and closing on the next. Telling those two presses apart is not possible: both
available signals — elapsed time since the tool disarmed, and what the tool last
reported as — depend on the game's disarm notification, which races the keypress.
Closing on every Escape is deterministic, and the divergence is accepted: cancelling
a tool with Escape also puts the menu away.

What a press must not do is also open the pause menu. Escape is the game's Back
action, and the Pause Menu action when nothing claimed Back. Vanilla's asset menu
claims Back while it is open; ours replaces it, and with nothing claiming Back on the
default tool, one Escape closed the menu and opened the pause menu (measured
2026-10-21). So `escapeRoute` in `domain/menu/vanillaMenuWatch.ts` picks one of two ways
to close:

- On the default tool, with no game panel and nothing selected, the watcher claims
  Back with an `InputActionConsumer` and closes the menu on it. The pause menu waits
  for the next press, as in vanilla.
- Otherwise the game claims Back itself (dropping the tool, closing its panel or the
  selection), and a capture-phase keydown listener closes the menu on the same press.

It reads the tool as it stands when the key goes down, before this press is acted
on, so no disarm notification is awaited. If the game ever handles the press first,
the tool already reads as default, the menu stays open with the tool dropped, and
the next Escape closes it: vanilla's own order. Find It 2.0 claims Back for its panel
on the same conditions (5cedb8a).

## All menus under a lit toolbar button

Search everything and the menu chip's × drop the asset menu's scope, and the toolbar
button that opened it stays lit. It has to. The game mounts the asset menu only while
its toolbar has a category selected, and its `ClearAssetSelection` nulls menu, category
and asset together; no trigger unlights the button and leaves the category (picking a
category selects its menu, and the toolbar's update clears everything once the menu is
null). Clearing the selection is exactly the close path, so the menu would go with the
highlight. The lit button is also what the kept panel is filed under, and pressing it
closes the menu rather than scoping back to it.

So the chip row answers the button instead of the button being put out: with no menu
scoped and the toolbar's menu one the asset menu stands in for, a "Back to <menu>" chip
follows "All menus" (`menuToRestore` in `domain/filters/assetMenuScopeChips.ts`). It sends
the same `VanillaMenuSelected` a toolbar click on that menu does, which scopes the query
back to the menu's opening view and keeps the search and facets. Without it, the lit
button's menu was reachable again only by closing and reopening it.

## Locked artwork for vector thumbnails

Vanilla silhouettes an unplaceable asset by filtering its thumbnail. Cohtml
rasterises an SVG at draw time, and any compositing effect over one forces a
re-rasterise per composite, which the surface does not survive: a `filter` makes
locked vector tiles flicker and sometimes never draw at all, a `mask-image`
flickers, and an `opacity` below 1 makes the icon vanish outright. Raster
thumbnails under the same rules are stable, which is what isolates the cause.

This is not a corner case — networks use vector icons throughout, so a large,
permanent slice of the Transportation catalog is vector-thumbnailed. Any locked
treatment that filters the thumbnail is therefore broken for that slice.

`hasVectorThumbnail` in `domain/presentation/buildingLockState.ts` splits the two paths.
Rasters keep vanilla's filter, which works over them. Vector entries swap to a
pre-blackened copy of their own icon, which the backend makes from the player's
install (`SilhouetteIcons`, sent as `silhouetteThumbnail`; `lockedThumbnail`
picks it), giving the same silhouette with no compositing effect, and fall back
to the ordinary thumbnail when no blackened copy exists. The remaining locked
signals — a lighter tile ground, locked label colour, padlock — cost nothing on
either path. The grid's, list's and table's stylesheets carry the rule this
drives.

## Patching vanilla's layout for the asset menu

`useVanillaLayoutForAssetMenu` in `menu/AssetMenu/vanillaLayout.ts` makes two
changes to elements the game owns, applied while the asset menu is shown and
undone when it is hidden or unmounted. Both are imperative and scoped to the
menu being shown rather than expressed as a stylesheet
rule: a rule would restyle the game for the whole session, including while the
asset menu is closed and for whatever other mod is looking at the same node. A
missing module or class makes the patch a silent no-op.

**`toolLayout` left-aligned.** Vanilla centres its side + main + side trio in
the screen, which puts the main column too far right for the asset menu and its
control pane to fit beside the tool-options column. Left-aligned, the main
column starts far enough left that everything fits. Only vanilla's own element
can decide this: a container of ours can neither shift left over the options
column nor fit to the right of it.

**The toolbar sunk to `z-index: -1`.** The chirper hangs off `toolbar` and the
asset menu hangs off `main-container`. Both are children of `game-main-screen` at
`z-index: auto`, so they paint in tree order and the toast covers the control
pane — no z-index on our own row can change that. Raising `main-container`
instead breaks the game's portalled dropdowns, which rely on tree order to win,
while lowering the toolbar changes exactly the one pair. The toolbar still
renders (the screen paints no background behind it) and stays hit-testable.
Moving the chirper's toasts out of the pane's way would make this unnecessary; see
[issue #104](https://github.com/gerbal/cs2-better-building-menu/issues/104).

## The asset menu's width and the control pane

The player sets the build menu's width by dragging the strip on its right edge,
and shows or hides the control pane with the button beside the X. Both are saved
like the height: `AssetMenuCatalogWidth` and `ControlPaneShown`, hidden settings,
each pushed to its binding.

**The default width, and filling the room.** The width setting holds a width or
`Default` (0). The default is the room beside the pane, 1,091 at the reference
resolution, whether the pane is shown or hidden: the toggle changes nothing the
pane has room for. A width wider than the room beside the pane, which only a drag
with the pane hidden reaches, draws at that room while the pane is shown and comes
back when the pane goes, so the menu makes room for the pane and never the other
way round. The UI resolves this, in `resolveCatalogWidth`, because it depends on
the pane; C# only keeps the stored value well-formed.

Filling the room in view stores the default with the pane shown, and full
(`ASSET_MENU_CATALOG_FULL`, the widest band there is) with it hidden. A drag
released within 2 of the room fills it, and so does a second press on the strip
soon after the first. With the pane hidden the room is the whole band: the width
strip lies inside the menu, so a filled menu ends where the row with the pane
does, at the social icons. A settings file from before any of this reads as the
default, which draws the layout it always did.

**The width strip lies in the catalog's own margin.** An 8 rem strip down the
catalog's right side over the catalog's right padding, so the catalog keeps its
width and the table's arithmetic is untouched; the compact density's right padding
is 8 rem for it too. It carries the top strip's pill on its side, as long and half
as thick to fit the margin. While the pane is shown, the grab area continues across
the 6 rem gap to the pane, from the header down to the menu's bottom: beside the
header, and above the pane where the pane is the shorter, so that 6 rem column of
city takes no world click. It stops at the top strip; nothing grabs beside or above
that. The catalog's box clips what the strip draws, so that part is its own
element; it lights, hints and measures a press as the strip does, and it is absent
with the pane hidden so nothing reaches past the band's edge.

**The controls follow the game's own UI.** Audited against the game's stylesheet:
- The grab strips draw as the game's one panel resizer does: nothing until the mouse
  is on them, then a white fill (10 %, 15 % while dragging, whether or not the mouse
  is still on them). Their pills are the scrollbar thumb's at rest and brighten in
  white as it does, at once, never in the accent. The top strip keeps the header's
  dark paint, which is the header's own.
- At rest the width pill looks like a scrollbar thumb; the white fill under the
  mouse is what marks it as a handle. The owner chose that over a dark band, which
  the game draws nowhere.
- The pane button and the close × are 24 rem white icons on the round highlight
  theme the game's close buttons use, 10 rem apart. The pane button shows its state
  by its glyph's right column, filled or outlined, as the game's collapsible panels
  swap theirs; an accent-tinted glyph would read as keyboard focus.
- Both count badges are the game's number badge (`_numberBadge.scss`): light bold
  text on the accent with a soft shadow, sized by the text scale. On the pane button
  it sits top left, where the glyph is empty in both states, so it never covers the
  column that shows the pane's state.

**The band follows the text scale.** Vanilla's tool column, which the row starts
beside, is 380 wide at the game's own text size and grows by half the text scale's
increase, while the social icons the band runs up to stay where they are. The band
shrinks by the same amount (`assetMenuBandWidth`): 1,476 at 100 %, 1,381 at 150 %,
where the default menu is 996. With a band that ignored the text scale, the row
ran 47 past the screen's edge at 150 %, and with the pane hidden the menu's X and
its width strip went with it.

**The row is no wider than what it holds.** A row left at the band's width would
leave an empty stretch beside a narrow menu. In 0.1.x such a stretch, above the
Upgrades picker, took every click meant for the city.

**The table's arithmetic still counts the pane.** The column widths, the density
tier and the name budget were tuned against the whole row with the pane in it, so
they are handed the build menu plus the pane (`catalogLayoutWidth`) whether or not
the pane is shown. At the default width that is the number they always had.

**A narrow table drops columns.** Table view draws at the player's width and shows
as many metric columns as fit beside the name at their comfortable widths, grown
by the game's text scale (`visibleTableMetrics`). Parking, Level, Lot, Workers and
Capacity go first; the column the table is sorted by always stays. Measured in game
on Roads: below the comfortable set, a road's per-km cost ("¢3,500 /km") clips in
every row, even at the columns' minima. A first version kept the table at least
1,052 wide instead, but switching to Table at a narrow width then moved the pane,
and the View control just clicked, out from under the cursor. At the default width
all seven still fit; at 125 % text, four do.

**An empty column is dropped.** Before width is counted, the table keeps only the
columns some row in view has a figure for (`BuildingCatalogTableColumns`, published
as `BuildingCatalogTableColumns`): Roads fills Cost and Upkeep, and drew five more
columns of dashes and dots. Counted in C# over the whole view, as the metric bounds
are, not over the page the UI holds, so Load more never brings a column in, and with
the facets and metric ranges cleared, so ticking a facet or typing a range does not
redraw the header. The bounds are taken the same way: over a ranged set they narrowed
with every range, and an untouched field sends its bound back as a real limit once
the other end is typed (cm-gdyw). A listing that mixes
networks and buildings keeps every column any of its rows fills. An empty column goes
even when sorted by: a sort carried over from another menu ties every row there, and
the pane's sort picker still names it.

**Cursors, the double press and the hint.** The game draws its own cursors, so
the strip uses `cursor://horizontal-can-resize` and `cursor://horizontal-resize`,
from the game's own stylesheet, as the height strip uses the vertical pair. The
double press is counted in the drag hook rather than left to a `dblclick`
listener: the first press puts up the blocker, which covers the screen, so its
release lands there and the strip never sees a whole click. A press becomes a drag
only once the pointer has moved three pixels, so the wobble inside a click neither
saves a width nor spoils the double press. Only the left button drags, as in the
game's own drags, and a move that reports no button held ends the drag where it
was, for a release the blocker never saw. The strip's hint is the game's Tooltip:
the game draws no `title` attribute, and the double press is told nowhere else.

**A drag cut short is saved.** If the asset menu closes mid-drag, by a key or by
the game, both the width and the height drag end as a release does. Left unsaved,
the dragged value sat in the binding until the next save of any setting re-pushed
the saved one, so hiding the pane could change the width.

## The release marker and the settings version

A release leaves two signs that it ran, so a later release can tell a player who upgraded from
one who installed it fresh.

- **`SettingsVersion`**, a hidden setting. A load raises a stored value below 1 to 1 and saves
  once; a higher value is kept, so a later release's version survives a return to this one. Its
  initializer stays 0 and `SetDefaults` never touches it: the game writes a key only once it
  differs from the default object's, and from then on rewrites it at every save.
- **`release.json`**, in ModsData: `version` (the format, 1), `first` (the release that first
  wrote it), `last` (the release that loaded last) and `stampBefore` (whether the silhouettes
  stamp existed before the first release that wrote the file ran). `first` and `stampBefore` are
  kept once written, since every later load finds a stamp its own cache wrote; `last` moves at
  every load. A release is the assembly version in three parts, which a later release compares.
  A marker in a later format is left as it is, and one that cannot be read is replaced.

**The order in `OnLoad`.** The marker is read and written first, because the silhouette cache
writes its stamp as it is built. The version is stepped after the settings load and before the
systems are created, so nothing is subscribed to the apply.

**Nothing here stops a load.** A failure is one warning. `FolderUtil` is first touched inside the
marker's guard, since its static constructor creates the folder and can fail. The file is written
through `release.json.tmp`, then `File.Replace`, or `File.Move` when there is no file yet: the
mod runs on net48, where `File.Move` cannot overwrite.

## The remembered view

The view the player picks in the control pane (Cards, List, Grid or Table) is kept in the hidden
setting `AssetMenuViewMode`, so the next session opens in it. Until the player picks one it holds
`""`, and the menu opens in Cards.

- **This session's pick draws first.** The UI's store keeps it, so a pick redraws at once, with
  no round trip. `chooseViewMode` draws that pick, else the stored view, else Cards, and both the
  catalog and the control pane read it, so they cannot disagree. A stored value the UI does not
  know, from a file edited by hand, draws Cards.
- **A pick saves once.** The click sends `SetAssetMenuViewMode`. C# keeps one of the four kinds,
  or `""` for anything else, and saves only when the stored value changes. The binding is
  read/write, like the sort's, so the stored view reaches the UI on its first frame; nothing is
  sent back from an effect, which would answer C#'s own echo.
- **Reset menu forgets it.** It sends `""`, so the next session opens in Cards; the store holds
  Cards for the rest of this one.

## Hand-rolled floating surfaces in Cohtml

The filter rail's dropdown surface (`filterRail.module.scss`, `.menu`) states size
only, because the vanilla `Dropdown` owns its own positioning and painting. A
hand-rolled popover in this engine needs two workarounds that the vanilla control
already carries:

- Anchor by `top` plus a `translateY`, not by `bottom: 100%`. A bottom-anchored
  surface lays out correctly and then refuses to paint its head.
- Put `transform: translateZ(0)` on that head to promote it to its own layer.
  Without it the head's text does not rasterise at all.

Both held on Cohtml 1.64 (game 1.6.0). Cohtml 2.2 (game 1.6.2) lays out flex with a new
algorithm, and the two surfaces the mod builds by hand paint in full, text included, with
neither workaround: `ControlPane`'s `.pickerOptions`, anchored by a fixed `bottom` offset,
and `ChipRow`'s `.picker`, which hangs from `top: 100%`. A surface anchored by `bottom: 100%`
has not been tried on 2.2, so anchor a new one by `top` all the same.

## The card against vanilla

The card's facts come in two tiers. Those in vanilla's tier follow the binder that draws the
same fact in the game's own tooltip (`PrefabUISystem`), and take the label key that binder
passes, so they read as vanilla's in each of the game's languages, with our English as the
fallback. A fact no binder shows, such as stormwater capacity or transport type, is in our tier
under our label. A test holds every fact in vanilla's tier to its binder's exact key, and every
other fact to ours.

Where the card differs from vanilla on purpose:

- **Upkeep is the budget-free figure.** Vanilla scales it by the service's current budget, which
  is city state rather than a fact about the building, and the base figure is the more useful
  reference. Vanilla's upkeep is also a range whose top prices the burned resources at market;
  the card names each resource and its amount under the upkeep instead.
- **A network's cost and upkeep are rounded once, per kilometre.** Vanilla rounds the
  per-cell figure first and multiplies it out after.
  - Upkeep: the card rounds the per-kilometre figure, which is what `NetUtils.GetUpkeepCost`
    charges (¢487/km/mo. where vanilla shows ¢500).
  - Cost: the card adds each auxiliary network's share before rounding. Vanilla rounds a cell's
    own cost before multiplying by 125, and truncates each share on its own, so a cell cost of
    12.4 reads ¢1,550/km on the card and ¢1,500 in vanilla.

  So a network whose per-cell cost or upkeep rounds to nothing still gets a line on the card,
  where vanilla leaves it off.
- **Power output is one figure**, the top of vanilla's range: vanilla shows the plant's own
  output up to that plus every source that can add to it, as 0–400,000 for an incinerator. The
  table's column and sort need one number. A network whose sub-objects hold a power plant,
  without one owning the network, shows no output or voltage; vanilla sums its sub-objects'.
- **A telecom facility's capacity keeps its decimal**; vanilla rounds it up.
- **Nothing is drawn for nothing.** A percentage effect that rounds to zero draws no line, where
  vanilla binds every one but `CriminalMonitorProbability`, zeros included. A transformer with
  no capacity draws no capacity line, where vanilla binds a zero.
- **Effect numbers are invariant**, beside English labels, so a comma-decimal language reads
  "1.5" in an effect line beside "1,5" elsewhere on the card. This waits on the translation
  work in [issue #98](https://github.com/gerbal/cs2-better-building-menu/issues/98).
- **Some labels stay ours.** "Voltage"; "Water pipes", where the game's "Pipes" would sit beside
  a road's own "Carries" line; a zone's upkeep, which its renters pay, where the game's
  `Properties.UPKEEP` names what the city pays to run a building; helicopters and purification,
  each one fact for several of vanilla's lines (`MEDICAL_`, `FIRE_` and
  `POLICE_HELICOPTER_COUNT`; `WATER_` and `SEWAGE_PURIFICATION_RATE`); and the headline
  capacity, which vanilla names per service (`PATIENT_CAPACITY`, `STUDENT_CAPACITY` and so on)
  where the card draws one line with a unit. The table's columns and range filters keep our
  cost and upkeep labels, which are shorter.
- **A network's cost takes the building's key**, `Properties.CONSTRUCTION_COST`. The key its
  binder passes, `Common.ASSET_CONSTRUCTION_COST`, is in no locale, so it would read "Cost" in
  every language.
- **Transport stops are one line per kind**, where vanilla draws one map of them.
- **An upgrade with both a pollution level and a pollution change** shows two lines under the
  same name, as vanilla's does; vanilla tells the change apart with an icon, which the card
  does not draw.

## Labels in the game's words

Where the game already has a word for what a label names, the label reads the game's word, so
it appears in each of the game's languages without a translation of ours: category and
subcategory names (the editor's `Editor.ASSET_CATEGORY_TITLE`, the toolbar's `Services.NAME` and
`SubServices.NAME`), the "All" tab and chip, themes (`Assets.THEME`), the school levels and the
building roles. `GameLocaleKeys` and `CatalogIndex.SchoolTierPrefabs` hold the keys. Our English
is the fallback, and a modded theme, which has no key, keeps its prefab name.

- **A key is used only where it names the same thing, in every language.** Each is read out of
  the game's `Locale.cok` in all twelve of its languages before it is added. So some ids keep
  ours although the game has a word nearby: Park and Lights; Fences, which the game leaves
  English in German; and Foliage, which leaves out the rocks and spawners the Trees category
  holds. Ids with no counterpart keep ours too, among them Networks, Pipes, Power Lines, Transit
  Lines, Seaways, the Misc groups and Rocks & Miscellaneous.
- **Roles take a building's name.** A role reads the name of the plain building it is built
  around, as a school level does, or the toolbar tab it sits under when it has no one typical
  building. No two roles may share a name in any language, or a filter would offer the same word
  twice. The Role filter orders its options by
  id, so outside English they are not alphabetical by what they say.
- **Density tiers keep ours.** The game has no word for a tier alone. Its zone names are whole
  phrases, the zone type, the tier and, for residential and commercial zones, the region, and the
  region sits somewhere different in each language, so cutting it out leaves fragments behind. A tier
  also spans residential, commercial and office zones, which no one zone name does. So the tiers
  are the mod's own strings, `Tooltip.LABEL[BetterBuildingMenu.Zone<Tier>]` in `Locale.json`
  ([issue #99](https://github.com/gerbal/cs2-better-building-menu/issues/99)). Only the heading
  and the tab's label are translated: a density tab and the query match on
  `BuildingCatalogLabels.DensityTierKey`, which is the English and the same in every language.

## What Roads gathers

Roads is the menu for every network you lay (`NetworkMenuExtension`): it also lists the ones the
game files elsewhere, behind its own tabs, without taking them out of their own menus. Stops,
routes, waterways, power lines and pipes stay where the game puts them, as does anything in
Electricity or Water & Sewage (the dam).

1.7.0 moved Pathways, Bicycle Paths & Quays and Piers & Quays from Landscaping into Roads, so the
game now lists every path itself; the tab BBM drew to gather them (paths, piers, path bridges and
path quays shared one Paths tab) had nothing left in it and is gone. What Roads still gathers, as
of 1.7.0, and the tab each gets:

- **Ports**: what the game files under Transportation's Ship, port roads and the port quay.
- **Transit lanes**: the roads in Transportation's bus category.
- **Any other road**: the tab of the game category it is filed under, with the game's name and
  icon. Park Adventures' park paths and Service Vehicle Road read Park Infrastructure, from Parks
  & Recreation; a mod's tram road reads Tram. By subcategory each was a tab named "Roads" inside
  Roads (cm-8bh7), which is why no gathered tab takes the roads' own subcategory.
- **Any other net**: its subcategory's tab. Train, tram and subway tracks share one Tracks tab;
  a mod's quay, pier, path bridge or lane filed outside Roads gets Quays, Piers, Path bridges
  or Net Lanes.

Arming a gathered net keeps the player in Roads (cm-54m3). Every frame an asset is armed, the
game's toolbar (`ToolbarUISystem.SelectAsset`) moves to the asset's own menu unless the selected
category is its group or one of its additional groups (`UIAdditionalGroupElement`). Arming a
transit lane from Roads therefore moved the toolbar, and the asset menu after it, to
Transportation, and a park path to Parks & Recreation. While BBM has armed an asset the open
menu lists from another menu, `ArmedMenuPin` makes every category of the open menu one of its
additional groups, so the toolbar, its highlight and its Theme and Pack rows stay put. Only the
asset's side is written: a category lists its assets from its own `UIGroupElement` buffer, which
is left alone, so no vanilla menu shows anything new. Exactly what was added is taken back when
the asset is no longer armed (a prefab or tool change), leaving an empty buffer on a net that had
none, which matches nothing. Home is decided as the toolbar decides it, from the entity of
`UIObjectData.m_Group`'s menu, never from the catalog's menu name, which for an asset two menus
list is whichever the index walk read last. Search everything has no open menu and pins nothing.
Because the toolbar keeps the Roads category, it also remembers the net as that category's last
asset (`m_LastSelectedAssets`), so clicking Roads on the toolbar later re-arms the transit lane or
park path the player last took from Roads, as it re-arms the last road; before, it was remembered
under its own menu.

A net no menu offers is not gathered, and draws no tab. The game has no word for BBM's own tab
ids, so the strip and the chip name them from the mod's locale: `Networks_<subcategory>` for a
subcategory's tab, `Ports` and `TransitLanes` for those two, after the game's own keys.

## Transit tiers

The Transportation menu files every mode's assets under one service, so a mode's tab holds its
track, its stations, its stops, the depot that runs its vehicles and its freight terminal. Under
each tab they are split by what each one is for, in the order a mode is built: the way it runs on,
Stations, Stops, Depots, Cargo Stations, then the lines and anything else by subcategory
(`BuildingCatalogGrouping.MenuCategoryTierKey`, `TransitTierLabel`).

- **The split reads the game's components, not names.** `TransitRole` files a station by
  `TransportStationData`, a depot by `TransportDepotData` and a stop by `TransportStopData`, and the
  role is offered in the Role filter and grouping. A mode's way is a network, filed by its own
  subcategory: Train, Tram and Subway's tracks, Road's public transport lanes, Ship's seaways. It
  takes no role, so the Roads menu, which gathers every track, gains no Role grouping.
- **Passengers before freight, a station before a depot.** A cargo station carries
  `CargoTransportStationData`; one that also carries `PublicTransportStationData` takes passengers
  and files with the stations. A building that is both station and depot is found where passengers
  board.
- **Only a passenger line's stop is a stop.** The game authors mailboxes, parking spaces and an
  industry's work stops with `TransportStopData` too, for post, cars and freight; a stop counts only
  for a passenger mode a line runs on (bus, train, taxi, tram, ship, ferry, helicopter, airplane,
  subway). A depot is held to the same modes: the space center's depot launches rockets, so it keeps
  the stations' place rather than reading as a depot.
- **A service role wins.** Transit is resolved only when no service component names the building,
  and has no figure of its own, so Capacity is unchanged; a depot's vehicles stay a fact.
- **One heading per key.** The key is the tier, never the entry, so two entries under one key read
  one heading; a way's key also carries its subcategory, so lanes and tracks never share one. A Transportation building with no transit component files with the stations, and a
  stop with no role with the stops. Stations, Depots and Cargo Stations are our English, as the
  density tiers are (see "Labels in the game's words"); a way and Stops read the subcategory's
  label.
- **The groupings are the player's, per tab.** Beside Group by, a second picker sets the level
  under its groups (`BuildingCatalogQuery.ThenBy`; `BuildingCatalogGrouping.Find(groupBy, thenBy)`).
  Both picks are kept per tab in `AssetMenuState.Picks` (a menu's All, each category, strip tab and
  school tier), so a grouping only changes where the player changed it (owner, 2026-10-22); Reset
  menu clears every tab of the menu. The second picker lists each dimension once, plus None. C#
  resolves it (`EffectiveThenBy`): the tab's pick where the menu offers it and it is not the first
  level, else the tab's default (`CatalogView.MenuDefaultThenBy`), judged on what the tab shows:
  Roads reads by Type, or by Vehicle in a tab Vehicle splits (Parking); every other menu by the tier
  kind (Density, Role, Development, Progression) whose sub-headings most of its buildings draw
  under, counted as the grid draws them; None where none would draw. In transit Role is the transit
  split, tracks headed by their way. Parking's lone-branch fold runs under Category whatever is
  beneath. Every group of a headed level heads, one building's included: left bare, Vesuvius Place
  read as part of the milestone before it.

## Opening a menu

An open draws about a screen of cards and grows from there, because Cohtml's cost is per element
drawn: React's render, then the engine's attribute writes, then garbage collection, all grow with
the cards built, and most of a long menu sits below the fold.

- **The window starts at one step.** `BuildingCatalogQuery.DefaultLimit` and `WindowStep` (40,
  generated into the UI as `CATALOG_WINDOW_STEP`). A menu taller than the first step, or a denser
  view, fills itself a step at a time while its last row ends inside the visible area
  (`shouldFillViewport`); below that, scrolling loads the rest as before. It grows only once the
  same short rows are seen again two frames later (`confirmFill`): the first frame's layout is not
  the real one. A grouped view's rows end about 100 px higher on that frame than on the next, before
  the room for their headings shows, so list view used to fetch a second page on every open of
  Transportation (40 → 59) and Landscaping (40 → 80) that the menu had no room for.
- **A step draws only the new cards.** Each page arrives as fresh objects, so `useCatalogWindow`
  hands back the previous object for every row whose content is unchanged (`stableEntries`), and the
  list cards, grid tiles and table rows are memoised on it. Without that, every step redrew every card
  above it.
- **The panel is built once.** The game unmounts its asset-menu slot whenever a menu closes, so a
  menu drawn inside it rebuilt the header, strip, pane, filters and catalog and resubscribed every
  binding on each open. `KeptAssetMenu` is appended to `Game` instead and renders the menu into an
  element of its own; the slot (`AssetMenuSlot`) only publishes where it is, and the kept element is
  moved into it while it exists and is out of the document while it does not. Hidden, the menu is
  still mounted, so whatever measures, polls or patches the page waits for `useAssetMenuShown`:
  the load-more poll, the scroll anchor, vanilla's layout patches, a drag in progress, and other
  mods' tab-bar buttons. Each open starts at the top unless a placed building's anchor is pending,
  as a freshly built menu did. A render error in the kept menu makes the slot draw vanilla's grid,
  as the slot's own boundary would. The list's scroll box is the nearest element that overflows and
  can scroll (`canScroll`): after a longer list, Scrollable's overflow-hidden wrapper shrinks to a
  short one while its scrollbar thumb keeps the old size and hangs 10 px out, and taking the wrapper
  for the scroll box left a short list unfilled. Measured 2026-10-20 (AZ testbed, 1080p): opens 15–20% faster
  when switching menus and 25–35% faster when reopening the same one; what remains is the page C#
  sends again, about 45 ms of engine layout for the reattached panel, and the game's own work. The
  hidden panel holds what it last showed until the next open: 300–900 elements and up to 1.4 MB of
  JS heap at a menu's first window, about 4,000 elements and 9 MB for Roads scrolled to its end.
- **Every menu is kept built.** One kept panel per toolbar menu, built the first time C# answers an
  open of it, so a switch shows a built panel as a reopen does: switches went from 66–105 ms to
  41–51 ms (2026-10-20), cold first visits 85 → 92 ms median, the UI's JS heap 16 → 46 MB with all
  15 built (flat over 480 opens; the owner judged the memory worth it). Every panel freezes when a
  menu opens or closes, and the opened menu's thaws when C# answers; which one the slot shows
  meanwhile is `domain/menu/keptMenus` (never another menu's panel under this menu's button; a panel
  frozen in another view or grouping waits for C#, or it would rebuild its catalog on screen; only a
  page naming the opened menu, or none, answers an open, credited to the slot as soon as the store
  changes, or a late page thaws the wrong panel). A frozen
  panel does no work because everything inside the menu reads bindings through `bindings/panelValue`'s
  `useValue` and the view store through `usePanelStore`, which hold still while frozen. That
  `useValue` copies cs2/api's (`domain/bindingValue`, read from the game's bundle): a version built
  on `useSyncExternalStore` re-rendered synchronously and on equal values, which loaded twice per
  scroll and left a short list unfilled. `bindingReadContract.test` keeps the game's hook out of the
  menu.
- **The menu opens in the frame the player clicks.** C# clears `OwnsCurrentMenu` on every close and
  sets it again only when it hears the next selection, a frame after the game has mounted its own
  asset menu; until then vanilla's grid was built and drawn for a frame. C# now publishes the menus it
  would take over (`OwnedAssetMenus`, `MenuRouting.OwnedMenus`, the complement of `ShouldYield`), and
  `AssetMenuTakeover` decides in the click frame (`domain/menu/menuOwnership`). A menu is taken over
  early only when it was selected while C# listed it (`MenuClaim`, tracked from the bindings in
  `extensions/menuClaim.ts`): C# hears a selection only when it changes, so a menu already open when it
  joins the list, or when the UI first looked, waits for C# as before. The kept menu joins the slot
  at once when its page is that menu's opening view (`BuildingCatalogPage.Menu`,
  `AssetMenuState.OpeningMenu`: no category, tab or tier), and otherwise when C#'s answer arrives,
  so an open from closed never shows another menu's page; a switch with the menu up stays joined
  through the round trip, as before. A close keeps the scope bindings (only the kept menu reads them),
  so a reopen's strip is there in the click frame. Measured 2026-10-20 against the kept panel alone
  (AZ testbed, 1080p, 3 reps): reopens 33–68% faster (36–43 ms, vanilla 30–50), table switches
  20–57% faster, grid switches −29% to +10% (an icon-heavy menu now does its work in one longer
  frame instead of two); vanilla's grid, laid out on every open before, never appears.
- **The table draws a screen of rows.** Its 92 rem rows show four or five of a page's 40, and drawing
  the rest cost about 55 ms of DOM and layout per open. `useCatalogWindow` draws the rows that fit the
  catalog's height and two more (`rowsThatFit`), grows a screen at a time from the page before asking
  C# for the next step (`nextGrowth`), always draws a row the menu returns to (`drawnCount`), and goes
  back to a screen when hidden. The table's group headings and counts still come from the whole page
  (`takeRows` cuts the flattened lines), so none appears mid-scroll. Grid, list and cards show most of
  a page and draw all of it.
- **Every menu the game selects is followed.** `VanillaMenuSelected` applies each selection the
  watcher sends, however soon after the last; the watcher only filters a repeat of the same menu.
  A guard once dropped a different menu arriving within two frames of an applied one, taken for
  the game re-asserting an armed prefab's menu. Opening a menu stopped arming anything (84a2a198),
  which removed that echo, and the guard then dropped real clicks instead: two toolbar buttons
  pressed a frame or two apart, easy on a slow frame, left the game on the second menu (its
  highlight, Theme and Pack rows) and the asset menu on the first, with nothing to put them back
  together (cm-3h8l). A cross-menu selection is never discarded: even an echo means the game's
  selection really moved, and following it keeps the toolbar and the asset menu on one menu.
  Arming a net Roads gathers no longer moves it at all (see What Roads gathers).
- **Projections are built during the load.** At `OnGameLoadingComplete` the UI system projects
  every menu into the adapter's snapshot cache (`BuildingCatalogAdapter.Prewarm`), so no menu's
  first open pays for it. The cache is keyed on the toolbar's theme and pack selection, and survives
  unlocks and uniques built or bulldozed, whose state is patched into the cached rows.

## The strip's tabs stay while the player types

Which tabs a row draws (vanilla categories, a category's branches, density tiers, school levels,
the fallback strip and its axis) is decided over the menu before the search and the metric
ranges (`CatalogView.OpenMenu`). Each tab's count is taken after them, so a tab they empty reads
0. Decided over the narrowed list, a search or range that left one tab hid the row, as a row of
one is not a choice. With a tab picked, the list then went empty with no tab left to click, not
even All, and the empty-state line blamed the search or range for matches that sat one tab over
(cm-1v2t). The C# lists every category the open menu holds, at 0 where it is emptied, and the UI
draws a category tab by whether it is listed, not by its count. A category the menu holds nothing
under is still left out. Tab order and icons come from the open menu too, so a tab does not move
or change its picture under the cursor. With no menu open the strip draws nothing and the open
menu is the whole catalog, so there the tabs still come from the narrowed list: keeping the
shape there grouped every branch in the game on each keystroke of a search.

The Group by picker follows the same rule. Which dimensions it offers is judged over the open
menu (`CatalogView.GroupDimensions`), and the menu's default second level over the tab picked
before the search and ranges (`MenuDefaultThenBy`). Judged over the narrowed list, Electricity
with Capacity at most 5,000 left three solar plants in one branch, so Development was no longer
offered, the page fell to None and lost its headings, and the picker read None until the range
was cleared (cm-smhy). Now a narrowed page keeps its grouping, with fewer headings where fewer
groups are left. Search everything keeps judging its picker over its matches, for the reason
above.

## Newly unlocked marks

When a milestone or the development tree unlocks an asset, the game puts `UIHighlight` on the
asset, its category and its menu. Its toolbar draws a green corner pip on each, and drops the
asset's pip once the player's category selection leaves that category.

The asset menu shows a menu whole rather than selecting categories in it. Opening a menu
therefore counts as seeing all of it, and `ClearVanillaMenuHighlights` removes the game's
marks under it. That way the toolbar button stops pipping a menu the player has opened.

Removing them used to lose them: nothing in the asset menu said what had just unlocked. The
cleared assets are now handed to `UnlockMarks`, which keeps them for the rest of the visit.
An unlock that lands while the menu is open is collected the same way, on the frame after the
index moves: the game adds its highlights through the end-frame barrier, so they are not there
in the unlock's own frame (`UnlockHighlightWatch`).
They retire when the player leaves the menu, by closing it or opening another. That is when
vanilla would have dropped them, since the asset menu always opens a menu on its All view.

`AssetMenuNewUnlocks` carries the marked prefab ids. `AssetMenuNewUnlockCategories` carries the
shown menu's categories that hold one. `AssetMenuNewUnlockTabs` carries its school-level, branch
and density tabs that hold one: no category id names those, and which tab holds an asset is
decided per refresh, so `CatalogView.TabsHolding` answers it from the view, matching each tab as
the query does once it is chosen.

Every view draws the game's own `UnlockHighlightBadge` on a marked asset's picture: grid, list,
cards and table, and the strip's category, school-level and branch tabs. Two reasons for using the component rather
than a copy:

- The game's "Unlock highlights" interface option hides ours as it hides its own.
- A game update that restyles the pip restyles ours.

`new-mark` in `base.scss` scales the pip to a quarter of its picture, at least 8rem. The game's
fixed 16rem would bury a 24rem row icon. It sets only longhands, because the badge's
`border-top` shorthand is what carries its colour.

The marks live in memory only. A load starts with none, as a game's highlights that were never
looked at are the game's to keep.

## Packs the game's row cannot reach

The rail's Content group offers the creator packs the game's own Pack row cannot reach, and no
others (cm-q7a2). This partly reverses 73afbab0, which dropped every pack from the rail on the
grounds that the row in the tool-options panel, on screen while the asset menu is open, already
holds them, and that the row "is not so scoped" as `ToolbarUISystem.BindPacks`. That was wrong:
the panel row IS `BindPacks`. It reads only the toolbar's selected category (`m_SelectedAssetCategoryBinding`,
decompile :675), and writes nothing at all when packs plus the Base game and Mods toggles come to
fewer than two (:714). Read live in Zones with the toolbar on Residential (17028), the row listed
16 packs; Commercial (`ZonesCommercial`, 17024) lists 7, among them HotelsAndMotels and PDO23 Beach Pack, which
Residential lacks. The asset menu shows the whole menu, so with the rail offering no packs those
two were reachable from nowhere. 73afbab0's complaint stands for the packs the row does list: a
second control for them, a few hundred pixels from the first, is what it removed, and they stay
out of the rail.

How it works:

- The UI forwards `toolbar.assetPacks`, the row as drawn, by its entity indices
  (`SetToolbarPackRow`). It is forwarded rather than transcribed because the game rebinds it
  itself on every category, pack and unlock change (`Apply` :918-924, :211-221), and a copy of
  BindPacks would drift. The row is not part of the toolbar selection: it decides which options
  the rail offers, never which rows a menu projects, so it bumps no selection version and stays
  out of the snapshot key, and a changed row is one debounced refresh.
- The pack directory is every `AssetPackData` prefab, the set the game's `m_AssetPackQuery`
  (:146) reads, with the live entity version the game's selection needs and the label the row's
  own button tooltip shows, `Assets.NAME[name]` (split identifier when a mod pack has none).
- A pack is offered when something in view carries it or it is selected (held open, so it can be
  unticked), the directory knows it, and the row does not list it. A click writes the game's own
  selection through the same route the row uses, so the two controls are one piece of state. A
  pack ticked in the rail stays ticked when arming an asset moves the toolbar to its category
  (`SelectAsset` :843-855); if that category's row lists it, the option moves to the row, ticked.
  A vanilla menu or category click clears it, as it clears the row (:769, :802).
- A DLC option is offered only where no pack speaks for it, and now only a pack the directory
  knows counts. A DLC whose pack sits only in another category is reachable as that pack, where
  before it was reachable neither way. Base game and a selected DLC are held open while ticked,
  as Mods already was.
- The Content group is counted without the Content axis. All its arms (packs, Base game, Mods,
  DlcIds) are applied in the projection, upstream of `InScope`, which cannot undo them; counted
  over what one tick left, the group offered only that tick, and a second DLC or pack could not
  be added. With any arm ticked it is counted over the menu's projection with only its themes,
  the one the menu had before the first tick, so it is usually a cache hit. The tab icons read
  the same set.
- Themes AND over the whole Content axis, and the Content half is the pack rule alone
  (`PassesPacks`). Checking it with the full `IsVisible` on a selection with the themes taken out
  ran the theme rule again with no theme selected, so any tick hid every themed asset: Chicago
  Region Pack showed Chicago Office alone, and Base game and Mods lost the North American zones
  (cm-4au1). The theme half follows `FilterByThemes`, which has no early out: only a wholly empty
  selection, the toolbar not yet read, filters nothing. With no theme selected and a Content tick,
  which vanilla's own toggles cannot reach, the Content group's counts still include themed
  assets the view hides.
- The group reports `Narrowing` when a pack or a DLC is ticked in it: the game's row draws
  neither, so the rail's badge and the chips are the only place the player sees what narrows the
  view. Base game or Mods alone stay unmarked only where the row draws them lit, and it draws each
  only beside a pack and only where the toolbar category holds such assets (`hasVanillaAssets`,
  `hasModAssets`). The rail offers both wherever the whole menu does, so a tick on a category
  with no pack, or none of that kind, narrows as a pack tick does. While Content narrows, Clear
  filters and Reset menu also reset the game's packs and both toggles, guarded as any Content
  toggle is, or they would leave a pack chip standing. A rail write the bindings have not shown
  counts as narrowing: the facets that would say so arrive with those bindings, or Reset right
  after a first tick would leave it ticked.
- A rail write builds on the rail's last write until the toolbar's bindings show it. They arrive
  a frame or more after the write, so a second quick tick built from them would hand the setter
  the state from before the first, undoing it. A write the bindings show settles it and every
  older one. The game applies them in order, so the state from before the oldest settles none,
  and a state two writes share (tick B, untick B) is the older one's. A state that is none of
  them means the game's own row wrote Content, and the bindings win. The writes still in flight
  a second after the newest are dropped, since the game can rewrite its pack list in place
  without its binding pushing (see `domain/filters/contentWrites`). Matching is by state, as the
  bindings carry no write id: a row write inside that second equal to an older rail write still
  in flight is taken for it, and the next rail tick builds on the rail's newest write instead.
- A row change redraws only an open menu. The watcher forwards the row from every vanilla
  category click, BBM's menu open or not; a closed one reads the stored row when it next opens.

Rejected:

- Moving the toolbar's category to follow BBM's tab, so the row would always match. Vanilla's
  `SelectAssetCategory` clears the packs and both toggles (:798-804) and arms the category's
  remembered or first unlocked asset (:808-819); every tab click would drop the filter and arm
  something.
- Every pack in the rail. It restates the row, which is what 73afbab0 removed.
- A DLC standing in for its pack. Mod packs have no DLC, and an asset in a mod pack is not a mod
  asset (`IsModAsset` :1092), so only the pack filter reaches it: exactly the case read live.

Residuals, not changed here:

- A Content write (a pack, Base game, Mods, Clear filters) while a card BBM armed is armed swapped
  or disarmed it; fixed since, see "A card kept through a Content write" below (cm-tzku).
- A partly packed DLC's pack-less assets answer only to the Base game toggle
  (`IsMatchingPack` :1125-1132), as in vanilla.
- The Theme row has the same shape: it is drawn only where the selected category holds a themed
  asset, while a selected theme narrows the whole view. No vanilla menu is known where this bites.

## Packs kept while a card the pack rule cannot match is armed

With a pack ticked and Base game unticked, arming a base-game card emptied the packs. BBM shows
such a card beside a pack through its own DLC arm, which the game cannot see: tick Hotels and a
pack-less DLC, arm a DLC card, and Hotels is gone though the player removed nothing (cm-cncl).
Read live: Chicago Region Pack ticked, NA Residential Low armed through BBM, packs `[]`, and
Zones went from the six Chicago members to all 148.

When BBM arms a card, and again every frame the armed asset is not the toolbar's `selectedAsset`
(`ToolbarUISystem.OnUpdate` :188-199), the game runs `SelectAsset` on it (see "The toolbar's
selection names BBM's card"). `SelectAsset` keeps the packs only if `IsMatchingPack` (:1111-1155) passes the
asset, and an asset with no `AssetPackElement` buffer passes only with Base game ticked;
otherwise `FilterPacksByAsset` (:1454-1486) cuts the list to the real packs the asset carries,
which for a base-game asset is none. It empties the game's own list in place, and
`GetterValueBinding` compares by reference, so the UI would hear of it only when the binding is
resubscribed or replaced. Around its own arm through the toolbar's `SelectAsset` (a card with a
toolbar home), BBM reads the packs and themes before and after it, and pushes a list the game
rewrote in place (`TriggerUpdate`), so the game's row, the rail and the catalog follow it at once
(`GameToolbarSelection`, `InPlaceRewrite`). An arm that falls back to the `ToolSystem` (no
toolbar category, or `SelectAsset` missing after a game update) leaves the rewrite to
`OnUpdate`'s per-frame `SelectAsset(updateTool: false)`, which nothing pushes.

`ArmedPackPin`: before arming, such a card gets an `AssetPackElement` naming itself. It is not a
pack (no `AssetPackData`), and `IsMatchingPack` passes an asset whose buffer names no real pack
(`return !flag2`), so the game keeps the packs. The marker is on the card BBM armed exactly while
it is armed and the pin applies to the current selection: a frame stage reconciles it, and the
rail lifts it just before its own Content writes and puts it back just after them, in the same
handler (see the next section). A marker decided once and kept for the whole arm
went wrong when the selection moved under it: untick the pack (the game re-arms the same card),
tick Base game, and the marked card failed `IsMatchingPack` where an unmarked one passes, so the
game swapped it. Releasing is always safe, since wherever the pin does not apply the unmarked card
already keeps the packs. A load and `OnDestroy` take it back too. Only `ToolbarUISystem` reads the
buffer in Game.dll. The indexer drops an entry naming the asset itself, so a reindex while armed
still reads it as pack-less.

- A self entry, not an empty buffer: an empty buffer is real game data (`AssetPackItem` can leave
  one), so the indexer and the release could not tell it from ours.
- Prevented, not held and restored: a held copy would leave the game at `[]`, so the next Base
  game or Mods write would start from it, and writing the packs back while armed re-arms
  something (the setters start from the stale binding).
- Not for a mod asset: `IsModAsset` (:1092) reads an entry whose entity carries
  `ModPrerequisiteData` as a mod pack, which a self entry on a mod asset is.
- `ArmedPackPinTests` transcribes `IsMatchingPack` and the pack branch of `SelectAsset`, and checks
  over every pack, toggle, mod and buffer combination that the pin applies exactly where a self
  entry turns a drop into a keep. Re-read :1111-1155 after a game update: if the `!flag2` branch
  changes, the marker stops matching and the drop comes back.

Residuals:

- A card in a real pack that is not ticked, shown only through a DLC tick, still rewrites the packs
  to its own: a real pack sets `flag2`, and a self entry cannot undo that. Where BBM armed it
  through the toolbar's `SelectAsset` the rewrite is pushed, so the rail and the game's row show
  the pack it leaves ticked.
- While marked, the card is not a base-game asset to the reads that only ask whether a buffer
  exists. `FilterByPacks` (:1592-1636) leaves it out of the setters' re-arm pick
  (`GetFirstUnlockedItem`, `GetClosestAssetInPacks`), which matters only for the game's own Pack
  row, since the rail lifts the marker for its writes. `GetAssetSourcesInCategory` (:1553)
  stops counting it as base-game, and when an `Apply` that changes the category runs while it is
  marked, a category whose only base-game card it is can lose the Base game button, and with one
  pack the whole row (`BindPacks` :713-714), which BBM reads to decide what the rail offers. It
  stays so until the next pack or category change. No such category exists in the current game
  (Game.dll of 2026-12-02) with the free packs (cm-wmpq, 2026-12-07): joining every toolbar
  category's assets to their packs,
  each category that lists a pack holds either no base-game asset or at least two, so the marked
  card is never the one that keeps Base game on the row. The Content writes cannot reach it either,
  since the rail lifts the marker before the game recounts. Not checked with paid DLC loaded
  (`--no-steam` loads none).
- Arms BBM did not make (the vanilla toolbar, the picker) follow the game's rule, as before.
- A third-party mod reading `AssetPackElement` sees the self entry while the card is armed.

## A card kept through a Content write

A Content write from the rail (a pack, Base game, Mods, Clear filters) while a card BBM armed was
armed swapped it for another card or disarmed it (cm-tzku), where vanilla keeps a card the new
selection still passes. The game's setters (:592-664) re-arm from the toolbar's `selectedAsset`
binding. Base game and Mods keep its asset if `IsMatchingPack` passes it and otherwise arm the
open category's first unlocked asset (`GetFirstUnlockedItem`); a pack write keeps it likewise and
otherwise arms the category's first asset in the packs (`GetClosestAssetInPacks` :1264). `Apply`
arms the result (`updateTool` is true off the gamepad). An arm through the `ToolSystem` never
writes that binding (`Apply` does only with `updateTool`, :898-901), so the setters judged whatever
it last held: nothing, and they armed the category's first card, or a card the player picked long
before. BBM now arms through the toolbar's `SelectAsset` (see "The toolbar's selection names BBM's
card"), which leaves a stale binding to a fallback arm, but the guard below covers both.

The rail now wraps the game's trigger in two of ours, all in one handler, so the game's next
frame sees the outcome:

- `GuardToolbarContentToggle`, just before, carries the packs and both toggles the write leaves,
  from `contentAfterToggle`, which also builds the trigger's own argument, so the two cannot
  disagree. BBM takes that selection at once: the watcher forwards the game's only once its
  bindings reach the UI, a frame or more later. It remembers the card BBM had armed, and lifts the
  pack pin for the write, which must judge and count the card as it is (`IsMatchingPack` on the
  binding's asset, and `GetAssetSourcesInCategory` in `Apply` when the packs change). The pin comes
  off first, before the selection's catalog refresh, which a throw would otherwise leave it on.
- `SettleToolbarContentToggle`, just after, re-arms the card through BBM's own arm, pins included,
  where the write took it and `ContentToggleGuard.KeepsCard` holds: the Content axis still shows
  it, and arming it keeps the packs (`IsMatchingPack` passes it, `ArmedPackPin` marks it, or
  `FilterPacksByAsset`'s cut to the card's own real packs leaves exactly the packs already ticked,
  as for a pack-less card shown through a DLC tick when Mods is ticked beside it). The
  Content options alone (`ContentHalfVisible`), not the themes: the write leaves them alone, arming
  the card makes the game select its theme. BBM's copy of the themes can also be stale:
  `FilterThemesByAsset` edits the game's list in place, and the binding, comparing by reference,
  does not push it. BBM pushes it around its own arm through the toolbar's `SelectAsset`, but not
  after an arm BBM did not make or one that fell back to the `ToolSystem`. Judged with the themes, EU
  Residential Low armed under a stale North American theme was dropped by ticking Mods beside
  Base game.
  Otherwise it disarms: vanilla would judge the card itself there and arm its category's first
  asset, but the game's pick here comes from the stale binding, which can be a road the player
  chose in the vanilla toolbar long before, armed under the building menu. Then it puts the pin
  back on whatever card BBM has armed, before the game's next `SelectAsset`. Where the setter
  disarmed and the settle leaves it so, it clears `ActivePrefabId` too: a tool switch raises no
  prefab event, and the grid would keep lighting the card. With the gamepad the write leaves the
  card armed, and a pin put back only at our frame stage could miss the toolbar's next
  `SelectAsset`. The card still armed is then no verdict, since the setters leave the tool alone:
  one the rail no longer shows is disarmed rather than left armed and hidden. One it still shows
  stays where the toolbar's `selectedAsset` names it, since nothing re-selects it and so nothing
  cuts the packs; where the binding names another asset (a fallback arm), the per-frame
  `SelectAsset` would cut them, and the card is judged as one the write took.

The guard keeps the menu open through every tool change the setters make, the default tool where
they find nothing included: `OnToolChanged` read that one as the player's Escape and closed the
menu. The watcher's later copy of the selection is the same one, and `SetVanillaToolbarSelection`
drops it rather than rebuild the catalog. The frame stage still settles a guard the settle never
reached.

- After the write, not instead of it. The binding now names BBM's card (next section), so the
  setters judge the card itself, but the rail's view (DLC included) is not the game's pack rule,
  and the pin is lifted for the write.
- The pin lifted for the write, not reconciled against the new selection before it. Reconciled
  first, a marked card the binding already names passed the setters' `IsMatchingPack` while the
  rail hid it, so the game kept a card vanilla swaps, and `Apply`'s recount saw the card as packed
  and could take Base game off the game's Pack row.
- Only BBM's card. One armed in vanilla's own UI has a current binding, so the setters already
  keep or swap it as vanilla does.
- `ArmedPackPinTests` checks over every pack, toggle, mod and buffer combination that a card
  `KeepsCard` keeps is one the game's `SelectAsset` keeps the packs for.

Residuals:

- Between the game's trigger and our settle, the game's pick is armed for the rest of that
  handler. Nothing draws it: the infoview a tool brings is set at the tool update
  (`ToolSystem.ToolUpdate`), after the settle. What runs at once does: the Object, Net, Area and
  Route tools raise `ToolSystem.EventPrefabChanged` from their prefab setters (the Zone and
  Terrain tools raise none), and `ToolSystem.activeTool` raises `EventToolChanged` where the tool
  changes. Every subscriber hears a pick the player never made, then its undoing: the game's own
  (`ToolUISystem` for both events; `UpgradeMenuUISystem`, `LeisureDistrictEconomyUISystem`, and
  `SelectedInfoUISystem` with its sections for the tool event), BBM, and other mods. `Apply` also
  writes the pick into `m_LastSelectedAssets` for its category (see the next residual).
- Where the card goes, nothing stays armed, where vanilla would arm the category's first asset.
  BBM's grid is the menu the player is looking at, and the game's category need not be its tab.
  The toolbar's `m_LastSelectedAssets` still names the setter's pick for that category, so
  reopening it in the toolbar arms the pick, as vanilla does with its own last pick.

## The toolbar's selection names BBM's card

The game's own Theme and Pack rows, with Base game and Mods, sit in the tool-options bank BBM
keeps on screen, and call the same setters as the rail, unguarded. They judged the toolbar's
`selectedAsset`, which a bare `ToolSystem.ActivatePrefabTool` never writes, so they swapped
BBM's card for whatever it last held (cm-bxvx). Live, before the fix: EU Residential Medium armed
through BBM, the binding still on EU Residential Low from an earlier pick, and the game's Mods
button armed EU Residential Low, while BBM's grid kept lighting Medium. The same stale binding is
what the toolbar's unlock path (`OnUpdate` :205-216) re-arms when nothing is armed (cm-x256).

- BBM arms a card with a toolbar home through the toolbar's own private `SelectAsset(entity,
  updateTool: true)`, which is what the toolbar's asset click does (`GameToolbarSelection`).
  The binding, `m_LastSelectedAssets`, the menu and category, the themes and packs then match a
  vanilla pick of that card, and the setters keep or swap it as vanilla does. The per-frame
  `SelectAsset` above stops once the binding names the card. An asset with no toolbar category
  (its `UIObjectData.m_Group` is not one) is armed as before: `SelectAsset` would leave the
  toolbar on no menu.
- Where the settle disarms, the binding is set to Null: the menu and category stay, as after a
  vanilla Escape, and neither the setters nor the unlock path re-arm the rejected pick.
- Both members are private. `GameToolbarSelectionTests` fails CI when a game update renames or
  retypes them; at runtime a missing member logs once and falls back to the bare arm.
- `ActivePrefabId` is mirrored from the armed prefab every frame. A swap inside the Zone tool
  raises no event at all (`ZoneToolSystem.TrySetPrefab` only sets its field, and the tool is
  unchanged), so the grid kept lighting a zone the game had replaced.
- An asset BBM did not arm no longer closes the menu when it belongs to the toolbar menu BBM
  stands for (`MenuRouting.ForeignArmLeavesMenu`), filed there or listed there by the game as well
  (`VanillaMenuIndex.IsPlacedIn`): the toolbar keeps that menu, as vanilla's grid does. Before, the game's Base game button in Parks, which arms the category's first park where
  nothing is armed, set BBM's open state false while the menu stayed drawn, and catalog refreshes
  stopped until the next menu select.
- Not wrapping the game's four triggers in the guard and settle: that means replacing the game's
  binding callbacks. With the selection current, those buttons already do what vanilla does.
