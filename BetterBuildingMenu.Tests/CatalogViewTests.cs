using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Services;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The view answers, from one pass, what the static helpers answer over the same
	/// scope: equivalence against them, not a re-specification.
	/// </summary>
	public sealed class CatalogViewTests
	{
		private static BuildingCatalogEntry Entry(int id, string name, string category, string menu, string uiCategory) =>
			TestEntries.Make(id, name, category: category, subCategory: category + "_Any", lotWidth: 2, lotDepth: 2)
				with { UiMenu = menu, UiCategory = uiCategory };

		private static readonly BuildingCatalogEntry[] Fixture =
		{
			Entry(1, "Small Road", "Networks", "Roads", "RoadsSmallRoads") with { DevTreeBranch = "Basic", DevTreeBranchDepth = 0 },
			Entry(2, "Highway", "Networks", "Roads", "RoadsHighways") with { DevTreeBranch = "Highways", DevTreeBranchDepth = 1 },
			Entry(3, "Wind Turbine", "ServiceBuildings", "Electricity", "Electricity") with { DevTreeBranch = "Electricity", DevTreeBranchDepth = 0, Capacity = 10 },
			Entry(4, "Coal Plant", "ServiceBuildings", "Electricity", "Electricity") with { DevTreeBranch = "Electricity", DevTreeBranchDepth = 0, Capacity = 20 },
			Entry(5, "Gas Plant", "ServiceBuildings", "Electricity", "Electricity") with { DevTreeBranch = "Gas Power Plant", DevTreeBranchDepth = 1, Capacity = 30 },
			Entry(6, "High School", "ServiceBuildings", "Education & Research", "Education") with { EducationLevel = 2 },
		};

		[Theory]
		[InlineData("")]
		[InlineData("plant")]
		[InlineData("plant gas")]
		[InlineData("nothing")]
		public void TotalCountIsThePagesTotal(string search)
		{
			// The "matches elsewhere" notice reads TotalCount, which counts without ordering or
			// labelling a page.
			var query = new BuildingCatalogQuery(SearchText: search, Limit: 1);

			Assert.Equal(new CatalogView(Fixture, query).Page.TotalCount, new CatalogView(Fixture, query).TotalCount);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void TheContentFacetShowsTheGamesVanillaToggle(bool vanillaSelected)
		{
			// The adapter reads the toggle from the toolbar selection the asset menu holds and
			// hands it to the view; the view must pass it on to the facet it builds.
			var baseGame = Entry(1, "Clinic", "ServiceBuildings", "Health & Deathcare", "Healthcare")
				with { DlcId = GameDlcIds.BaseGame.ToString(System.Globalization.CultureInfo.InvariantCulture) };
			var sanFrancisco = Entry(2, "Cable Car", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DlcId = "1" };

			var view = new CatalogView(new[] { baseGame, sanFrancisco }, new BuildingCatalogQuery(), vanillaSelected: vanillaSelected);

			var content = view.FacetState.Groups.Single(group => group.Id == FacetIds.Content);
			Assert.Equal(vanillaSelected, content.Options.Single(option => option.Id == ContentOption.Vanilla).Selected);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void TheContentFacetShowsTheGamesModsToggle(bool modsSelected)
		{
			// Source folded into Content (cm-0rp6.9): mods are the game's Mods toggle, mirrored
			// here as the base game is, and offered only where some asset answers to it.
			var baseGame = Entry(1, "Clinic", "ServiceBuildings", "Health & Deathcare", "Healthcare")
				with { DlcId = GameDlcIds.BaseGame.ToString(System.Globalization.CultureInfo.InvariantCulture) };
			var modded = Entry(2, "Mod Clinic", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { IsModAsset = true };

			var view = new CatalogView(new[] { baseGame, modded }, new BuildingCatalogQuery(), modsSelected: modsSelected);

			var content = view.FacetState.Groups.Single(group => group.Id == FacetIds.Content);
			var mods = content.Options.Single(option => option.Id == ContentOption.Mods);
			Assert.Equal(modsSelected, mods.Selected);
			// After the base game, as the game's own row orders them.
			Assert.Equal(new[] { ContentOption.Vanilla, ContentOption.Mods }, content.Options.Select(option => option.Id).ToArray());
		}

		[Fact]
		public void TheModsOptionIsAbsentWithoutModAssetsUnlessTicked()
		{
			var baseGame = Entry(1, "Clinic", "ServiceBuildings", "Health & Deathcare", "Healthcare")
				with { DlcId = GameDlcIds.BaseGame.ToString(System.Globalization.CultureInfo.InvariantCulture) };
			var sanFrancisco = Entry(2, "Cable Car", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DlcId = "1" };

			Assert.DoesNotContain(ContentOption.Mods,
				FacetOptionIds(new CatalogView(new[] { baseGame, sanFrancisco }, new BuildingCatalogQuery())));
			// Ticked in the game's row with nothing to show, it stays so it can be unticked here.
			Assert.Contains(ContentOption.Mods,
				FacetOptionIds(new CatalogView(new[] { baseGame, sanFrancisco }, new BuildingCatalogQuery(), modsSelected: true)));
		}

		[Fact]
		public void PackOptionsComeFromThePackUnfilteredScope()
		{
			// Ticking Pack 4212 narrows the projection itself, upstream of the view; counted over
			// what it left, the group could offer only the pack already chosen (cm-q7a2).
			var chosen = Entry(1, "Beach Hotel", "ServiceBuildings", "Zones", "Residential") with { AssetPackIndices = new[] { 4212 } };
			var other = Entry(2, "Motel", "ServiceBuildings", "Zones", "Commercial") with { AssetPackIndices = new[] { 4213 } };
			var reach = new AssetPackReach(
				new Dictionary<int, AssetPackChoice>
				{
					[4212] = new(4212, 1, "Beach"),
					[4213] = new(4213, 2, "Hotels"),
				},
				System.Array.Empty<int>());

			var view = new CatalogView(
				new[] { chosen },
				new BuildingCatalogQuery(UiMenu: "Zones"),
				contentScope: () => new[] { chosen, other },
				packs: reach,
				selectedPacks: new[] { 4212 });

			var ids = FacetOptionIds(view);
			Assert.Contains("pack:4213:2", ids);
			Assert.True(view.FacetState.Groups.Single(group => group.Id == FacetIds.Content)
				.Options.Single(option => option.Id == "pack:4212:1").Selected);
		}

		private static string[] FacetOptionIds(CatalogView view) =>
			view.FacetState.Groups.Single(group => group.Id == FacetIds.Content).Options.Select(option => option.Id).ToArray();

		[Fact]
		public void AStripTabKeepsItsIconWhenANarrowingRemovesTheAssetItCameFrom()
		{
			// A tab's icon comes from the whole menu, not from whichever asset
			// survives a narrowing. The fixture is a service menu with one category,
			// so the strip's axis is the development tree.
			var alpha = Entry(1, "Alpha Clinic", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Hospital", DevTreeBranchDepth = 0, Thumbnail = "alpha.png", UiCategoryPriority = 0 };
			var beta = Entry(2, "Beta Ward", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Hospital", DevTreeBranchDepth = 0, Thumbnail = "beta.png", UiCategoryPriority = 1 };
			var ferry = Entry(3, "Crematorium", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Deathcare", DevTreeBranchDepth = 1, Thumbnail = "crem.png" };
			var whole = new[] { alpha, beta, ferry };

			var open = new CatalogView(whole, new BuildingCatalogQuery(UiMenu: "Health & Deathcare"));
			var roadOpen = open.StripTabs.Single(tab => tab.Id == "Hospital");
			Assert.Equal(2, roadOpen.Count);
			Assert.Equal("alpha.png", roadOpen.Icon);

			// The toolbar's pack selection narrows the projection itself; the view
			// is then handed the content-free projection for exactly this.
			var packed = new CatalogView(new[] { beta, ferry }, new BuildingCatalogQuery(UiMenu: "Health & Deathcare"), contentScope: () => whole);
			var roadPacked = packed.StripTabs.Single(tab => tab.Id == "Hospital");
			Assert.Equal(1, roadPacked.Count);
			Assert.Equal("alpha.png", roadPacked.Icon);
		}

		[Fact]
		public void AnAuthoredTabWithNoBranchIconDrawsTheCategoryGlyphNotAPhotograph()
		{
			// A single-asset category still belongs in a row of flat glyphs, not a
			// building render.
			var lone = new[]
			{
				TestEntries.Make(
					9, "Parking Hall", "ParkingHall02", subCategory: "ServiceBuildings_Transportation",
					lotWidth: 4, lotDepth: 4, hasParking: true, thumbnail: "ParkingHall02?width=128")
					with { FallbackThumbnail = "Media/Game/Icons/Parking.svg", DevTreeBranch = "Parking", DevTreeBranchIcon = null },
			};

			Assert.Equal("Media/Game/Icons/Parking.svg", CatalogStripTabs.TabIcon(lone, authored: true));
			// The asset-type row keeps the representative picture: a water pipe is
			// a serviceable picture of "Networks".
			Assert.Equal("ParkingHall02?width=128", CatalogStripTabs.TabIcon(lone, authored: false));
			// And an authored branch icon still wins over both — unless it holds the
			// asset's own render, which is a photograph rather than an icon.
			Assert.Equal("branch.svg", CatalogStripTabs.TabIcon(new[] { lone[0] with { DevTreeBranchIcon = "branch.svg" } }, authored: true));
			Assert.Equal("Media/Game/Icons/Parking.svg", CatalogStripTabs.TabIcon(new[] { lone[0] with { DevTreeBranchIcon = "thumbnail://ThumbnailCamera/BuildingPrefab/ParkingHall02?width=128" } }, authored: true));
		}

		[Fact]
		public void ATabsGlyphBreaksAPriorityTieByThePlaceInTheStrip()
		{
			// Two categories at one priority, as a tie in the game's strip: the glyph
			// comes from the one the strip draws first, not the first by name.
			var alpha = TestEntries.Make(1, "Alpha", subCategory: "ServiceBuildings_Transportation", lotWidth: 2, lotDepth: 2, thumbnail: "alpha.png")
				with { UiCategoryPriority = 70, UiCategoryTab = 5, FallbackThumbnail = "alpha.svg" };
			var beta = alpha with { Id = 2, PrefabName = "Beta", Name = "Beta", Thumbnail = "beta.png", UiCategoryTab = 2, FallbackThumbnail = "beta.svg" };

			Assert.Equal("beta.png", CatalogStripTabs.TabIcon(new[] { alpha, beta }, authored: false));
			Assert.Equal("beta.svg", CatalogStripTabs.TabIcon(new[] { alpha, beta }, authored: true));
		}

		/// <summary>Counts enumerations; the count is the fact under test.</summary>
		private sealed class CountingList : IReadOnlyList<BuildingCatalogEntry>
		{
			private readonly BuildingCatalogEntry[] _items;
			public int Walks { get; private set; }
			public CountingList(BuildingCatalogEntry[] items) => _items = items;
			public BuildingCatalogEntry this[int index] => _items[index];
			public int Count => _items.Length;
			public IEnumerator<BuildingCatalogEntry> GetEnumerator() { Walks++; return ((IEnumerable<BuildingCatalogEntry>)_items).GetEnumerator(); }
			IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
		}

		[Fact]
		public void TheSetsAreTheScopesTheAdapterUsedToRecompute()
		{
			var query = new BuildingCatalogQuery(UiMenu: "Roads", UiCategory: "RoadsHighways", StripTabs: new[] { "Highways" });
			var view = new CatalogView(Fixture, query);

			Assert.Equal(
				BuildingCatalogQueryEngine.InScope(Fixture, query with { UiCategory = "", StripTabs = null, SchoolTier = -1 }).Select(e => e.Id),
				view.MenuSet.Select(e => e.Id));
			Assert.Equal(
				BuildingCatalogQueryEngine.InScope(Fixture, query).Select(e => e.Id),
				view.ViewSet.Select(e => e.Id));
			Assert.Equal(
				BuildingCatalogQueryEngine.InScope(Fixture, query with { StripTabs = null }).Select(e => e.Id),
				view.TabSet.Select(e => e.Id));
			Assert.Equal(new[] { 1, 2 }, view.MenuSet.Select(e => e.Id));
			Assert.Equal(new[] { 2 }, view.ViewSet.Select(e => e.Id));
		}

		private static readonly BuildingCatalogEntry[] RangeFixture =
		{
			Entry(1, "Wind Turbine", "ServiceBuildings", "Electricity", "Electricity") with { Capacity = 10, Workers = 5 },
			Entry(2, "Coal Plant", "ServiceBuildings", "Electricity", "Electricity") with { Capacity = 20, Workers = 50 },
			Entry(3, "Gas Plant", "ServiceBuildings", "Electricity", "Electricity") with { Capacity = 30, Workers = 100 },
			Entry(4, "Control Hut", "ServiceBuildings", "Electricity", "Electricity") with { Workers = 2, Upkeep = 7 },
		};

		[Fact]
		public void BoundsDescribeTheMenuWhateverRangeIsSet()
		{
			// cm-gdyw. An untouched field shows its bound and sends it back as a real limit
			// when the player types into the other end, so bounds narrowed by ANOTHER
			// metric's range left a limit the player never typed: Capacity at most 15 showed
			// Workers 5 to 5, typing a Workers minimum sent a maximum of 5, and clearing
			// Capacity then still hid every plant with more than five workers.
			var ranged = new CatalogView(RangeFixture, new BuildingCatalogQuery(UiMenu: "Electricity", MaxCapacity: 15));
			var open = new CatalogView(RangeFixture, new BuildingCatalogQuery(UiMenu: "Electricity"));

			Assert.Equal(new[] { 1 }, ranged.Page.Items.Select(e => e.Id));
			Assert.Equal(open.MetricBounds, ranged.MetricBounds);
			Assert.Equal(2, ranged.MetricBounds.MinWorkers);
			Assert.Equal(100, ranged.MetricBounds.MaxWorkers);
			Assert.Equal(30, ranged.MetricBounds.MaxCapacity);
		}

		[Fact]
		public void TableColumnsDoNotDropWithARange()
		{
			// A range rejects every entry without a figure for its metric, so the columns only
			// those entries fill went with them; the header is read by, not filtered by.
			var ranged = new CatalogView(RangeFixture, new BuildingCatalogQuery(UiMenu: "Electricity", MinCapacity: 15));
			var open = new CatalogView(RangeFixture, new BuildingCatalogQuery(UiMenu: "Electricity"));

			Assert.Contains("upkeep", open.TableColumns);
			Assert.Equal(open.TableColumns, ranged.TableColumns);
		}

		[Fact]
		public void PageBoundsAndFacetsComeFromTheSameSetsTheAdapterUsed()
		{
			var query = new BuildingCatalogQuery(UiMenu: "Electricity", MinCapacity: 15);
			var view = new CatalogView(Fixture, query);

			Assert.Equal(
				BuildingCatalogQueryEngine.Query(Fixture, query).Items.Select(e => e.Id),
				view.Page.Items.Select(e => e.Id));
			Assert.Equal(new[] { 4, 5 }, view.Page.Items.Select(e => e.Id));
			Assert.Equal(
				CatalogFacets.MetricBoundsOf(BuildingCatalogQueryEngine.InScope(Fixture, BuildingCatalogMetricRange.Clear(query))),
				view.MetricBounds);
			Assert.Equal(
				CatalogFacets.BuildFacetState(BuildingCatalogQueryEngine.InScope(Fixture, query), query).Groups.Select(g => g.Id),
				view.FacetState.Groups.Select(g => g.Id));
		}

		[Fact]
		public void CountsStripAndTiersMatchTheOldDerivations()
		{
			var roads = new CatalogView(Fixture, new BuildingCatalogQuery(UiMenu: "Roads"));
			Assert.Equal(new[] { ("RoadsHighways", 1), ("RoadsSmallRoads", 1) }, roads.MenuCategoryCounts.Select(c => (c.Id, c.Count)));
			// Two categories, neither with two branches: nothing expanded, no axis, no tabs.
			Assert.Equal(string.Empty, roads.ExpandedCategoryId);
			Assert.Equal(string.Empty, roads.StripAxis);
			Assert.Empty(roads.StripTabs);
			Assert.Empty(roads.ExpandedCategories);

			var electricity = new CatalogView(Fixture, new BuildingCatalogQuery(UiMenu: "Electricity"));
			// One category, two branches: the development axis, tabs by depth then name.
			Assert.Equal(StripAxes.Development, electricity.StripAxis);
			Assert.Equal(new[] { ("Electricity", 2), ("Gas Power Plant", 1) }, electricity.StripTabs.Select(t => (t.Id, t.Count)));
			Assert.Empty(electricity.SchoolTierCounts);

			var education = new CatalogView(Fixture, new BuildingCatalogQuery(UiMenu: "Education & Research"));
			Assert.Equal(new[] { ("2", 1) }, education.SchoolTierCounts.Select(t => (t.Id, t.Count)));
		}

		public static IEnumerable<object?[]> NarrowedElectricity()
		{
			// Each leaves the Electricity branch alone, or the Gas one, or nothing in the picked tab.
			yield return new object?[] { null, null, 15.0, 1, 0 };
			yield return new object?[] { null, "gas", null, 0, 1 };
			yield return new object?[] { "Gas Power Plant", null, 25.0, 2, 0 };
			yield return new object?[] { "Gas Power Plant", "coal", null, 1, 0 };
		}

		[Theory]
		[MemberData(nameof(NarrowedElectricity))]
		public void TheStripKeepsItsTabsWhateverTheSearchOrRangesLeave(
			string? tab, string? search, double? maxCapacity, int electricity, int gas)
		{
			// cm-1v2t. Decided over what the search and ranges left, one tab left meant no
			// strip; with a tab picked, the list went empty and no tab, not even All, was left
			// to click. The tabs come from the menu, their counts from the narrowed list.
			var query = new BuildingCatalogQuery(
				UiMenu: "Electricity",
				StripTabs: tab is null ? null : new[] { tab },
				SearchText: search ?? string.Empty,
				MaxCapacity: maxCapacity);
			var view = new CatalogView(Fixture, query);

			Assert.Equal(StripAxes.Development, view.StripAxis);
			Assert.Equal(
				new[] { ("Electricity", electricity), ("Gas Power Plant", gas) },
				view.StripTabs.Select(t => (t.Id, t.Count)));
		}

		[Fact]
		public void ACategoryTheSearchEmptiesIsListedAtZero()
		{
			// The UI draws a vanilla category tab only when the counts list it; one the
			// search emptied must stay listed, or the picked tab goes as the player types.
			var view = new CatalogView(Fixture, new BuildingCatalogQuery(UiMenu: "Roads", UiCategory: "RoadsSmallRoads", SearchText: "highway"));

			Assert.Equal(
				new[] { ("RoadsHighways", 1), ("RoadsSmallRoads", 0) },
				view.MenuCategoryCounts.Select(c => (c.Id, c.Count)));
			Assert.Empty(view.Page.Items);
		}

		[Fact]
		public void SchoolLevelsStayWhenTheSearchLeavesOne()
		{
			var entries = new[]
			{
				Entry(1, "Elementary School", "ServiceBuildings", "Education & Research", "Education") with { EducationLevel = 1 },
				Entry(2, "High School", "ServiceBuildings", "Education & Research", "Education") with { EducationLevel = 2 },
			};
			var view = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Education & Research", SchoolTier: 1, SearchText: "high"));

			Assert.Equal(new[] { ("1", 0), ("2", 1) }, view.SchoolTierCounts.Select(t => (t.Id, t.Count)));
		}

		[Fact]
		public void ACategorysBranchTabsStayWhenTheSearchLeavesOne()
		{
			var entries = new[]
			{
				Entry(1, "Clinic", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Healthcare", DevTreeBranchDepth = 0 },
				Entry(2, "Hospital", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Hospitals", DevTreeBranchDepth = 1 },
				Entry(3, "Cemetery", "ServiceBuildings", "Health & Deathcare", "Deathcare") with { DevTreeBranch = "Deathcare", DevTreeBranchDepth = 0 },
			};
			var view = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Health & Deathcare", StripTabs: new[] { "Healthcare" }, SearchText: "hospital"));

			Assert.Equal("Healthcare", view.ExpandedCategoryId);
			Assert.Equal(
				new[] { ("Healthcare", 0), ("Hospitals", 1) },
				view.ExpandedCategories.Single().Tabs.Select(t => (t.Id, t.Count)));
		}

		[Fact]
		public void DensityTabsStayWhenTheSearchLeavesOne()
		{
			BuildingCatalogEntry Zone(int id, string name, BetterBuildingMenu.Domain.Enums.ZoneTypeFilter density) =>
				Entry(id, name, "Zones", "Zones", "ZonesResidential") with { ZoneType = density };
			var entries = new[]
			{
				Zone(1, "Row House", BetterBuildingMenu.Domain.Enums.ZoneTypeFilter.Low),
				Zone(2, "Tower", BetterBuildingMenu.Domain.Enums.ZoneTypeFilter.High),
			};
			var open = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Zones"));
			var searched = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Zones", SearchText: "tower"));

			Assert.Equal(
				open.ExpandedCategories.Single().Tabs.Select(t => t.Id),
				searched.ExpandedCategories.Single().Tabs.Select(t => t.Id));
			Assert.Equal(new[] { 0, 1 }, searched.ExpandedCategories.Single().Tabs.Select(t => t.Count));
		}

		[Fact]
		public void TabIconsDoNotChangeWithARange()
		{
			// The icons are chosen from the whole menu so a filter cannot relabel a tab; a range
			// is a filter too. Wind's icon is the branch's first; a range without Wind left Coal's.
			var entries = Fixture
				.Select(e => e.Id == 3 ? e with { DevTreeBranchIcon = "wind.svg" } : e.Id == 4 ? e with { DevTreeBranchIcon = "coal.svg" } : e)
				.ToArray();
			var open = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Electricity"));
			var ranged = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Electricity", MinCapacity: 15));

			Assert.Equal("wind.svg", open.StripTabs.First().Icon);
			Assert.Equal(open.StripTabs.Select(t => t.Icon), ranged.StripTabs.Select(t => t.Icon));
		}

		[Fact]
		public void BranchTabIconsDoNotChangeWithARange()
		{
			// The branch tabs of an expanded category pick their icon from the whole category;
			// BranchIcon put the ranges back, so a range that dropped the first clinic swapped it.
			var entries = new[]
			{
				Entry(1, "Clinic A", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Healthcare", Capacity = 10, Thumbnail = "a.png" },
				Entry(2, "Clinic B", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Healthcare", Capacity = 20, Thumbnail = "b.png" },
				Entry(3, "Hospital", "ServiceBuildings", "Health & Deathcare", "Healthcare") with { DevTreeBranch = "Hospitals", DevTreeBranchDepth = 1, Capacity = 30, Thumbnail = "h.png" },
				Entry(4, "Cemetery", "ServiceBuildings", "Health & Deathcare", "Deathcare") with { DevTreeBranch = "Deathcare" },
			};
			var open = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Health & Deathcare"));
			var ranged = new CatalogView(entries, new BuildingCatalogQuery(UiMenu: "Health & Deathcare", MinCapacity: 15));

			Assert.Equal(
				open.ExpandedCategories.Single().Tabs.Select(t => t.Icon),
				ranged.ExpandedCategories.Single().Tabs.Select(t => t.Icon));
		}

		[Fact]
		public void WithNoMenuASearchStillNarrowsTheTabs()
		{
			// No strip is drawn without a menu, and the open set there is the whole catalog:
			// keeping its shape would group every branch in the game on each keystroke.
			var view = new CatalogView(Fixture, new BuildingCatalogQuery(SearchText: "gas"));

			Assert.Equal(new[] { ("Electricity", 1) }, view.MenuCategoryCounts.Select(c => (c.Id, c.Count)));
		}

		/// <summary>A view resolved as BuildingMenuUISystem resolves it: the choice, held to what the menu offers.</summary>
		private static CatalogView Resolved(IReadOnlyList<BuildingCatalogEntry> snapshot, BuildingCatalogQuery query) =>
			new(snapshot, query, groupByResolver: built => BuildingCatalogGrouping.Effective(
				query.GroupBy, false, built.StripAxis, false, built.GroupDimensions));

		public static IEnumerable<object?[]> NarrowedElectricityGrouping()
		{
			// Each leaves one branch, so Development no longer splits what is left.
			foreach (var groupBy in new[] { "", BuildingCatalogGrouping.Development })
			{
				yield return new object?[] { groupBy, null, 15.0 };
				yield return new object?[] { groupBy, "gas", null };
			}
		}

		[Theory]
		[MemberData(nameof(NarrowedElectricityGrouping))]
		public void TheGroupingStaysWhateverTheSearchOrRangesLeave(string groupBy, string? search, double? maxCapacity)
		{
			// cm-smhy. The picker's choices were judged over what the search and ranges left:
			// one branch left and Development was no longer offered, so the page fell to None
			// and lost its headings, and the picker read None, until the range was cleared.
			var open = Resolved(Fixture, new BuildingCatalogQuery(UiMenu: "Electricity", GroupBy: groupBy));
			var narrowed = Resolved(Fixture, new BuildingCatalogQuery(
				UiMenu: "Electricity", GroupBy: groupBy, SearchText: search ?? string.Empty, MaxCapacity: maxCapacity));

			Assert.Equal(BuildingCatalogGrouping.Development, open.EffectiveGroupBy);
			Assert.Equal(open.GroupDimensions, narrowed.GroupDimensions);
			Assert.Equal(BuildingCatalogGrouping.Development, narrowed.EffectiveGroupBy);
			Assert.All(narrowed.Page.Items, entry => Assert.NotEmpty(entry.GroupPath ?? System.Array.Empty<string>()));
		}

		private static readonly BuildingCatalogEntry[] RoadsTypes =
		{
			TestEntries.Make(30, "Avenue", category: "Networks", subCategory: "Networks_Roads") with
			{
				UiMenu = "Roads", UiCategory = "RoadsMediumRoads", DevTreeBranch = "Basic",
			},
			TestEntries.Make(31, "Avenue Bridge", category: "Networks", subCategory: "Networks_Bridges") with
			{
				UiMenu = "Roads", UiCategory = "RoadsMediumRoads", DevTreeBranch = "Grand Bridge",
			},
		};

		[Theory]
		[InlineData("", BuildingCatalogGrouping.SubCategory)]
		[InlineData(BuildingCatalogGrouping.Development, BuildingCatalogGrouping.Development)]
		public void TheSecondLevelStaysWhateverTheSearchLeaves(string thenBy, string expected)
		{
			// cm-smhy. Roads reads by Type where Type splits the menu; judged over the search's
			// matches, "bridge" left one type and the second level changed as the player typed.
			// A second level the player picked went the same way, no longer offered.
			var query = new BuildingCatalogQuery(UiMenu: "Roads", GroupBy: BuildingCatalogGrouping.MenuCategory, ThenBy: thenBy);
			var open = new CatalogView(RoadsTypes, query);
			var searched = new CatalogView(RoadsTypes, query with { SearchText = "bridge" });

			Assert.Equal(expected, open.EffectiveThenBy);
			Assert.Equal(new[] { 31 }, searched.Page.Items.Select(e => e.Id));
			Assert.Equal(expected, searched.EffectiveThenBy);
		}

		[Fact]
		public void TheGroupingStillFollowsTheTabPicked()
		{
			// Only the search and ranges are set aside: the tab is the player choosing a smaller
			// menu, and Parking's default second level is what its buildings park.
			var lot = TestEntries.Make(40, "Small Parking Lot", category: "Networks", subCategory: "Networks_Roads") with
			{
				UiMenu = "Roads", UiCategory = "RoadsParking", ParkingVehicles = new[] { "Vehicles" },
			};
			var set = RoadsTypes.Concat(new[]
			{
				lot,
				lot with { Id = 41, Name = "Bicycle Parking Hall", ParkingVehicles = new[] { "Bicycles" } },
			}).ToArray();
			var query = new BuildingCatalogQuery(UiMenu: "Roads", UiCategory: "RoadsParking", GroupBy: BuildingCatalogGrouping.MenuCategory);

			Assert.Equal(BuildingCatalogGrouping.Vehicle, new CatalogView(set, query).EffectiveThenBy);
			Assert.Equal(BuildingCatalogGrouping.Vehicle, new CatalogView(set, query with { SearchText = "hall" }).EffectiveThenBy);
		}

		[Theory]
		[InlineData(false, false)]
		[InlineData(true, false)]
		[InlineData(false, true)]
		[InlineData(true, true)]
		public void EveryPropertyWalksTheSnapshotOnce(bool ranged, bool searched)
		{
			// The point of the view: one pass over the snapshot per refresh, plus
			// cheap passes over the much smaller menu set. A range or search too: the
			// open menu the tabs and bounds are taken from is that pass (cm-gdyw, cm-1v2t).
			var counting = new CountingList(Fixture);
			var query = new BuildingCatalogQuery(UiMenu: "Electricity", MinCapacity: ranged ? 15 : null, SearchText: searched ? "plant" : string.Empty);
			var view = new CatalogView(counting, query);
			// Category grouping too, so the second level's default is judged over its fold (cm-smhy).
			var groupedCounting = new CountingList(Fixture);
			var grouped = new CatalogView(groupedCounting, query with { GroupBy = BuildingCatalogGrouping.MenuCategory });

			_ = grouped.GroupDimensions; _ = grouped.EffectiveThenBy; _ = grouped.Page;
			Assert.Equal(1, groupedCounting.Walks);

			_ = view.GroupDimensions; _ = view.EffectiveThenBy;
			_ = view.Page; _ = view.MetricBounds; _ = view.TableColumns; _ = view.FacetState; _ = view.MenuCategoryCounts;
			_ = view.StripAxis; _ = view.StripTabs; _ = view.ExpandedCategories; _ = view.SchoolTierCounts;
			_ = view.StripAxis; _ = view.MenuCategoryCounts; _ = view.Page;

			Assert.Equal(1, counting.Walks);
		}
	}
}
