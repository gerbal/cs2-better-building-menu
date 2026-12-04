using System.Linq;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;
using BetterBuildingMenu.Services;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// The Transportation menu's own grouping, as the player meets it with no pick of their own: a
	/// mode's tab labels its tiers in the order the mode is built, as 0.2.x headed them, and All
	/// names each mode. Every other menu's tab still names nothing but its locked rows.
	/// </summary>
	/// <remarks>See docs/design-notes.md, "Transit tiers" and "Label plates".</remarks>
	public sealed class TransitTabTiersTests
	{
		private static BuildingCatalogEntry Entry(int id, string menu, string tab, int tabIndex, string subCategory, string subCategoryLabel, string? role, int order) =>
			new BuildingCatalogEntry(
				Id: id, PrefabName: "Prefab" + id, Name: "Asset " + id, Category: "ServiceBuildings", SubCategory: subCategory,
				Thumbnail: "", LotWidth: 0, LotDepth: 0, BuildingLevel: 0, ZoneType: ZoneTypeFilter.Any,
				HasParking: false, IsVanilla: true, PdxModsId: "", BuildingType: role)
			with { UiMenu = menu, UiCategory = tab, UiCategoryTab = tabIndex, SubCategoryLabel = subCategoryLabel, UIOrder = order };

		private static BuildingCatalogEntry Train(int id, string subCategory, string subCategoryLabel, string? role, int order) =>
			Entry(id, "Transportation", "TransportationTrain", 0, subCategory, subCategoryLabel, role, order);

		private static BuildingCatalogEntry Taxi(int id, string? role, int order) =>
			Entry(id, "Transportation", "TransportationTaxi", 2, "ServiceBuildings_Transportation", "Transportation", role, order);

		private static readonly string[] TransportTabs = { "TransportationTrain", "TransportationTram", "TransportationTaxi" };

		/// <summary>
		/// The Train tab in the game's own order, which puts the depot first and the track last; two
		/// Tram rows; and a Taxi tab of stations alone, a tab of one tier.
		/// </summary>
		private static readonly BuildingCatalogEntry[] Transportation =
		{
			Train(1, "ServiceBuildings_Transportation", "Transportation", TransitRole.Depot, 1),
			Train(2, "Networks_Routes", "Transit Lines", null, 2),
			Train(3, "ServiceBuildings_Transportation", "Transportation", TransitRole.CargoStation, 3),
			Train(4, "Networks_Stops", "Transit Stops", TransitRole.Stop, 4),
			Train(5, "ServiceBuildings_Transportation", "Transportation", TransitRole.Station, 5),
			Train(6, "Networks_Tracks", "Tracks", null, 6),
			Entry(11, "Transportation", "TransportationTram", 1, "ServiceBuildings_Transportation", "Transportation", TransitRole.Depot, 1),
			Entry(12, "Transportation", "TransportationTram", 1, "Networks_Tracks", "Tracks", null, 2),
			Taxi(21, TransitRole.Station, 1),
			Taxi(22, TransitRole.Station, 2),
			Taxi(23, TransitRole.Station, 3),
		};

		private static readonly string[] TrainTiers = { "Tracks", "Stations", "Transit Stops", "Depots", "Cargo Stations", "Transit Lines" };

		/// <summary>The view the refresh builds: the player's pick, else the menu's own grouping, none while a query is typed.</summary>
		private static CatalogView View(BuildingCatalogEntry[] entries, string tab, string[] tabs, string pick = "", string search = "", bool educationMenu = false, string? menu = null) =>
			new CatalogView(
				entries,
				new BuildingCatalogQuery(UiMenu: menu ?? entries[0].UiMenu!, UiCategory: tab, SearchText: search),
				groupByResolver: view => view.GroupFor(pick, search),
				educationMenu: educationMenu,
				menuCategories: tabs);

		[Fact]
		public void AModesTabLabelsItsTiersInTheOrderTheModeIsBuilt()
		{
			var page = View(Transportation, "TransportationTrain", TransportTabs).Page;

			Assert.Equal(TrainTiers, page.Sections.Select(section => section.Label));
			Assert.All(page.Sections, section => Assert.Equal(CatalogSection.Group, section.Kind));
			// Our words, so no game id: a label id would make the plate say the mode's name instead.
			Assert.All(page.Sections, section => Assert.Equal(string.Empty, section.LabelId));
			Assert.Equal(new[] { 6, 5, 4, 1, 3, 2 }, page.Items.Select(entry => entry.Id));
			// The rows carry the heading they file under first, as every grouping's rows do.
			Assert.Equal(TrainTiers, page.Items.Select(entry => entry.GroupPath![0]));
			Assert.All(page.Items, entry => Assert.Equal(string.Empty, entry.GroupLabelId ?? string.Empty));
		}

		[Fact]
		public void TheGroupControlStillReadsTheMenusOwnGrouping()
		{
			// The tiers are how By tab draws one tab, not a pick: the control says By tab, with no dot.
			var view = View(Transportation, "TransportationTrain", TransportTabs);

			Assert.Equal(BuildingCatalogGrouping.MenuCategory, view.EffectiveGroupBy);
			Assert.Equal(BuildingCatalogGrouping.MenuCategory, view.DefaultGroupBy);
		}

		[Fact]
		public void AllNamesEachModeWithItsRowsInTierOrderAndNoTierLabels()
		{
			var page = View(Transportation, string.Empty, TransportTabs).Page;

			Assert.Collection(
				page.Sections,
				train => Assert.Equal(("Train", "TransportationTrain", 0, 6), (train.Label, train.LabelId, train.Start, train.Count)),
				tram => Assert.Equal(("Tram", "TransportationTram", 6, 2), (tram.Label, tram.LabelId, tram.Start, tram.Count)),
				taxi => Assert.Equal(("Taxi", "TransportationTaxi", 8, 3), (taxi.Label, taxi.LabelId, taxi.Start, taxi.Count)));
			Assert.Equal(new[] { 6, 5, 4, 1, 3, 2, 12, 11, 21, 22, 23 }, page.Items.Select(entry => entry.Id));
		}

		[Fact]
		public void APickOfThePlayersOwnStillWinsInAModesTab()
		{
			var milestones = Transportation.Select(entry => entry with { UnlockMilestone = entry.Id % 2 == 0 ? 0 : 3 }).ToArray();
			var view = View(milestones, "TransportationTrain", TransportTabs, pick: BuildingCatalogGrouping.Progression);

			Assert.Equal(BuildingCatalogGrouping.Progression, view.EffectiveGroupBy);
			Assert.Equal(new[] { BuildingCatalogGrouping.ProgressionUngated, "Milestone 3" }, view.Page.Sections.Select(section => section.Label));
		}

		[Fact]
		public void ASearchRanksTheWholeMenuWithNoTiers()
		{
			// Typed in a mode's tab: the search leaves the tab and ranks the whole menu as one list.
			var typed = AssetMenuState.Initial.SelectMenu("Transportation").SelectCategory("TransportationTrain").Search("Asset");
			var view = new CatalogView(
				Transportation,
				typed.Query,
				groupByResolver: built => built.GroupFor(typed.Query.GroupBy, typed.Query.SearchText),
				menuCategories: TransportTabs);

			Assert.Equal(BuildingCatalogGrouping.None, view.EffectiveGroupBy);
			Assert.Empty(view.Page.Sections);
			Assert.Equal(Transportation.Length, view.Page.TotalCount);

			// Cleared, the tab comes back with its tiers.
			var cleared = typed.Search(string.Empty);
			Assert.Equal(TrainTiers, View(Transportation, cleared.Query.UiCategory, TransportTabs).Page.Sections.Select(section => section.Label));
		}

		[Fact]
		public void ATabOfOneTierDrawsNoLoneHeading()
		{
			Assert.Empty(View(Transportation, "TransportationTaxi", TransportTabs).Page.Sections);
		}

		[Fact]
		public void AMostlyLockedModesTabKeepsItsTiersWithTheLockedRowsInPlace()
		{
			// The tiers are the tab's groups, so the locked rows stay in their tier, dimmed, and no
			// Locked label splits them: a label run by milestone would cut across the tiers.
			var locked = Transportation.Select(entry => entry with { IsLocked = entry.Id != 5, UnlockMilestone = entry.Id != 5 ? 4 : 0 }).ToArray();
			var page = View(locked, "TransportationTrain", TransportTabs).Page;

			Assert.Equal(TrainTiers, page.Sections.Select(section => section.Label));
			Assert.DoesNotContain(page.Sections, section => section.Kind == CatalogSection.Locked);
			Assert.Equal(new[] { 6, 5, 4, 1, 3, 2 }, page.Items.Select(entry => entry.Id));
		}

		[Fact]
		public void AMostlyLockedTabOfOneTierStillListsItsLockedRowsLast()
		{
			// One tier draws no heading, so the tab has no groups to split and the Locked label is its only one.
			var locked = Transportation.Select(entry => entry with { IsLocked = entry.Id is 21 or 22, UnlockMilestone = entry.Id is 21 or 22 ? 4 : 0 }).ToArray();
			var page = View(locked, "TransportationTaxi", TransportTabs).Page;

			Assert.Equal(new[] { 23, 21, 22 }, page.Items.Select(entry => entry.Id));
			Assert.Equal(CatalogSection.Locked, Assert.Single(page.Sections).Kind);
		}

		[Fact]
		public void TheArmedBuildingsTabOpensOnItsRowInTierOrder()
		{
			var view = View(Transportation, string.Empty, TransportTabs);
			var opening = view.Opening(armed: 3);

			Assert.Equal("TransportationTrain", opening.Category);

			var tab = new CatalogView(
				Transportation,
				new BuildingCatalogQuery(UiMenu: "Transportation", UiCategory: opening.Category, AnchorId: 3),
				groupByResolver: built => built.GroupFor(string.Empty, null),
				menuCategories: TransportTabs);

			// The cargo station, fifth of the Train tab's tiers.
			Assert.Equal(4, tab.Page.AnchorIndex);
			// The counts are the tabs', whatever the page labels.
			Assert.Equal(new[] { 6, 2, 3 }, tab.MenuCategoryCounts.Select(count => count.Count));
		}

		// ---- every other menu's tab still names nothing but its locked rows ----

		private static BuildingCatalogEntry Road(int id, string tab, int tabIndex, string? branch, int depth, int milestone, string subCategory = "Networks_Roads", string menu = "Roads") =>
			Entry(id, menu, tab, tabIndex, subCategory, "Roads", null, id) with
			{
				Category = "Networks",
				DevTreeBranch = branch,
				DevTreeBranchDepth = depth,
				UnlockMilestone = milestone,
			};

		[Fact]
		public void ARoadsTabsTiersKeepNoLabelOfTheirOwn()
		{
			// Bridges and quays, the tab's two branches, keep their order under it unlabelled.
			var roads = new[]
			{
				Road(1, "RoadsSmallRoads", 0, null, 0, 0),
				Road(2, "RoadsBridges", 1, "Quays", 1, 2),
				Road(3, "RoadsBridges", 1, "Bridges", 0, 1),
				Road(4, "RoadsBridges", 1, "Quays", 1, 3),
			};
			var view = View(roads, "RoadsBridges", new[] { "RoadsSmallRoads", "RoadsBridges" });

			Assert.Equal(BuildingCatalogGrouping.MenuCategory, view.EffectiveGroupBy);
			Assert.Equal(new[] { 3, 2, 4 }, view.Page.Items.Select(entry => entry.Id));
			Assert.Empty(view.Page.Sections);
		}

		[Fact]
		public void TheTracksRoadsGathersKeepNoTierLabelThere()
		{
			// The same tracks and bus lanes are Transportation's in the snapshot, but the Roads menu
			// shows them as its own tab, by tab, unlabelled.
			var roads = new[]
			{
				Road(1, "RoadsSmallRoads", 0, null, 0, 0),
				Road(2, "TransportationTrain", 0, null, 0, 0, "Networks_Tracks", "Transportation"),
				Road(3, "TransportationSubway", 1, null, 0, 5, "Networks_Tracks", "Transportation"),
				Road(4, "TransportationRoad", 2, null, 0, 0, "Networks_Roads", "Transportation"),
			};
			var tracks = NetworkMenuExtension.GroupId("Networks_Tracks");
			var view = View(roads, tracks, new[] { "RoadsSmallRoads", tracks, NetworkMenuExtension.GroupId("Networks_Roads") }, menu: "Roads");

			Assert.Equal(new[] { 2, 3 }, view.Page.Items.Select(entry => entry.Id));
			Assert.Empty(view.Page.Sections);
		}

		[Fact]
		public void AServiceTabsBranchesKeepNoLabelOfTheirOwn()
		{
			var health = new[]
			{
				// Two branches and two roles, so neither the tab's tiers nor Role could pass for one group.
				Entry(1, "Health & Deathcare", "HealthcareHealth", 0, "ServiceBuildings_Health", "Health", null, 1) with { DevTreeBranch = "Clinics" },
				Entry(2, "Health & Deathcare", "HealthcareHealth", 0, "ServiceBuildings_Health", "Health", "Hospital", 2) with { DevTreeBranch = "Hospitals", DevTreeBranchDepth = 1 },
				Entry(3, "Health & Deathcare", "HealthcareDeathcare", 1, "ServiceBuildings_Health", "Health", "DeathcareFacility", 1),
			};

			Assert.Empty(View(health, "HealthcareHealth", new[] { "HealthcareHealth", "HealthcareDeathcare" }).Page.Sections);
		}

		[Fact]
		public void EducationStillGroupsBySchoolTier()
		{
			var education = new[]
			{
				Entry(1, "Education & Research", "EducationEducation", 0, "ServiceBuildings_Education", "Education", "School", 1) with { EducationLevel = 2 },
				Entry(2, "Education & Research", "EducationEducation", 0, "ServiceBuildings_Education", "Education", "School", 2) with { EducationLevel = 1 },
				Entry(3, "Education & Research", "EducationResearch", 1, "ServiceBuildings_Education", "Education", "Research", 1),
			};
			var tabs = new[] { "EducationEducation", "EducationResearch" };

			var all = View(education, string.Empty, tabs, educationMenu: true);
			Assert.Equal(BuildingCatalogGrouping.SchoolTier, all.EffectiveGroupBy);
			Assert.Equal(new[] { "Elementary School", "High School", BuildingCatalogGrouping.MenuCategoryLabel(education[2]) }, all.Page.Sections.Select(section => section.Label));

			var schools = View(education, "EducationEducation", tabs, educationMenu: true);
			Assert.Equal(new[] { "Elementary School", "High School" }, schools.Page.Sections.Select(section => section.Label));
		}
	}
}
