using System;
using System.Linq;

using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;
using BetterBuildingMenu.Services;

using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// Group by: Role in the Transportation menu splits each mode as its tiers do: the way it runs
	/// on, then stations, stops, depots and cargo stations, then the lines, under the tiers' own short
	/// words. Every other menu's Role grouping keeps its role ids, their order and its Other.
	/// </summary>
	public sealed class TransitRoleGroupingTests
	{
		private static BuildingCatalogEntry Entry(int id, string menu, string subCategory, string subCategoryLabel, string? role, int order) =>
			new BuildingCatalogEntry(
				Id: id, PrefabName: "Prefab" + id, Name: "Asset " + id, Category: "ServiceBuildings", SubCategory: subCategory,
				Thumbnail: "", LotWidth: 0, LotDepth: 0, BuildingLevel: 0, ZoneType: ZoneTypeFilter.Any,
				HasParking: false, IsVanilla: true, PdxModsId: "", BuildingType: role)
			with { UiMenu = menu, SubCategoryLabel = subCategoryLabel, UIOrder = order };

		private static BuildingCatalogEntry Transit(int id, string subCategory, string subCategoryLabel, string? role, int order, string tab = "TransportationTrain") =>
			Entry(id, "Transportation", subCategory, subCategoryLabel, role, order) with { UiCategory = tab };

		/// <summary>A Train tab in the game's own order, which puts the depot first and the track last.</summary>
		private static readonly BuildingCatalogEntry[] TrainTab =
		{
			Transit(1, "ServiceBuildings_Transportation", "Transportation", TransitRole.Depot, 1),
			Transit(2, "Networks_Routes", "Transit Lines", null, 2),
			Transit(3, "ServiceBuildings_Transportation", "Transportation", TransitRole.CargoStation, 3),
			Transit(4, "Networks_Stops", "Transit Stops", TransitRole.Stop, 4),
			Transit(5, "ServiceBuildings_Transportation", "Transportation", TransitRole.Station, 5),
			Transit(6, "Networks_Tracks", "Tracks", null, 6),
		};

		private static BuildingCatalogPage ByRole(BuildingCatalogEntry[] entries, string menu) =>
			BuildingCatalogQueryEngine.Query(
				entries,
				new BuildingCatalogQuery(UiMenu: menu, GroupBy: BuildingCatalogGrouping.Role),
				entry => BuildingCatalogGrouping.Labels(entry, BuildingCatalogGrouping.Role));

		[Fact]
		public void RoleLabelsATransitModeInTheOrderItIsBuilt()
		{
			var page = ByRole(TrainTab, "Transportation");

			// The tiers' short words, which a label plate holds whole at a tile's width: the role's
			// own name ("Transport Station") was cut to "TR…ORT STATION" there.
			Assert.Equal(
				new[] { "Tracks", "Stations", "Transit Stops", "Depots", "Cargo Stations", "Transit Lines" },
				page.Sections.Select(section => section.Label));
			Assert.Equal(new[] { 6, 5, 4, 1, 3, 2 }, page.Items.Select(entry => entry.Id));
		}

		[Fact]
		public void RoleFollowsTheSameTiersAsTheMenusOwnGrouping()
		{
			// One classification: Role's groups in Transportation are the tiers its tab grouping orders by.
			var byRole = ByRole(TrainTab, "Transportation").Items.Select(entry => entry.Id);
			var byTab = BuildingCatalogQueryEngine.Query(
				TrainTab,
				new BuildingCatalogQuery(UiMenu: "Transportation", UiCategory: "TransportationTrain", GroupBy: BuildingCatalogGrouping.MenuCategory))
				.Items.Select(entry => entry.Id);

			Assert.Equal(byTab, byRole);
		}

		[Fact]
		public void AModesLanesAndSeawaysLeadUnderTheirOwnHeadings()
		{
			var page = ByRole(new[]
			{
				Transit(1, "ServiceBuildings_Transportation", "Transportation", TransitRole.Station, 1, "TransportationRoad"),
				Transit(2, "Networks_Roads", "Roads", null, 2, "TransportationRoad"),
				Transit(3, "Networks_Waterways", "Seaways", null, 3, "TransportationShip"),
				Transit(4, "Networks_Tracks", "Tracks", null, 4),
			}, "Transportation");

			Assert.Equal(4, page.Sections.Count);
			Assert.Equal("Stations", page.Sections.Last().Label);
			Assert.Equal(new[] { "Roads", "Seaways", "Tracks" }, page.Sections.Take(3).Select(section => section.Label).OrderBy(label => label, StringComparer.Ordinal));
		}

		[Fact]
		public void ATransitAssetWithNoRoleFilesWithItsTiersGroupAndReadsItsHeading()
		{
			// The heading is the tier's, never the entry's: a group's label is read off its first row.
			var untypedStation = Transit(7, "ServiceBuildings_Transportation", "Transportation", null, 0);
			var station = TrainTab.Single(entry => entry.BuildingType == TransitRole.Station);
			var untypedStop = Transit(8, "Networks_Stops", "Transit Stops", null, 0);
			var stop = TrainTab.Single(entry => entry.BuildingType == TransitRole.Stop);

			Assert.Equal(BuildingCatalogGrouping.PrimaryKey(station, BuildingCatalogGrouping.Role), BuildingCatalogGrouping.PrimaryKey(untypedStation, BuildingCatalogGrouping.Role));
			Assert.Equal(BuildingCatalogGrouping.PrimaryKey(stop, BuildingCatalogGrouping.Role), BuildingCatalogGrouping.PrimaryKey(untypedStop, BuildingCatalogGrouping.Role));
			Assert.Equal(new[] { "Stations" }, BuildingCatalogGrouping.Labels(untypedStation, BuildingCatalogGrouping.Role).Path);
			Assert.Equal(new[] { "Transit Stops" }, BuildingCatalogGrouping.Labels(untypedStop, BuildingCatalogGrouping.Role).Path);
		}

		[Fact]
		public void RoleReadsTheSameHeadingsAsTheTabsOwnTiers()
		{
			// One wording: a tier reads the same under Role as under the tab grouping's second level.
			foreach (var entry in TrainTab)
			{
				Assert.Equal(
					BuildingCatalogGrouping.CategoryTierLabel(entry),
					Assert.Single(BuildingCatalogGrouping.Labels(entry, BuildingCatalogGrouping.Role).Path));
			}
		}

		[Fact]
		public void TheRoleFilterKeepsTheRolesOwnNames()
		{
			// Only the headings take the short words: the filter's options still name each role.
			var role = BuildingCatalogAdapter
				.BuildFacetState(TrainTab, new BuildingCatalogQuery(UiMenu: "Transportation"))
				.Groups
				.Single(group => group.Id == FacetIds.BuildingType);

			Assert.Contains(BuildingCatalogLabels.ForRole(TransitRole.Station), role.Options.Select(option => option.Label));
			Assert.Equal("Transport Station", BuildingCatalogLabels.ForRole(TransitRole.Station));
			Assert.DoesNotContain("Stations", role.Options.Select(option => option.Label));
		}

		private static BuildingCatalogEntry Network(int id, string menu, string subCategory, string subCategoryLabel, string tab) =>
			Entry(id, menu, subCategory, subCategoryLabel, null, id) with { Category = "Networks", UiCategory = tab };

		/// <summary>
		/// The Roads menu as the snapshot holds it: its own roads, and the tracks and bus lanes it
		/// gathers still filed under Transportation, as they arrive before the page reframes them.
		/// </summary>
		private static readonly BuildingCatalogEntry[] RoadsMenu =
		{
			Network(1, "Roads", "Networks_Roads", "Roads", "RoadsSmallRoads"),
			Network(2, "Roads", "Networks_Highways", "Highways", "RoadsHighways"),
			Network(3, "Transportation", "Networks_Tracks", "Tracks", "TransportationTrain"),
			Network(4, "Transportation", "Networks_Roads", "Roads", "TransportationRoad"),
		};

		[Fact]
		public void ATrackOutsideTheTransportationMenuHasNoRole()
		{
			// The Roads menu gathers tracks and bus lanes with the roads; none has a role there, so
			// Role is not offered. Judged on the menu as the page shows it: a gathered track still
			// names Transportation until the page reframes it.
			var view = new CatalogView(RoadsMenu, new BuildingCatalogQuery(UiMenu: "Roads"));

			Assert.Equal(new[] { 1, 2, 3, 4 }, view.MenuSet.Select(entry => entry.Id));
			Assert.DoesNotContain(BuildingCatalogGrouping.Role, view.GroupDimensions);
			Assert.DoesNotContain(BuildingCatalogGrouping.Role, BuildingCatalogGrouping.OfferedDimensions(RoadsMenu, educationMenu: false, menu: "Roads"));
			Assert.Empty(new CatalogView(RoadsMenu, new BuildingCatalogQuery(UiMenu: "Roads", GroupBy: BuildingCatalogGrouping.Role)).Page.Sections);

			var shown = RoadsMenu.Select(entry => NetworkMenuExtension.Reframe(entry, "Roads")).ToArray();
			Assert.Single(shown.Select(entry => BuildingCatalogGrouping.PrimaryKey(entry, BuildingCatalogGrouping.Role)).Distinct());
			Assert.Equal(new[] { "Other" }, BuildingCatalogGrouping.Labels(shown[2], BuildingCatalogGrouping.Role).Path);
		}

		[Fact]
		public void TheTransportationMenuStillOffersRoleOverItsOwnTracks()
		{
			// The same tracks in their own menu are a tier of their own, so Role can act there.
			var transportation = TrainTab.Concat(new[] { RoadsMenu[2] with { Id = 9 } }).ToArray();
			var view = new CatalogView(transportation, new BuildingCatalogQuery(UiMenu: "Transportation"));

			Assert.Contains(BuildingCatalogGrouping.Role, view.GroupDimensions);
		}

		[Fact]
		public void OtherMenusKeepTheirRolesByIdWithOtherLast()
		{
			var health = new[]
			{
				Entry(1, "Health & Deathcare", "ServiceBuildings_Health", "Health", null, 1),
				Entry(2, "Health & Deathcare", "ServiceBuildings_Health", "Health", "Hospital", 2),
				Entry(3, "Health & Deathcare", "ServiceBuildings_Health", "Health", "DeathcareFacility", 3),
			};

			Assert.Equal("Hospital", BuildingCatalogGrouping.PrimaryKey(health[1], BuildingCatalogGrouping.Role));
			Assert.Equal(new[] { 3, 2, 1 }, ByRole(health, "Health & Deathcare").Items.Select(entry => entry.Id));
			Assert.Equal(
				new[] { BuildingCatalogLabels.ForRole("DeathcareFacility"), BuildingCatalogLabels.ForRole("Hospital"), "Other" },
				ByRole(health, "Health & Deathcare").Sections.Select(section => section.Label));
		}

		[Fact]
		public void ATransitRoleOutsideTheTransportationMenuKeepsItsOwnGroup()
		{
			// The tiers are Transportation's alone: a transit role another menu lists is grouped
			// by its role id there, as every other role is.
			var cargo = Entry(1, "Industry", "ServiceBuildings_Transportation", "Transportation", TransitRole.CargoStation, 1);

			Assert.Equal(TransitRole.CargoStation, BuildingCatalogGrouping.PrimaryKey(cargo, BuildingCatalogGrouping.Role));
			Assert.Equal(new[] { BuildingCatalogLabels.ForRole(TransitRole.CargoStation) }, BuildingCatalogGrouping.Labels(cargo, BuildingCatalogGrouping.Role).Path);
		}
	}
}
