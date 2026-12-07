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
	/// The snapshot is scoped to the menu ONCE (<see cref="OpenMenu"/>); every other answer is a
	/// pass over that much smaller array, computed once and kept, so a refresh does not re-derive
	/// the same scope for each question it asks.
	/// </remarks>
	public sealed class CatalogView
	{
		private readonly IReadOnlyList<BuildingCatalogEntry> _snapshot;
		private readonly BuildingCatalogQuery _query;
		private readonly Func<IReadOnlyList<BuildingCatalogEntry>>? _contentScope;
		private readonly Func<CatalogView, string>? _groupByResolver;
		private readonly IReadOnlyList<string>? _milestoneNames;
		private readonly IReadOnlyDictionary<int, string>? _schoolTierNames;
		private readonly bool _educationMenu;
		private readonly bool _vanillaSelected;
		private readonly bool _modsSelected;
		private readonly AssetPackReach? _packs;
		private readonly IReadOnlyList<int>? _selectedPacks;
		private string? _effectiveGroupBy;
		private string[]? _dimensions;
		private string? _effectiveThenBy;

		private BuildingCatalogEntry[]? _openMenu, _rangeFreeMenu, _menuSet, _viewSet, _rangeFreeSet, _tabSet, _tierSet, _openTabSet, _openTierSet, _wholeMenu;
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
			Func<IReadOnlyList<BuildingCatalogEntry>>? contentScope = null,
			Func<CatalogView, string>? groupByResolver = null,
			IReadOnlyList<string>? milestoneNames = null,
			bool educationMenu = false,
			bool vanillaSelected = false,
			bool modsSelected = false,
			IReadOnlyDictionary<int, string>? schoolTierNames = null,
			AssetPackReach? packs = null,
			IReadOnlyList<int>? selectedPacks = null)
		{
			_snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
			_query = query ?? throw new ArgumentNullException(nameof(query));
			_contentScope = contentScope;
			_groupByResolver = groupByResolver;
			_milestoneNames = milestoneNames;
			_educationMenu = educationMenu;
			_vanillaSelected = vanillaSelected;
			_modsSelected = modsSelected;
			_schoolTierNames = schoolTierNames;
			_packs = packs;
			_selectedPacks = selectedPacks;
		}

		/// <summary>The dimension ids the picker should offer for this menu.</summary>
		/// <remarks>
		/// Judged over <see cref="ShapeMenu"/>: in a menu, the menu before the search and ranges;
		/// in Search everything, its matches. Judged over what the search and ranges left, one branch left took Development off the picker, and the page fell to
		/// None and lost its headings until the range was cleared (cm-smhy).
		/// </remarks>
		public string[] GroupDimensions => _dimensions ??= BuildingCatalogGrouping.OfferedDimensions(ShapeMenu, _educationMenu);

		/// <summary>The level under the first grouping's groups: this menu's pick where it can act here,
		/// else the menu's default (<see cref="BuildingCatalogGrouping.DefaultThenBy"/>), judged on this
		/// view's scope before the search and ranges (see <see cref="MenuDefaultThenBy"/>), folded as a
		/// branch level groups it (Parking's lone branches).</summary>
		public string EffectiveThenBy => _effectiveThenBy ??= BuildingCatalogGrouping.EffectiveThenBy(
			_query.ThenBy,
			EffectiveGroupBy,
			GroupDimensions,
			MenuDefaultThenBy());

		/// <summary>The menu's own second level. Roads reads by Type (roads, then bridges, quays, paths
		/// and the rest it gathers) wherever that splits anything, and by Vehicle in a tab Vehicle
		/// splits (Parking); every other menu by the kind most of its buildings draw under.</summary>
		/// <remarks>
		/// Judged on the tab the player picked, but before the search and ranges where
		/// <see cref="KeepsShape"/>, so the second level does not change as they type (cm-smhy).
		/// </remarks>
		private string MenuDefaultThenBy()
		{
			var byCategory = string.Equals(EffectiveGroupBy, BuildingCatalogGrouping.MenuCategory, StringComparison.OrdinalIgnoreCase);

			// Only Roads and Category grouping read the scope: DefaultThenBy answers None for any
			// other first level without looking. Taking it anyway cost a pass over the open menu
			// on every keystroke of a search.
			if (!byCategory && !VanillaMenus.IsRoads(_query.UiMenu))
			{
				return BuildingCatalogGrouping.None;
			}

			var shapeQuery = KeepsShape ? Opened(_query) : _query;
			var scope = byCategory
				? BuildingCatalogQueryEngine.InScope(RoadsLoneBranches.Fold(ShapeMenu, _query.UiMenu), shapeQuery).ToArray()
				: KeepsShape
					? BuildingCatalogQueryEngine.InScope(OpenMenu, shapeQuery).ToArray()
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

		/// <summary>Whether a search is typed, which narrows every set but the open ones.</summary>
		private bool HasSearch => !string.IsNullOrWhiteSpace(_query.SearchText);

		/// <summary>The query with what the player types cleared: the search and the metric ranges.</summary>
		private static BuildingCatalogQuery Opened(BuildingCatalogQuery query) =>
			BuildingCatalogMetricRange.Clear(query) with { SearchText = string.Empty };

		/// <summary>
		/// The menu before the search and the metric ranges. The one pass over the snapshot.
		/// </summary>
		/// <remarks>
		/// InScope clears the facets but not the search or the ranges. The bounds need a set taken
		/// before the ranges (cm-gdyw), and which tabs a row draws needs one taken before both
		/// (cm-1v2t); every narrower set is taken from this one, so the snapshot is walked once.
		/// </remarks>
		private BuildingCatalogEntry[] OpenMenu => _openMenu ??= BuildingCatalogQueryEngine.InScope(
			_snapshot,
			Opened(_query) with { UiCategory = string.Empty, StripTabs = null, SchoolTier = -1 }).ToArray();

		/// <summary>
		/// Whether the tabs and the grouping are decided before the search and ranges: in a menu,
		/// with either set.
		/// </summary>
		/// <remarks>
		/// With no menu open the strip draws nothing, and the open menu is the whole catalog, so
		/// deciding tabs over it would group every branch in the game on each keystroke of a
		/// search for a strip no one sees. There the narrowed sets stand in, as they always did,
		/// and Search everything's grouping follows its matches: there is no menu to keep the
		/// shape of.
		/// </remarks>
		private bool KeepsShape => !string.IsNullOrWhiteSpace(_query.UiMenu) && (HasSearch || HasRanges);

		/// <summary>What the tab rows and the grouping choices are decided over: <see cref="OpenMenu"/> where <see cref="KeepsShape"/>, else the menu set.</summary>
		private BuildingCatalogEntry[] ShapeMenu => KeepsShape ? OpenMenu : MenuSet;

		/// <summary>The menu with the search applied and the metric ranges cleared.</summary>
		private BuildingCatalogEntry[] RangeFreeMenu => _rangeFreeMenu ??= HasSearch
			? BuildingCatalogQueryEngine.InScope(
				OpenMenu,
				BuildingCatalogMetricRange.Clear(_query) with { UiCategory = string.Empty, StripTabs = null, SchoolTier = -1 }).ToArray()
			: OpenMenu;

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

		/// <summary><see cref="TabSet"/> before the search and ranges: which tabs the strip draws.</summary>
		/// <remarks>
		/// A row decides its tabs here and counts them over <see cref="TabSet"/>. Decided over the
		/// narrowed set, a search or range that left one tab hid the row, and with a tab picked
		/// the list went empty with no tab, not even All, left to click (cm-1v2t).
		/// </remarks>
		private BuildingCatalogEntry[] OpenTabSet => _openTabSet ??= KeepsShape
			? BuildingCatalogQueryEngine.InScope(OpenMenu, Opened(_query) with { StripTabs = null }).ToArray()
			: TabSet;

		/// <summary><see cref="TierSet"/> before the search and ranges: which school levels the row draws.</summary>
		private BuildingCatalogEntry[] OpenTierSet => _openTierSet ??= KeepsShape
			? BuildingCatalogQueryEngine.InScope(OpenMenu, Opened(_query) with { SchoolTier = -1, UiCategory = string.Empty }).ToArray()
			: TierSet;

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
		/// heads the branches (RoadsLoneBranches), the menu set itself everywhere else. The second
		/// level's default is judged on the same fold, of the menu before the search and ranges where
		/// <see cref="KeepsShape"/> (cm-smhy); the fold of what they leave can differ, as a branch
		/// they cut to one building folds, but that moves headings, not which level is drawn.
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

		// Content is counted before its own filters run, because they are upstream of
		// InScope and InScope cannot undo them. With nothing on the Content axis ticked
		// the content scope IS the view set. The pack reach decides which packs the
		// Content group offers: those the game's row cannot (cm-q7a2).
		public BuildingCatalogFacetState FacetState => _facets ??= CatalogFacets.BuildFacetState(
			ViewSet,
			_query,
			_contentScope is null ? ViewSet : BuildingCatalogQueryEngine.InScope(_contentScope(), _query),
			_vanillaSelected,
			_modsSelected,
			_packs,
			_selectedPacks);

		/// <summary>
		/// How many assets each of the menu's category tabs holds.
		/// </summary>
		/// <remarks>
		/// Over <see cref="MenuSet"/>, so the category's own axis is excluded and choosing
		/// one tab does not read every other as empty. Search and ranges count; the facet
		/// selections do not. Counted against the category the entry answers to IN THIS MENU
		/// rather than its own UiCategory. Every category the menu holds before the search and
		/// ranges is listed, at 0 where they empty it, so its tab stays drawn (cm-1v2t).
		/// </remarks>
		public IReadOnlyList<MenuCategoryCount> MenuCategoryCounts => _counts ??= ComputeMenuCategoryCounts();

		private string CategoryOf(BuildingCatalogEntry entry) =>
			NetworkMenuExtension.EffectiveCategory(entry, _query.UiMenu) ?? string.Empty;

		private IReadOnlyList<MenuCategoryCount> ComputeMenuCategoryCounts()
		{
			var counts = MenuSet
				.GroupBy(CategoryOf)
				.ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

			return ShapeMenu
				.Select(CategoryOf)
				.Distinct(StringComparer.Ordinal)
				.Select(id => new MenuCategoryCount(id, counts.TryGetValue(id, out var n) ? n : 0))
				.OrderBy(count => count.Id, StringComparer.Ordinal)
				.ToArray();
		}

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
			// category on its own. Over the open menu, so typing does not fold the branches.
			return ShapeMenu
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

			// The menu set narrowed to that category, tier kept, tabs cleared: the tabs from it
			// before the search and ranges, their counts after (cm-1v2t).
			var counts = CountBy(
				BuildingCatalogQueryEngine.InScope(MenuSet, _query with { UiCategory = category, StripTabs = null }),
				entry => entry.DevTreeBranch ?? string.Empty);
			var tabs = BuildingCatalogQueryEngine
				.InScope(ShapeMenu, Opened(_query) with { UiCategory = category, StripTabs = null })
				.GroupBy(entry => entry.DevTreeBranch ?? string.Empty)
				.Where(group => group.Key.Length > 0)
				.OrderBy(group => group.Min(entry => entry.DevTreeBranchDepth))
				.ThenBy(group => group.Key, StringComparer.Ordinal)
				.Select(group => new MenuBranchCount(
					group.Key,
					CountOf(counts, group.Key),
					BranchIcon(category, group.Key) ?? CatalogStripTabs.TabIcon(group, authored: true)))
				.ToArray();

			// These tabs share one category by construction, so the category glyph would
			// otherwise repeat across all of them.
			return Disambiguate(tabs, tab => BranchIcon(category, tab.Id, allowCategoryGlyph: false));
		}

		public IReadOnlyList<MenuCategoryTabs> ExpandedCategories => _expanded ??= ComputeExpandedCategories();

		private IReadOnlyList<MenuCategoryTabs> ComputeExpandedCategories()
		{
			var density = CatalogStripTabs.BuildDensityTabs(ShapeMenu, _query.UiMenu, countedOver: KeepsShape ? MenuSet : null);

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
		/// Judged before the search and ranges, so neither can take the row away (cm-1v2t).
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
				// Sized over the open set too, so the axis cannot flip while the player types.
				var tabs = StripTabsFor(OpenTabSet, OpenTabSet, axis);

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

			var tabs = StripTabsFor(OpenTabSet, TabSet, axis);

			if (axis != StripAxes.AssetType)
			{
				return tabs;
			}

			// The tab set narrowed to the entries answering to the Buildings tab.
			var buildingNodes = StripTabsFor(
				OpenTabSet.Where(entry => BuildingCatalogQueryEngine.StripMatches(entry, StripAxes.BuildingValue)).ToArray(),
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

		/// <summary>The tabs <paramref name="shape"/> splits into on <paramref name="axis"/>, counted over <paramref name="counted"/>.</summary>
		/// <remarks>
		/// Ordered by the shape's own sizes, so a tab does not move under the cursor while the
		/// player types (cm-1v2t).
		/// </remarks>
		private IReadOnlyList<MenuBranchCount> StripTabsFor(
			IEnumerable<BuildingCatalogEntry> shape,
			IEnumerable<BuildingCatalogEntry> counted,
			string axis)
		{
			var counts = ReferenceEquals(shape, counted)
				? null
				: CountBy(counted, entry => BuildingCatalogQueryEngine.StripValue(entry, axis));
			var tabs = shape
				.GroupBy(entry => BuildingCatalogQueryEngine.StripValue(entry, axis))
				.Where(group => group.Key.Length > 0)
				.Select(group => new
				{
					Tab = new MenuBranchCount(
						group.Key,
						counts is null ? group.Count() : CountOf(counts, group.Key),
						StripIcon(axis, group.Key) ?? CatalogStripTabs.TabIcon(group, axis == StripAxes.Development)),
					Depth = group.Min(entry => entry.DevTreeBranchDepth),
					Size = group.Count(),
				})
				.OrderBy(x => axis == StripAxes.Development ? x.Depth : 0)
				.ThenByDescending(x => axis == StripAxes.Development ? 0 : x.Size)
				.ThenBy(x => x.Tab.Id, StringComparer.Ordinal)
				.Select(x => x.Tab)
				.ToArray();

			return Disambiguate(tabs, tab => StripIcon(axis, tab.Id, allowCategoryGlyph: false));
		}

		private static Dictionary<string, int> CountBy(
			IEnumerable<BuildingCatalogEntry> entries,
			Func<BuildingCatalogEntry, string> key) =>
			entries.GroupBy(key).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

		private static int CountOf(Dictionary<string, int> counts, string key) =>
			counts.TryGetValue(key, out var n) ? n : 0;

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
		/// The menu whatever the player has narrowed: no category, tab, tier, search, ranges or facets, and
		/// the content-free projection where a Content tick (a pack, Base game, Mods or a DLC) narrowed
		/// it. What a tab's icon is chosen from, so it names the same thing in every state.
		/// </summary>
		private BuildingCatalogEntry[] WholeMenu => _wholeMenu ??= BuildingCatalogQueryEngine
			.InScope(
				// The open menu is the one walk over the snapshot; only a Content
				// tick makes a second projection worth reading. Ranges cleared
				// as well as the search, or a range could swap a tab's picture.
				_contentScope?.Invoke() ?? ShapeMenu,
				Opened(_query) with { UiCategory = string.Empty, StripTabs = null, SchoolTier = -1 })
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
				.InScope(WholeMenu, Opened(_query) with { UiCategory = category, StripTabs = null, SchoolTier = -1 })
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

		/// <summary>The school-level tabs: those the menu holds before the search and ranges, counted after (cm-1v2t).</summary>
		public IReadOnlyList<MenuBranchCount> SchoolTierCounts => _tiers ??= ComputeSchoolTierCounts();

		private IReadOnlyList<MenuBranchCount> ComputeSchoolTierCounts()
		{
			var counts = CountBy(TierSet.Where(entry => SchoolTierId(entry) is not null), entry => SchoolTierId(entry)!);

			return OpenTierSet
				.Where(entry => SchoolTierId(entry) is not null)
				.GroupBy(entry => entry.EducationLevel.GetValueOrDefault())
				.Select(group => new MenuBranchCount(
					SchoolTierId(group.First())!,
					CountOf(counts, SchoolTierId(group.First())!),
					CatalogStripTabs.SchoolTierIcon,
					BuildingCatalogGrouping.SchoolTierLabel(group.Key, _schoolTierNames) ?? string.Empty))
				.OrderBy(count => count.Id, StringComparer.Ordinal)
				.ToArray();
		}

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
