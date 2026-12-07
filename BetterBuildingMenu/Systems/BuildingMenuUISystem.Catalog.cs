using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Catalog;
using BetterBuildingMenu.Utilities;
using Game.Prefabs;
using System;
using System.Linq;
using Unity.Collections;
using Unity.Entities;

namespace BetterBuildingMenu.Systems
{
    internal partial class BuildingMenuUISystem : ExtendedUISystemBase
	{
		/// <summary>
		/// Re-publish the asset menu after something changed what it should show.
		/// </summary>
		/// <remarks>
		/// The index hands its entries over in name order, so that order decides the ties
		/// the catalog's own sort leaves open.
		/// </remarks>
		internal void RefreshAssetMenu()
		{
			RefreshAssetMenuNavigation();
			RefreshBuildingCatalog();
		}

		private void RefreshBuildingCatalog([System.Runtime.CompilerServices.CallerMemberName] string caller = "")
		{
			// The already-built answers belong to the city, not the index, and they can
			// change without an event reaching us: a mod that switches the game's unique
			// tracker off raises none. Rescanned here, before the snapshots below are
			// keyed. See PrefabIndexingSystem.SyncPlacedUniques.
			_indexer.SyncPlacedUniques();
			// After the rescan, which can itself bump the generation: this publish shows it,
			// and every Build below reads this one source.
			var source = _indexer.Source;
			_indexWatch.Published(source.Generation);

			// Only resets the projection timing counters. The snapshots themselves live across
			// refreshes and are dropped when the indexer's Generation moves; see
			// BuildingCatalogAdapter._snapshots.
			_buildingCatalogAdapter.BeginRefresh();

			var refreshTimer = System.Diagnostics.Stopwatch.StartNew();
			// Per-stage cost, for the breakdown on the log line below.
			var stage = System.Diagnostics.Stopwatch.StartNew();
			int Lap() { var ms = (int)stage.ElapsedMilliseconds; stage.Restart(); return ms; }

			// One view, built once; every publish below reads it. See CatalogView.
			var menu = _assetMenu.Menu;
			var menuHasCategories = source.Index.GetMenuCategories(string.IsNullOrEmpty(menu) ? null : menu).Count > 0;
			var view = _buildingCatalogAdapter.Build(
				source,
				_assetMenu.Query,
				_toolbarSelection,
				built => BuildingCatalogGrouping.Effective(
					_assetMenu.Query.GroupBy, menuHasCategories, built.StripAxis, VanillaMenus.IsEducation(menu), built.GroupDimensions),
				CurrentPackReach(source));
			BuildingCatalogPage page = view.Page;

			// Counted over the query "Search everywhere" runs, so the notice promises what
			// the button delivers.
			_BuildingCatalogMatchesElsewhere.Value =
				page.TotalCount == 0 && !string.IsNullOrWhiteSpace(_assetMenu.Query.SearchText)
					? _buildingCatalogAdapter.Build(source, _assetMenu.EverywhereQuery(), _toolbarSelection).TotalCount
					: 0;
			var pageMs = Lap();
			_BuildingCatalogBinding.Value = page with
			{
				Status = AssetMenuState.GetPageStatus(source.Index.IsReady, page.TotalCount),
				Menu = _assetMenu.OpeningMenu,
			};
			// Publish the order the query actually ran with, so the header can
			// never disagree with the rows beneath it.
			_BuildingCatalogSortColumn.Value = _assetMenu.Query.EffectiveSortColumn;
			_BuildingCatalogSortDescending.Value = _assetMenu.Query.Descending;
			_BuildingCatalogGroupBy.Value = view.EffectiveGroupBy;
			_AssetMenuGroupDimensions.Value = view.GroupDimensions;
			_BuildingCatalogThenBy.Value = view.EffectiveThenBy;
			_BuildingCatalogMetricRanges.Value = _assetMenu.MetricRanges;
			// Recomputed with the catalog so the bounds follow the menu. They are taken
			// with the facets and the metric ranges cleared, so narrowing a range
			// cannot shrink the bounds it was typed against. See CatalogView.MetricBounds.
			_BuildingCatalogMetricBounds.Value = view.MetricBounds;
			// Over the same set as the bounds, for the same reason: what the table's header
			// shows must not move as the player pages or ticks a facet. See CatalogView.TableColumns.
			_BuildingCatalogTableColumns.Value = view.TableColumns;
			var boundsMs = Lap();
			_AssetMenuFacets.Value = view.FacetState;
			var facetsMs = Lap();
			// Alongside the facets and for the same reason: the strip is a filter
			// too, and a tab that cannot say how much is behind it is the same
			// dead end as a facet option that cannot.
			_AssetMenuCategoryCounts.Value = view.MenuCategoryCounts.ToArray();
			var countsMs = Lap();
			// Resolved ahead of the tabs counted on it, so the log times the two apart.
			_ = view.StripAxis;
			var axisMs = Lap();
			// The rail can change this behind the row's back, so republish it
			// with the rest of the state rather than only when a tab is clicked.
			_AssetMenuStripTabBinding.Value =
				_assetMenu.Query.StripTabs?.ToArray() ?? Array.Empty<string>();
			_AssetMenuStripTabs.Value = view.StripTabs.ToArray();
			var tabsMs = Lap();
			// One binding, a list: zones divide three families into tiers at once, which a
			// single (category, tabs) pair could not describe.
			_AssetMenuExpandedCategories.Value = view.ExpandedCategories.ToArray();
			var expandedMs = Lap();
			_AssetMenuSchoolTierCounts.Value = view.SchoolTierCounts.ToArray();
			_unlockMarkPublisher.ViewRefreshed(view.TabsHolding);
			var tiersMs = Lap();
			refreshTimer.Stop();
			// Every refresh, and named by its caller: one line per user action is the only way
			// a redundant refresh is visible at all. At Debug, which a development build turns
			// on (see Mod.Log) and a release leaves off, where it would be a line in the
			// player's log for every search, filter and menu opened.
			if (Mod.Log.isLevelEnabled(Colossal.Logging.Level.Debug))
			{
				Mod.Log.Debug($"[ASSET-MENU-REFRESH] {(int)refreshTimer.ElapsedMilliseconds}ms "
					+ $"proj={_buildingCatalogAdapter.LastProjectionMs}ms({(_buildingCatalogAdapter.LastProjectionWasHit ? "hit" : "miss")}) "
					+ $"page={pageMs} bounds={boundsMs} facets={facetsMs} counts={countsMs} axis={axisMs} tabs={tabsMs} expanded={expandedMs} tiers={tiersMs} "
					+ $"menu='{_assetMenu.Menu}' total={page.TotalCount} from={caller}");
			}
		}

		/// <summary>The pack directory and the game's Pack row as last reported, for the rail's Content options and marks.</summary>
		/// <remarks>
		/// The directory is every AssetPackData prefab, read through the same query as the game's
		/// m_AssetPackQuery (ToolbarUISystem :146), with the live entity version the game's selection
		/// needs and the name the row's own tooltip shows, Assets.NAME[name]. Rebuilt only when the
		/// index's contents move: packs arrive with prefabs, and a language change reindexes.
		/// </remarks>
		private AssetPackReach CurrentPackReach(CatalogSource source)
		{
			var content = source.ContentGeneration ?? source.Generation;

			if (_assetPackDirectory is null || _assetPackDirectoryContent != content)
			{
				var directory = new Dictionary<int, AssetPackChoice>();
				using var packs = _assetPackQuery.ToEntityArray(Allocator.Temp);

				foreach (var entity in packs)
				{
					if (_prefabSystem.TryGetPrefab(entity, out AssetPackPrefab prefab))
					{
						directory[entity.Index] = new AssetPackChoice(
							entity.Index,
							entity.Version,
							LocaleHelper.FirstTranslated($"Assets.NAME[{prefab.name}]", null, WordFormat.SplitIdentifier(prefab.name)));
					}
				}

				_assetPackDirectory = directory;
				_assetPackDirectoryContent = content;
			}

			return new AssetPackReach(_assetPackDirectory, _toolbarPackRow, _toolbarCategoryHasVanilla, _toolbarCategoryHasMods);
		}

		/// <summary>Publishes the milestone names the UI labels locked assets with.</summary>
		private void RefreshAssetMenuNavigation()
		{
			// Dense by index: entry N is milestone N's label. Every asset ships a bare milestone
			// index and the UI reads the label out of here, so the labels resolve once per index
			// pass rather than once per asset. Worded as vanilla's own unlock requirement words
			// it, "Milestone 1: Tiny Village", in the active language. See MilestoneTitle.
			_AssetMenuMilestonesBinding.Value = MilestoneTitle.All(
				_indexer.Index.Progression.MilestoneNames(),
				LocaleHelper.TryTranslate(MilestoneTitle.TemplateKey));

		}
	}
}
