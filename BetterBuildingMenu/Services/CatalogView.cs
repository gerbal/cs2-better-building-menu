using System;
using System.Collections.Generic;
using System.Linq;
using BetterBuildingMenu.Domain;

namespace BetterBuildingMenu.Services
{
	/// <summary>
	/// Every answer one refresh needs, from one pass over the snapshot.
	/// </summary>
	/// <remarks>
	/// The snapshot is scoped to the menu ONCE (<see cref="RangeFreeMenu"/>); every other answer is a
	/// pass over that much smaller array, computed once and kept, so a refresh does not re-derive
	/// the same scope for each question it asks.
	/// </remarks>
	public sealed class CatalogView
	{
		private readonly IReadOnlyList<BuildingCatalogEntry> _snapshot;
		private readonly BuildingCatalogQuery _query;
		private readonly Func<IReadOnlyList<BuildingCatalogEntry>>? _packScope;
		private readonly Func<CatalogView, string>? _groupByResolver;
		private readonly IReadOnlyList<string>? _milestoneNames;
		private readonly IReadOnlyDictionary<int, string>? _schoolTierNames;
		private readonly bool _educationMenu;
		private readonly bool _vanillaSelected;
		private readonly bool _modsSelected;
		private string? _effectiveGroupBy;
		private string[]? _dimensions;
		private string? _effectiveThenBy;

		private BuildingCatalogEntry[]? _rangeFreeMenu, _menuSet, _viewSet, _rangeFreeSet, _tabSet, _tierSet, _wholeMenu;
		private BuildingCatalogPage? _page;
		private BuildingCatalogMetricRangeState? _bounds;
		private string[]? _tableColumns;
		private BuildingCatalogFacetState? _facets;
		private IReadOnlyList<MenuCategoryCount>? _counts;
		private string? _expandedId, _axis;
		private IReadOnlyList<MenuBranchCount>? _expandedTabs, _stripTabs, _tiers;
		private IReadOnlyList<MenuCategoryTabs>? _expanded;

		public CatalogView(
			IReadOnlyList<BuildingCatalogEntry> snapshot,
			BuildingCatalogQuery query,
			Func<IReadOnlyList<BuildingCatalogEntry>>? packScope = null,
			Func<CatalogView, string>? groupByResolver = null,
			IReadOnlyList<string>? milestoneNames = null,
			bool educationMenu = false,
			bool vanillaSelected = false,
			bool modsSelected = false,
			IReadOnlyDictionary<int, string>? schoolTierNames = null)
		{
			_snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
			_query = query ?? throw new ArgumentNullException(nameof(query));
			_packScope = packScope;
			_groupByResolver = groupByResolver;
			_milestoneNames = milestoneNames;
			_educationMenu = educationMenu;
			_vanillaSelected = vanillaSelected;
			_modsSelected = modsSelected;
			_schoolTierNames = schoolTierNames;
		}

		/// <summary>The dimension ids the picker should offer for this menu set.</summary>
		public string[] GroupDimensions => _dimensions ??= BuildingCatalogGrouping.OfferedDimensions(MenuSet, _educationMenu);

		/// <summary>The level under the first grouping's groups: this menu's pick where it can act here,
		/// else the menu's default (<see cref="BuildingCatalogGrouping.DefaultThenBy"/>), judged on this
		/// view's scope folded as a branch level groups it (Parking's lone branches).</summary>
		public string EffectiveThenBy => _effectiveThenBy ??= BuildingCatalogGrouping.EffectiveThenBy(
			_query.ThenBy,
			EffectiveGroupBy,
			GroupDimensions,
			MenuDefaultThenBy());

		/// <summary>The menu's own second level. Roads reads by Type (roads, then bridges, quays, paths
		/// and the rest it gathers) wherever that splits anything, and by Vehicle in a tab Vehicle
		/// splits (Parking); every other menu by the kind most of its buildings draw under.</summary>
		private string MenuDefaultThenBy()
		{
			var scope = string.Equals(EffectiveGroupBy, BuildingCatalogGrouping.MenuCategory, StringComparison.OrdinalIgnoreCase)
				? BuildingCatalogQueryEngine.InScope(RoadsLoneBranches.Fold(MenuSet, _query.UiMenu), _query).ToArray()
				: ViewSet;

			if (VanillaMenus.IsRoads(_query.UiMenu))
			{
				// One tab open whose buildings Vehicle splits (Parking): what each parks is the
				// split there, where Type would read Roads and Transit Stops (owner, 2026-10-22).
				if (!string.Equals(EffectiveGroupBy, BuildingCatalogGrouping.Vehicle, StringComparison.OrdinalIgnoreCase)
					&& scope.Select(entry => NetworkMenuExtension.EffectiveCategory(entry, _query.UiMenu) ?? string.Empty).Distinct(StringComparer.Ordinal).Count() == 1
					&& BuildingCatalogGrouping.Draws(EffectiveGroupBy, BuildingCatalogGrouping.Vehicle, scope, _milestoneNames))
				{
					return BuildingCatalogGrouping.Vehicle;
				}

				if (!string.Equals(EffectiveGroupBy, BuildingCatalogGrouping.SubCategory, StringComparison.OrdinalIgnoreCase)
					&& BuildingCatalogGrouping.Draws(EffectiveGroupBy, BuildingCatalogGrouping.SubCategory, scope, _milestoneNames))
				{
					return BuildingCatalogGrouping.SubCategory;
				}
			}

			return BuildingCatalogGrouping.DefaultThenBy(EffectiveGroupBy, scope, _milestoneNames);
		}

		/// <summary>The grouping the page is ordered by: the player's choice, or the menu's default.</summary>
		/// <remarks>
		/// Resolved here rather than by the UI. The resolver may read this view's own strip axis;
		/// nothing it reads depends on Page, so there is no cycle.
		/// </remarks>
		public string EffectiveGroupBy => _effectiveGroupBy ??= _groupByResolver?.Invoke(this) ?? _query.GroupBy;

		/// <summary>Whether any metric range is set, the one case the range-free sets differ.</summary>
		private bool HasRanges => BuildingCatalogMetricRangeState.FromQuery(_query).HasSelection;

		/// <summary>The menu with the metric ranges cleared as well. The one pass over the snapshot.</summary>
		/// <remarks>
		/// InScope clears the facets but not the ranges, so the bounds need a set taken
		/// before them, and taking it here keeps the snapshot to one walk (cm-gdyw).
		/// </remarks>
		private BuildingCatalogEntry[] RangeFreeMenu => _rangeFreeMenu ??= BuildingCatalogQueryEngine.InScope(
			_snapshot,
			BuildingCatalogMetricRange.Clear(_query) with { UiCategory = string.Empty, StripTabs = null, SchoolTier = -1 }).ToArray();

		/// <summary>The menu, with category, strip tab and school tier cleared.</summary>
		public BuildingCatalogEntry[] MenuSet => _menuSet ??= HasRanges
			? BuildingCatalogQueryEngine.InScope(RangeFreeMenu, _query with { UiCategory = string.Empty, StripTabs = null, SchoolTier = -1 }).ToArray()
			: RangeFreeMenu;

		/// <summary>What the page is drawn from: menu, category, tab and tier, facets cleared.</summary>
		public BuildingCatalogEntry[] ViewSet => _viewSet ??= BuildingCatalogQueryEngine.InScope(MenuSet, _query).ToArray();

		/// <summary>The view set with the metric ranges off too: what the ranges are typed against.</summary>
		/// <remarks>
		/// From <see cref="RangeFreeMenu"/>, not <see cref="MenuSet"/>, which is ranged
		/// already. Bounds taken over a ranged set narrow with every range, and an untouched
		/// field shows its bound and sends it back as a real limit once the other end is
		/// typed (cm-gdyw).
		/// </remarks>
		private BuildingCatalogEntry[] RangeFreeSet => _rangeFreeSet ??= HasRanges
			? BuildingCatalogQueryEngine.InScope(RangeFreeMenu, BuildingCatalogMetricRange.Clear(_query)).ToArray()
			: ViewSet;

		/// <summary>Menu, category and tier, but no strip tab — what the strip counts.</summary>
		public BuildingCatalogEntry[] TabSet => _tabSet ??= BuildingCatalogQueryEngine.InScope(MenuSet, _query with { StripTabs = null }).ToArray();

		/// <summary>Menu and strip tab, no category or tier — what the school tiers count.</summary>
		public BuildingCatalogEntry[] TierSet => _tierSet ??= BuildingCatalogQueryEngine.InScope(MenuSet, _query with { SchoolTier = -1, UiCategory = string.Empty }).ToArray();

		public BuildingCatalogPage Page => _page ??= WithGroupLabels(BuildingCatalogQueryEngine.Query(GroupedSet, GroupedQuery));

		/// <summary>The query with the grouping this view resolved, both levels.</summary>
		private BuildingCatalogQuery GroupedQuery => _query with { GroupBy = EffectiveGroupBy, ThenBy = EffectiveThenBy };

		/// <summary>The page's <see cref="BuildingCatalogPage.TotalCount"/>, counted without building the page
		/// when nothing else has.</summary>
		/// <remarks>For a count of another scope, such as the "matches elsewhere" notice, which would
		/// otherwise order and label a whole page of the entire catalog on every keystroke.</remarks>
		public int TotalCount => _page?.TotalCount
			?? BuildingCatalogQueryEngine.Count(GroupedSet, GroupedQuery);

		/// <summary>
		/// The menu set the page is grouped from: Parking's lone branches folded where the category
		/// heads the branches (RoadsLoneBranches), the menu set itself everywhere else. Whatever level
		/// is beneath: the default is judged on the folded set, so it must be the set the page shows.
		/// </summary>
		private IReadOnlyList<BuildingCatalogEntry> GroupedSet =>
			string.Equals(EffectiveGroupBy, BuildingCatalogGrouping.MenuCategory, StringComparison.OrdinalIgnoreCase)
				? RoadsLoneBranches.Fold(MenuSet, _query.UiMenu)
				: MenuSet;

		/// <summary>Stamps the page's items with their headings. The page only — a hundred entries, not the set.</summary>
		private BuildingCatalogPage WithGroupLabels(BuildingCatalogPage page)
		{
			var dimension = BuildingCatalogGrouping.Find(EffectiveGroupBy, EffectiveThenBy);

			if (!dimension.IsGrouped)
			{
				return page;
			}

			return page with
			{
				Items = page.Items.Select(entry =>
				{
					var labels = dimension.Labels(entry, _milestoneNames, _schoolTierNames);
					return entry with { GroupPath = labels.Path, GroupLabelId = labels.LabelId };
				}).ToArray(),
			};
		}

		public BuildingCatalogMetricRangeState MetricBounds => _bounds ??= CatalogFacets.MetricBoundsOf(RangeFreeSet);

		/// <summary>The table's metric columns some entry in view has a figure for (cm-fc7x).</summary>
		/// <remarks>
		/// Over the bounds' set: every row the menu, tab and search hold, not the page, so
		/// Load more never brings a column in; and with the facets and ranges cleared, so
		/// ticking one or typing one does not redraw the header the list is read by.
		/// </remarks>
		public string[] TableColumns => _tableColumns ??= BuildingCatalogTableColumns.FilledBy(RangeFreeSet);

		// Packs alone are counted before the pack filter runs, because that
		// filter is upstream of InScope and InScope cannot undo it. Without a
		// pack selected the pack scope IS the view set.
		public BuildingCatalogFacetState FacetState => _facets ??= CatalogFacets.BuildFacetState(
			ViewSet,
			_query,
			_packScope is null ? ViewSet : BuildingCatalogQueryEngine.InScope(_packScope(), _query),
			_vanillaSelected,
			_modsSelected);

		/// <summary>
		/// How many assets each of the menu's category tabs holds.
		/// </summary>
		/// <remarks>
		/// Over <see cref="MenuSet"/>, so the category's own axis is excluded and choosing
		/// one tab does not read every other as empty. Search counts; the facet selections do
		/// not. Counted against the category the entry answers to IN THIS MENU rather than its
		/// own UiCategory.
		/// </remarks>
		public IReadOnlyList<MenuCategoryCount> MenuCategoryCounts => _counts ??= MenuSet
			.GroupBy(entry => NetworkMenuExtension.EffectiveCategory(entry, _query.UiMenu) ?? string.Empty)
			.Select(group => new MenuCategoryCount(group.Key, group.Count()))
			.OrderBy(count => count.Id, StringComparer.Ordinal)
			.ToArray();

		public string ExpandedCategoryId => _expandedId ??= ComputeExpandedCategoryId();

		private string ComputeExpandedCategoryId()
		{
			// Roads keeps one chip per category with the game's own icon: a split one
			// draws as its branches' generic glyphs.
			if (MenuCategoryCounts.Count(category => category.Id.Length > 0) < 2 || VanillaMenus.IsRoads(_query.UiMenu))
			{
				return string.Empty;
			}

			// The strip's branch, so a building another service's tree unlocks does not split its
			// category on its own.
			return MenuSet
				.Where(entry => !string.IsNullOrEmpty(entry.DevTreeBranch))
				.GroupBy(entry => NetworkMenuExtension.EffectiveCategory(entry, _query.UiMenu) ?? string.Empty)
				.Where(group => group.Key.Length > 0
					&& group.Select(entry => BuildingCatalogQueryEngine.StripValue(entry, StripAxes.Development)).Distinct(StringComparer.Ordinal).Count() > 1)
				.OrderByDescending(group => group.Count())
				.ThenBy(group => group.Key, StringComparer.Ordinal)
				.Select(group => group.Key)
				.FirstOrDefault() ?? string.Empty;
		}

		public IReadOnlyList<MenuBranchCount> ExpandedCategoryTabs => _expandedTabs ??= ComputeExpandedCategoryTabs();

		private IReadOnlyList<MenuBranchCount> ComputeExpandedCategoryTabs()
		{
			var category = ExpandedCategoryId;

			if (category.Length == 0)
			{
				return Array.Empty<MenuBranchCount>();
			}

			// The menu set narrowed to that category, tier kept, tabs cleared.
			var tabs = BuildingCatalogQueryEngine
				.InScope(MenuSet, _query with { UiCategory = category, StripTabs = null })
				.GroupBy(entry => entry.DevTreeBranch ?? string.Empty)
				.Where(group => group.Key.Length > 0)
				.OrderBy(group => group.Min(entry => entry.DevTreeBranchDepth))
				.ThenBy(group => group.Key, StringComparer.Ordinal)
				.Select(group => new MenuBranchCount(
					group.Key,
					group.Count(),
					BranchIcon(category, group.Key) ?? CatalogStripTabs.TabIcon(group, authored: true)))
				.ToArray();

			// These tabs share one category by construction, so the category glyph would
			// otherwise repeat across all of them.
			return Disambiguate(tabs, tab => BranchIcon(category, tab.Id, allowCategoryGlyph: false));
		}

		public IReadOnlyList<MenuCategoryTabs> ExpandedCategories => _expanded ??= ComputeExpandedCategories();

		private IReadOnlyList<MenuCategoryTabs> ComputeExpandedCategories()
		{
			var density = CatalogStripTabs.BuildDensityTabs(MenuSet, _query.UiMenu);

			if (density.Count > 0)
			{
				return density;
			}

			var branchCategory = ExpandedCategoryId;

			return branchCategory.Length == 0
				? Array.Empty<MenuCategoryTabs>()
				: new[] { new MenuCategoryTabs(branchCategory, ExpandedCategoryTabs.ToArray()) };
		}

		/// <summary>
		/// Which axis the strip's tabs cut this menu along, or empty for none.
		/// </summary>
		/// <remarks>
		/// A menu split into categories uses the development tree when one of its
		/// categories expands. A menu vanilla never split takes the axis that cuts most
		/// evenly — smallest largest bucket — among a short hand-picked list of cuts the
		/// game itself authored; an axis yielding fewer than two groups is not a choice.
		/// </remarks>
		public string StripAxis => _axis ??= ComputeStripAxis();

		private string ComputeStripAxis()
		{
			if (MenuCategoryCounts.Count(category => category.Id.Length > 0) > 1)
			{
				return ExpandedCategoryId.Length > 0 ? StripAxes.Development : string.Empty;
			}

			var best = string.Empty;
			var bestLargest = int.MaxValue;

			foreach (var axis in new[] { StripAxes.Development, StripAxes.AssetType })
			{
				var tabs = StripTabsFor(TabSet, axis);

				if (tabs.Count < 2)
				{
					continue;
				}

				var largest = tabs.Max(tab => tab.Count);

				if (largest < bestLargest)
				{
					best = axis;
					bestLargest = largest;
				}
			}

			return best;
		}

		public IReadOnlyList<MenuBranchCount> StripTabs => _stripTabs ??= ComputeStripTabs();

		private IReadOnlyList<MenuBranchCount> ComputeStripTabs()
		{
			var axis = StripAxis;

			if (axis.Length == 0)
			{
				return Array.Empty<MenuBranchCount>();
			}

			var tabs = StripTabsFor(TabSet, axis);

			if (axis != StripAxes.AssetType)
			{
				return tabs;
			}

			// The tab set narrowed to the entries answering to the Buildings tab.
			var buildingNodes = StripTabsFor(
				TabSet.Where(entry => BuildingCatalogQueryEngine.StripMatches(entry, StripAxes.BuildingValue)).ToArray(),
				StripAxes.Development);

			if (buildingNodes.Count < 2)
			{
				return tabs;
			}

			return buildingNodes
				.Concat(tabs.Where(tab => tab.Id != StripAxes.BuildingValue))
				.ToArray();
		}

		private IReadOnlyList<MenuBranchCount> StripTabsFor(IEnumerable<BuildingCatalogEntry> set, string axis)
		{
			var tabs = set
				.GroupBy(entry => BuildingCatalogQueryEngine.StripValue(entry, axis))
				.Where(group => group.Key.Length > 0)
				.Select(group => new
				{
					Tab = new MenuBranchCount(
						group.Key,
						group.Count(),
						StripIcon(axis, group.Key) ?? CatalogStripTabs.TabIcon(group, axis == StripAxes.Development)),
					Depth = group.Min(entry => entry.DevTreeBranchDepth),
				})
				.OrderBy(x => axis == StripAxes.Development ? x.Depth : 0)
				.ThenByDescending(x => axis == StripAxes.Development ? 0 : x.Tab.Count)
				.ThenBy(x => x.Tab.Id, StringComparer.Ordinal)
				.Select(x => x.Tab)
				.ToArray();

			return Disambiguate(tabs, tab => StripIcon(axis, tab.Id, allowCategoryGlyph: false));
		}

		/// <summary>
		/// Gives a tab its own picture when the one it chose is already on a
		/// sibling.
		/// </summary>
		/// <remarks>
		/// The category-glyph fallback keeps a photograph out of a row of flat glyphs, but a menu
		/// whose tabs all sit in one category then draws one picture N times. Repeated is worse than
		/// off-idiom, and an authored icon is never displaced.
		/// </remarks>
		private static MenuBranchCount[] Disambiguate(
			MenuBranchCount[] tabs,
			Func<MenuBranchCount, string?> distinctIcon)
		{
			var shared = new HashSet<string>(
				tabs
					.Where(tab => tab.Icon.Length > 0)
					.GroupBy(tab => tab.Icon, StringComparer.Ordinal)
					.Where(group => group.Skip(1).Any())
					.Select(group => group.Key),
				StringComparer.Ordinal);

			if (shared.Count == 0)
			{
				return tabs;
			}

			return tabs
				.Select(tab =>
				{
					if (!shared.Contains(tab.Icon))
					{
						return tab;
					}

					var replacement = distinctIcon(tab);

					return replacement is { Length: > 0 } ? tab with { Icon = replacement } : tab;
				})
				.ToArray();
		}

		/// <summary>
		/// The menu whatever the player has narrowed: no category, tab, tier, search or facets, and
		/// the pack-ignored projection where the toolbar's packs narrowed it. What a tab's icon is
		/// chosen from, so it names the same thing in every state.
		/// </summary>
		private BuildingCatalogEntry[] WholeMenu => _wholeMenu ??= BuildingCatalogQueryEngine
			.InScope(
				// The menu set is the one walk over the snapshot; only a pack
				// selection makes a second projection worth reading.
				_packScope?.Invoke() ?? MenuSet,
				_query with { UiCategory = string.Empty, StripTabs = null, SchoolTier = -1, SearchText = string.Empty })
			.ToArray();

		/// <summary>
		/// A development branch's tab icon, chosen from the whole category rather
		/// than from what a filter left of it.
		/// </summary>
		/// <remarks>
		/// Taken from the whole category rather than from what a filter left of it, so a facet that
		/// removes the representative asset cannot relabel the tab under the player.
		/// </remarks>
		private string? BranchIcon(string category, string branch, bool allowCategoryGlyph = true)
		{
			var whole = BuildingCatalogQueryEngine
				.InScope(WholeMenu, _query with { UiCategory = category, StripTabs = null, SchoolTier = -1, SearchText = string.Empty })
				.Where(entry => string.Equals(entry.DevTreeBranch, branch, StringComparison.Ordinal))
				.ToArray();

			return whole.Length == 0 ? null : CatalogStripTabs.TabIcon(whole, authored: true, allowCategoryGlyph);
		}

		/// <summary>
		/// A strip tab's icon from the whole menu, so it does not change when a filter changes which
		/// assets are left in the tab.
		/// </summary>
		private string? StripIcon(string axis, string key, bool allowCategoryGlyph = true)
		{
			var whole = WholeMenu
				.Where(entry => string.Equals(BuildingCatalogQueryEngine.StripValue(entry, axis), key, StringComparison.Ordinal))
				.ToArray();

			return whole.Length == 0
				? null
				: CatalogStripTabs.TabIcon(whole, axis == StripAxes.Development, allowCategoryGlyph);
		}

		public IReadOnlyList<MenuBranchCount> SchoolTierCounts => _tiers ??= TierSet
			.Where(entry => SchoolTierId(entry) is not null)
			.GroupBy(entry => entry.EducationLevel.GetValueOrDefault())
			.Select(group => new MenuBranchCount(
				SchoolTierId(group.First())!,
				group.Count(),
				CatalogStripTabs.SchoolTierIcon,
				BuildingCatalogGrouping.SchoolTierLabel(group.Key, _schoolTierNames) ?? string.Empty))
			.OrderBy(count => count.Id, StringComparer.Ordinal)
			.ToArray();

		/// <summary>The school-level tab an entry sits under, or null for none.</summary>
		private static string? SchoolTierId(BuildingCatalogEntry entry) =>
			entry.EducationLevel is >= 1 and <= 4 and var level
				? level.ToString(System.Globalization.CultureInfo.InvariantCulture)
				: null;

		/// <summary>
		/// The ids of the strip's school-level, branch and density tabs that hold one of
		/// <paramref name="ids"/>, the assets marked newly unlocked.
		/// </summary>
		/// <remarks>
		/// The category tabs are pipped by the category the game files an asset under, and no
		/// tier or branch id is ever one of those, so these tabs need their own answer. Each tab
		/// is matched as the query matches it once chosen (StripMatches, the school level), over
		/// the menu the strip counts, so a tab cannot pip over a list that lacks the asset. The
		/// answer can name a tab the strip does not draw: StripTabs is filled whenever there is a
		/// strip axis, including on a menu that draws its categories and expands one. The strip
		/// only looks up the ids it draws, so such a name is never shown; it does not mean a drawn
		/// tab holds the asset.
		/// </remarks>
		public string[] TabsHolding(IReadOnlyCollection<int> ids)
		{
			if (ids.Count == 0)
			{
				return Array.Empty<string>();
			}

			var wanted = new HashSet<int>(ids);
			var marked = MenuSet.Where(entry => wanted.Contains(entry.Id)).ToArray();

			if (marked.Length == 0)
			{
				return Array.Empty<string>();
			}

			var tiers = new HashSet<string>(marked.Select(SchoolTierId).OfType<string>(), StringComparer.Ordinal);

			return SchoolTierCounts
				.Where(tier => tiers.Contains(tier.Id))
				.Concat(StripTabs.Concat(ExpandedCategories.SelectMany(category => category.Tabs))
					.Where(tab => marked.Any(entry => BuildingCatalogQueryEngine.StripMatches(entry, tab.Id))))
				.Select(tab => tab.Id)
				.Distinct(StringComparer.Ordinal)
				.OrderBy(id => id, StringComparer.Ordinal)
				.ToArray();
		}
	}
}
