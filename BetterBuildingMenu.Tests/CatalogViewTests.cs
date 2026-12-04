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
			// is then handed the pack-ignored projection for exactly this.
			var packed = new CatalogView(new[] { beta, ferry }, new BuildingCatalogQuery(UiMenu: "Health & Deathcare"), packScope: () => whole);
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

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void EveryPropertyWalksTheSnapshotOnce(bool ranged)
		{
			// The point of the view: one pass over the snapshot per refresh, plus
			// cheap passes over the much smaller menu set. A range too: the bounds'
			// range-free set is taken from the same pass (cm-gdyw).
			var counting = new CountingList(Fixture);
			var query = new BuildingCatalogQuery(UiMenu: "Electricity", MinCapacity: ranged ? 15 : null);
			var view = new CatalogView(counting, query);

			_ = view.Page; _ = view.MetricBounds; _ = view.TableColumns; _ = view.FacetState; _ = view.MenuCategoryCounts;
			_ = view.StripAxis; _ = view.StripTabs; _ = view.ExpandedCategories; _ = view.SchoolTierCounts;
			_ = view.StripAxis; _ = view.MenuCategoryCounts; _ = view.Page;

			Assert.Equal(1, counting.Walks);
		}
	}
}
