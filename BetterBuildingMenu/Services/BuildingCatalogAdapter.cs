using Colossal.PSI.Common;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Utilities;

using Game.Prefabs;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BetterBuildingMenu.Services
{
	/// <summary>
	/// Projects the indexed prefab records into the asset menu's rows, and caches them per menu.
	/// Deliberately not an ECS query: PrefabIndexingSystem stays the single source of truth for
	/// discovery, categorisation, thumbnails and placement identity.
	/// </summary>
	/// <remarks>
	/// What a view counts over those rows lives beside <see cref="CatalogView"/>: the rail's
	/// groups and the metric bounds in <see cref="CatalogFacets"/>, the fallback strip's tabs in
	/// <see cref="CatalogStripTabs"/>, and the words for an asset's source in ProvenanceLabels.
	/// </remarks>
	public sealed class BuildingCatalogAdapter
	{
		private readonly Func<string, string?> _silhouetteUrl;

		/// <param name="silhouetteUrl">
		/// The blackened copy of a vector icon, or null when it has none. Passed in so that
		/// projecting reads nothing from Mod, whose type initializer needs the running game.
		/// Defaults to no silhouettes.
		/// </param>
		public BuildingCatalogAdapter(Func<string, string?>? silhouetteUrl = null)
		{
			_silhouetteUrl = silhouetteUrl ?? (_ => null);
		}

		/// <summary>
		/// Whether the Content facet would show this asset.
		/// </summary>
		/// <remarks>
		/// Content is one axis over three pieces of state, so its options combine as OR.
		/// The toolbar selection ORs its two arms itself; DlcIds is applied HERE so it
		/// unions with them rather than intersecting them in the query engine.
		/// </remarks>
		internal static bool ContentVisible(
			PrefabIndex prefab,
			VanillaToolbarSelection selection,
			IReadOnlyList<string>? dlcIds)
		{
			// Themes are a DIFFERENT facet and must narrow on their own terms, so they
			// are ANDed before anything else. Only a wholly empty selection (the toolbar
			// unknown, or untouched) filters nothing; otherwise the game's FilterByThemes
			// runs whatever else is ticked, and it has no early out, so an empty theme
			// list hides every themed asset there too.
			if (!selection.IsEmpty && !VanillaToolbarFilter.PassesThemes(prefab.VanillaFacts, selection.SelectedThemes))
			{
				return false;
			}

			return ContentHalfVisible(prefab, selection, dlcIds);
		}

		/// <summary>
		/// <see cref="ContentVisible"/> without the theme rule: what the Content options alone say.
		/// </summary>
		/// <remarks>
		/// For a Content write judging the card BBM armed (cm-tzku). The write leaves the themes
		/// alone, and arming a card makes the game select its theme (FilterThemesByAsset), so they
		/// have no say there. BBM's copy can be stale besides: the game edits that list in place, and
		/// BBM pushes the edit only around its own arm through the toolbar's SelectAsset.
		/// </remarks>
		internal static bool ContentHalfVisible(
			PrefabIndex prefab,
			VanillaToolbarSelection selection,
			IReadOnlyList<string>? dlcIds)
		{
			// IsVisible would run the theme rule again on a selection with the themes taken out, and
			// a themed asset with no theme selected fails it, so any tick hid every themed asset
			// (cm-4au1).
			var content = ContentOnly(selection);
			bool packsChosen = !content.IsEmpty;

			if (dlcIds is not { Count: > 0 })
			{
				return !packsChosen || VanillaToolbarFilter.PassesPacks(prefab.VanillaFacts, content);
			}

			bool matchesDlc = prefab.DlcId.id != GameDlcIds.Invalid
				&& dlcIds.ContainsIgnoreCase(prefab.DlcId.id.ToString(CultureInfo.InvariantCulture));

			// Content is ONE axis, so its options combine as OR. Two of them
			// live in the game's selection, which ORs them itself; the third is
			// ours, and it joins them here rather than intersecting downstream.
			return packsChosen
				? VanillaToolbarFilter.PassesPacks(prefab.VanillaFacts, content) || matchesDlc
				: matchesDlc;
		}

		/// <summary>Just the theme arm, which narrows on its own.</summary>
		private static VanillaToolbarSelection ThemesOnly(VanillaToolbarSelection selection) =>
			new(selection.SelectedThemes, null, false, false);

		/// <summary>Just the arms the Content facet speaks for.</summary>
		private static VanillaToolbarSelection ContentOnly(VanillaToolbarSelection selection) =>
			new(null, selection.SelectedPacks, selection.VanillaSelected, selection.ModsSelected);

		/// <summary>The same toolbar selection with its packs dropped.</summary>
		private static VanillaToolbarSelection WithoutPacks(VanillaToolbarSelection selection) =>
			new(selection.SelectedThemes, null, selection.VanillaSelected, selection.ModsSelected);

		/// <summary>One view per refresh: every per-query answer comes from it.</summary>
		/// <remarks>
		/// BuildingMenuUISystem calls this once per refresh and reads the view's properties,
		/// and once more for the matches-elsewhere count when a search finds nothing.
		/// </remarks>
		/// <param name="source">
		/// What this refresh reads from the indexer, taken once after the placed-unique
		/// rescan, so every cache is keyed on one generation; see PrefabIndexingSystem.Source.
		/// </param>
		/// <param name="selection">
		/// The game's own toolbar filter row, which BuildingMenuUISystem holds;
		/// <see cref="VanillaToolbarSelection.None"/> filters nothing.
		/// </param>
		/// <param name="packs">
		/// The pack directory and the game's Pack row, for the Content group's pack options only.
		/// Deliberately not part of the projection or its SnapshotKey: the row never decides which
		/// rows a menu holds, so a new row must not cost a projection.
		/// </param>
		public CatalogView Build(
			CatalogSource source,
			BuildingCatalogQuery query,
			VanillaToolbarSelection selection,
			Func<CatalogView, string>? groupByResolver = null,
			AssetPackReach? packs = null)
		{
			if (query is null)
			{
				throw new ArgumentNullException(nameof(query));
			}

			var snapshot = ProjectForMenu(source, query.UiMenu, selection, query.DlcIds);
			var educationMenu = VanillaMenus.IsEducation(query.UiMenu);
			var contentTicked = selection.SelectedPacks.Count > 0
				|| selection.VanillaSelected
				|| selection.ModsSelected
				|| query.DlcIds is { Count: > 0 };

			// The Content group is counted without the Content axis, because every arm of it is
			// applied here, upstream of InScope, which cannot undo it: counted over what one tick
			// left, the group offered only that tick, and Content could not be built up as the OR
			// it is. The content-free projection is the menu's projection with nothing on the
			// Content axis ticked, the one it had before the first tick, so it is usually cached.
			return new CatalogView(
				snapshot,
				query,
				contentTicked
					? () => ProjectForMenu(source, query.UiMenu, ThemesOnly(selection))
					: null,
				groupByResolver,
				source.Index.Progression.MilestoneNames(),
				educationMenu,
				selection.VanillaSelected,
				selection.ModsSelected,
				// From the whole index, not the snapshot: a filter that hides the base-game
				// school must not turn its tier's name back into English. Only where the tiers are.
				educationMenu ? source.Index.SchoolTierNames() : null,
				packs,
				selection.SelectedPacks);
		}

		/// <summary>Whether an asset belongs in the catalogue at this scope.</summary>
		/// <remarks>
		/// The menu you clicked decides what is in the list, and with no menu the list is every
		/// menu's at once: an asset no menu places is not in it, so Search everything never
		/// finds a building the game offers nowhere (a growable, say). Split out from
		/// GetIndexedBuildings so the rule that must hold between the two scopes, removing the
		/// menu scope widens the result and never narrows it, can be asserted without a live
		/// index. Both menu-relative facts are false when unscoped.
		/// </remarks>
		public static bool BelongsInCatalog(
			bool menuScoped,
			bool placedInThisMenu,
			bool placedInAnyMenu,
			bool gatheredNetwork) =>
			menuScoped
				? placedInThisMenu || gatheredNetwork
				: placedInAnyMenu;

		/// <summary>Whether a menu's view lists this asset: the game places it there, or the Roads
		/// menu gathers it. The scoped half of <see cref="BelongsInCatalog"/>.</summary>
		internal static bool ListsInMenu(CatalogIndex index, PrefabIndex prefab, string? menu) =>
			!string.IsNullOrEmpty(menu)
			&& BelongsInCatalog(
				menuScoped: true,
				placedInThisMenu: index.Menus.IsPlacedIn(prefab.Id, menu!),
				placedInAnyMenu: index.Menus.IsPlaced(prefab.Id),
				gatheredNetwork: IsGatheredNetwork(index.Menus, prefab, menu!));

		/// <summary>Whether the index holds anything the given menu places.</summary>
		/// <param name="selection">
		/// The game's own toolbar filter row. Its themes and Vanilla/Mods toggles can empty a
		/// menu, which then goes back to vanilla; its pack selection is ignored here.
		/// </param>
		public static bool MenuHasAssets(CatalogIndex index, string menu, VanillaToolbarSelection selection) =>
			GetIndexedBuildings(index, menu, selection, ignorePackSelection: true).Any();

		/// <summary>
		/// The candidate set, widened to whatever menu the player has open.
		/// </summary>
		/// <remarks>
		/// Once the player has opened a vanilla menu, that menu is the authority on its own
		/// contents and our taxonomy has no standing to overrule it, so a scoped view admits
		/// that menu's members whatever they are. Unscoped views are untouched.
		/// </remarks>
		/// <param name="ignorePackSelection">
		/// Applies the toolbar's themes and Vanilla/Mods toggles but NOT its packs, which is what
		/// <see cref="MenuHasAssets"/> asks: whether the menu is empty under the row's toggles.
		/// </param>
		private static IEnumerable<PrefabIndex> GetIndexedBuildings(
			CatalogIndex index,
			string? uiMenu,
			VanillaToolbarSelection selection,
			bool ignorePackSelection = false,
			IReadOnlyList<string>? unionDlcIds = null)
		{
			if (!index.IsReady)
			{
				return Array.Empty<PrefabIndex>();
			}

			string menu = uiMenu?.Trim() ?? string.Empty;
			return index.All
				// Sub-buildings are not list entries, which is the test vanilla runs
				// too: an upgrade is placed from its parent building's row. They stay
				// INDEXED, so search and the extension picker still see them.
				.Where(prefab => !prefab.IsServiceUpgrade)
				// The game's own toolbar row — the theme toggle, the asset packs and
				// Vanilla/Mods — transcribed rather than reimplemented, so a difference
				// is a bug. IsVisible early-outs on an empty selection.
				.Where(prefab => ContentVisible(
					prefab,
					ignorePackSelection ? WithoutPacks(selection) : selection,
					unionDlcIds))
				// Membership comes from the game's own tree, walked DOWN from
				// UIAssetMenuData the way ToolbarUISystem does: a scoped view shows that
				// menu's members, an unscoped one the same tree unioned over every menu.
				.Where(prefab => BelongsInCatalog(
					menuScoped: !string.IsNullOrEmpty(menu),
					placedInThisMenu: !string.IsNullOrEmpty(menu)
						&& index.Menus.IsPlacedIn(prefab.Id, menu),
					placedInAnyMenu: index.Menus.IsPlaced(prefab.Id),
					gatheredNetwork: !string.IsNullOrEmpty(menu) && IsGatheredNetwork(index.Menus, prefab, menu)));
		}

		/// <summary>
		/// Whether the Roads menu adopts this network from another menu.
		/// </summary>
		/// <remarks>
		/// Trams, paths, bike trails, seaways, rail, power lines and pipes are all networks,
		/// so the Roads menu gathers them without taking them out of the menus that hold them.
		/// IsExtended is asked HERE so the argument enum ToString runs only for that menu.
		/// </remarks>
		private static bool IsGatheredNetwork(VanillaMenuIndex menus, PrefabIndex prefab, string menu) =>
			NetworkMenuExtension.IsExtended(menu)
			&& NetworkMenuExtension.IsExtraNetwork(
				prefab.Category.ToString(),
				prefab.UiMenuName,
				menu,
				prefab.SubCategory.ToString())
			&& menus.IsPlaced(prefab.Id);

		/// <summary>The projections this adapter reuses across refreshes.</summary>
		/// <remarks>
		/// Keyed by scope and kept until the source's generation changes, so they DO
		/// survive from one refresh to the next; see SnapshotCache.
		/// </remarks>
		private readonly SnapshotCache _snapshots = new();

		/// <summary>How long the last <see cref="ProjectForMenu"/> took, and whether it was served from cache.</summary>
		/// <remarks>Read by BuildingMenuUISystem for the [ASSET-MENU-REFRESH] breakdown. Reset by <see cref="BeginRefresh"/>.</remarks>
		public int LastProjectionMs { get; private set; }
		public bool LastProjectionWasHit { get; private set; } = true;

		/// <summary>Resets the projection timing counters. Call before publishing.</summary>
		public void BeginRefresh()
		{
			LastProjectionMs = 0;
			LastProjectionWasHit = true;
		}

		/// <summary>
		/// Projects each menu into the snapshot cache ahead of its first open, and returns how
		/// many it projected.
		/// </summary>
		/// <remarks>
		/// A menu's first open otherwise pays its projection, the bulk of that refresh: run while
		/// the load screen is still up, the cost lands where nothing is drawn. The cache is
		/// keyed on the toolbar's theme and pack selection, so a later change to it projects
		/// again on the next open.
		/// </remarks>
		public int Prewarm(CatalogSource source, IEnumerable<string> menus, VanillaToolbarSelection selection)
		{
			var projected = 0;

			foreach (var menu in menus)
			{
				ProjectForMenu(source, menu, selection);
				projected++;
			}

			return projected;
		}

		private BuildingCatalogEntry[] ProjectForMenu(
			CatalogSource source,
			string? menu,
			VanillaToolbarSelection selection,
			IReadOnlyList<string>? contentDlcs = null)
		{
			var key = SnapshotKey.For(menu, contentDlcs, selection);
			var content = source.ContentGeneration ?? source.Generation;

			if (_snapshots.TryGet(key, content, out var cached, out var stamped))
			{
				if (stamped == source.Generation)
				{
					return cached;
				}

				var patchTimer = System.Diagnostics.Stopwatch.StartNew();
				var current = WithCurrentState(cached, source);
				_snapshots.Put(key, content, source.Generation, current);
				LastProjectionMs += (int)patchTimer.ElapsedMilliseconds;

				return current;
			}

			var timer = System.Diagnostics.Stopwatch.StartNew();
			var built = ProjectForMenuUncached(source, menu, selection, contentDlcs).ToArray();
			_snapshots.Put(key, content, source.Generation, built);
			LastProjectionMs += (int)timer.ElapsedMilliseconds;
			LastProjectionWasHit = false;

			return built;
		}

		/// <summary>
		/// The rows with their lock and already-built state read again from the source, and every
		/// other row the same instance.
		/// </summary>
		/// <remarks>
		/// What an unlock or a placed unique changes, and all it changes: the projection's
		/// membership reads neither. A city builds and unlocks all the time, and projecting each
		/// menu again for it cost 7 to 59 ms per menu on its next open (2026-10-19).
		/// </remarks>
		private static BuildingCatalogEntry[] WithCurrentState(BuildingCatalogEntry[] rows, CatalogSource source)
		{
			BuildingCatalogEntry[]? current = null;

			for (var i = 0; i < rows.Length; i++)
			{
				var row = rows[i];

				if (source.Index.Get(row.Id) is not { } prefab)
				{
					continue;
				}

				var built = source.Placed.IsAlreadyBuilt(row.Id);

				if (row.IsLocked == prefab.IsLocked
					&& row.IsAlreadyBuilt == built
					&& row.UnlockMilestone == prefab.UnlockMilestone
					&& SameRequirements(row.UnlockRequirements, prefab.UnlockRequirements))
				{
					continue;
				}

				current ??= (BuildingCatalogEntry[])rows.Clone();
				current[i] = row with
				{
					IsLocked = prefab.IsLocked,
					UnlockMilestone = prefab.UnlockMilestone,
					UnlockRequirements = prefab.UnlockRequirements,
					IsAlreadyBuilt = built,
				};
			}

			return current ?? rows;
		}

		private static bool SameRequirements(string[]? row, string[]? prefab) =>
			ReferenceEquals(row, prefab)
			|| (row ?? Array.Empty<string>()).SequenceEqual(prefab ?? Array.Empty<string>());

		private IEnumerable<BuildingCatalogEntry> ProjectForMenuUncached(
			CatalogSource source,
			string? menu,
			VanillaToolbarSelection selection,
			IReadOnlyList<string>? contentDlcs)
		{
			var entries = GetIndexedBuildings(source.Index, menu, selection, unionDlcIds: contentDlcs)
				.Select(prefab => Project(prefab, source, viewedMenu: menu))
				.ToArray();
			var root = source.Index.Progression.RootLabel(menu);

			if (string.IsNullOrEmpty(root))
			{
				return entries;
			}

			return entries.Select(entry =>
			{
				var isRoot = string.Equals(entry.DevTreeBranch, root, StringComparison.Ordinal);

				if (!isRoot && !entry.DevTreeBranchIsForeign)
				{
					return entry;
				}

				// PER CATEGORY, not one bucket for the whole menu: the tab drawn for a
				// bucket is scoped to a single category, so a menu-wide name would say
				// something the tab's contents do not bear out.
				var category = NetworkMenuExtension.EffectiveCategory(entry, menu) ?? string.Empty;
				var label = VanillaServiceLabel(category.Length > 0 ? category : menu ?? string.Empty);

				if (label.Length == 0)
				{
					return entry;
				}

				// Another service's node keeps its name for Group by Development, and strips with
				// the root's buildings beside it.
				return isRoot ? entry with { DevTreeBranch = label } : entry with { StripBranch = label };
			});
		}

		/// <summary>
		/// The game's own word for a service or one of its categories.
		/// </summary>
		/// <remarks>
		/// The same chain the category tabs resolve through, because the game ships a
		/// localized string under exactly these ids. Falls back to the id, which is at
		/// least a name rather than a blank.
		/// </remarks>
		private static string VanillaServiceLabel(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return string.Empty;
			}

			return LocaleHelper.FirstTranslated($"SubServices.NAME[{id}]", $"Services.NAME[{id}]", id);
		}

		/// <summary>
		/// The catalog entry for a prefab name, or null when the index has no
		/// such prefab — including while the index is still cold.
		/// </summary>
		/// <remarks>
		/// For the extension picker, whose rows vanilla names by prefab. It deliberately
		/// applies none of the menu's own filters: vanilla has already decided what is
		/// listed, and the question here is only how to draw a row that is.
		/// </remarks>
		public BuildingCatalogEntry? EntryForPrefabName(CatalogSource source, string prefabName)
		{
			if (string.IsNullOrEmpty(prefabName) || !source.Index.IsReady)
			{
				return null;
			}

			return source.Index.GetByPrefabName(prefabName) is { } found ? Project(found, source, viewedMenu: null) : null;
		}

		/// <remarks>The tab is looked up in the entry's own menu. In one menu's view that is the viewed
		/// menu for every entry but the networks the Roads menu gathers, whose tab Reframe resets.</remarks>
		/// <param name="scoped">Whether the view is one menu's, where its strip orders the headings.</param>
		/// <param name="viewedMenu">The menu whose view this is, or null for the unscoped catalogue.
		/// An asset the game lists in this menu as well as the one it is filed under shows under
		/// this menu's own tab here.</param>
		private BuildingCatalogEntry Project(PrefabIndex prefab, CatalogSource source, string? viewedMenu)
		{
			var placed = source.Placed;
			var scoped = !string.IsNullOrWhiteSpace(viewedMenu);
			var (uiMenu, uiCategory, uiPriority) = (prefab.UiMenuName, prefab.UiCategoryName, prefab.UiCategoryPriority);

			if (scoped
				&& !string.Equals(uiMenu?.Trim(), viewedMenu!.Trim(), StringComparison.OrdinalIgnoreCase)
				&& source.Index.Menus.TryGetPlacementIn(prefab.Id, viewedMenu, out var here))
			{
				(uiMenu, uiCategory, uiPriority) = (here.Menu, here.Category, here.CategoryPriority);
			}

			var tab = source.Index.Menus.TabOf(uiMenu, uiCategory);

			return new BuildingCatalogEntry(
				Id: prefab.Id,
				PrefabName: prefab.PrefabName ?? string.Empty,
				Name: prefab.Name ?? prefab.PrefabName ?? string.Empty,
				Category: prefab.Category.ToString(),
				SubCategory: prefab.SubCategory.ToString(),
				CategoryLabel: BuildingCatalogLabels.ForCategory(prefab.Category, prefab.Category.ToString()),
				SubCategoryLabel: BuildingCatalogLabels.ForSubCategory(prefab.SubCategory, prefab.SubCategory.ToString()),
				// Both, not one coalesced into the other: the thumbnail camera returns
				// a URL for every prefab but renders only the ones vanilla shows, so a
				// ?? here cannot see the blank that the renderer can.
				Thumbnail: prefab.Thumbnail ?? prefab.FallbackThumbnail ?? string.Empty,
				FallbackThumbnail: prefab.FallbackThumbnail ?? prefab.CategoryThumbnail ?? string.Empty,
				// Generated on first sight and cached on disk: one file read per distinct
				// vector icon for the life of the install, not one per projection.
				SilhouetteThumbnail: _silhouetteUrl(prefab.Thumbnail ?? prefab.FallbackThumbnail ?? string.Empty),
				UiMenu: uiMenu,
				UiCategory: uiCategory,
				ServiceRange: prefab.ServiceRange,
				ServiceFacts: prefab.ServiceFacts.Count > 0 ? prefab.ServiceFacts.ToArray() : null,
				ServiceTextFacts: prefab.ServiceTextFacts.Count > 0 ? prefab.ServiceTextFacts.ToArray() : null,
				Footprints: prefab.Footprints,
				FootprintOverflow: prefab.FootprintOverflow,
				SpeedLimit: prefab.SpeedLimit,
				NetworkWidth: prefab.NetworkWidth,
				LeisureType: prefab.LeisureType ?? string.Empty,
				LeisureEfficiency: prefab.LeisureEfficiency,
				// The strip's own priority where it draws the tab, so the heading ranks as the
				// tab does. Elsewhere the index's: that of the category the asset was filed under
				// when last indexed, the placed one where the game placed it, so a moved asset
				// ranks with its new siblings under a tab the strip does not draw.
				UiCategoryPriority: tab?.Priority ?? uiPriority,
				// Only in one menu's view: two menus' strips are not one order.
				UiCategoryTab: scoped && tab is { } drawn ? drawn.Position : int.MaxValue,
				// int.MaxValue means the prefab had no UIObject at all; vanilla
				// reads that as 0. See BuildingCatalogEntry.UIOrder.
				UIOrder: prefab.UIOrder == int.MaxValue ? 0 : prefab.UIOrder,
				LotWidth: prefab.LotSize.x,
				LotDepth: prefab.LotSize.y,
				BuildingLevel: prefab.BuildingLevel,
				BuildingType: prefab.BuildingTypeName,
				EducationLevel: prefab.EducationLevel,
				Provenance: prefab.IsVanilla ? "Vanilla" : "Custom",
				ZoneType: prefab.ZoneType,
				HasParking: prefab.HasParking,
				IsVanilla: prefab.IsVanilla,
				IsLocked: prefab.IsLocked,
				UnlockMilestone: prefab.UnlockMilestone,
				DevTreeBranch: prefab.DevTreeBranch,
				DevTreeBranchIcon: prefab.DevTreeBranchIcon,
				DevTreeBranchDepth: prefab.DevTreeBranchDepth,
				UnlockRequirements: prefab.UnlockRequirements,
				Bonuses: prefab.Bonuses,
				CostIsPerDistance: prefab.CostIsPerDistance,
				ParkingSlots: prefab.ParkingSlots,
				PdxModsId: prefab.PdxModsId ?? string.Empty,
				DlcId: prefab.DlcId.id == GameDlcIds.Invalid ? null : prefab.DlcId.id.ToString(),
				Theme: prefab.Theme?.name,
				AssetPacks: prefab.AssetPacks?.Where(pack => pack is not null).Select(pack => pack.name).Where(name => !string.IsNullOrWhiteSpace(name)).ToArray() ?? Array.Empty<string>(),
				AssetPackIndices: prefab.VanillaFacts.AssetPacks?.ToArray() ?? Array.Empty<int>(),
				IsModAsset: prefab.VanillaFacts.IsModAsset,
				// Per query, not per index: the city gains and loses these as
				// the player builds and bulldozes. See PlacedUniques.
				IsUnique: prefab.IsUnique,
				IsAlreadyBuilt: placed.IsAlreadyBuilt(prefab.Id),
				Extensions: prefab.ExtensionIds ?? Array.Empty<string>(),
				SupportedUpgrades: prefab.SupportedUpgradeIds ?? Array.Empty<string>(),
				ConstructionCost: prefab.ConstructionCost,
				Upkeep: prefab.Upkeep,
				Workers: prefab.Workers,
				Households: prefab.Households,
				Capacity: prefab.Capacity,
				ElectricityConsumption: prefab.ElectricityConsumption,
				WaterConsumption: prefab.WaterConsumption,
				GarbageAccumulation: prefab.GarbageAccumulation,
				TelecomNeed: prefab.TelecomNeed,
				WaterCapacity: prefab.WaterCapacity,
				SewageCapacity: prefab.SewageCapacity,
				GroundPollution: prefab.GroundPollution,
				AirPollution: prefab.AirPollution,
				NoisePollution: prefab.NoisePollution)
			{
				SourceLabel = ProvenanceLabels.SourceLabelOf(prefab),
				ParkingVehicles = prefab.ParkingVehicles,
				DevTreeBranchIsForeign = prefab.DevTreeBranchIsForeign,
			};
		}

	}
}
