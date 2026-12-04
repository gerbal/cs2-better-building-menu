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
	/// on, then stations, stops, depots and cargo stations, then the lines. Every other menu's Role
	/// grouping keeps its role ids, their order and its Other.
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

			Assert.Equal(
				new[] { "Tracks", "Transport Station", "Transport Stop", "Transport Depot", "Cargo Station", "Transit Lines" },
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
			Assert.Equal("Transport Station", page.Sections.Last().Label);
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
			Assert.Equal(new[] { "Transport Station" }, BuildingCatalogGrouping.Labels(untypedStation, BuildingCatalogGrouping.Role).Path);
			Assert.Equal(new[] { "Transport Stop" }, BuildingCatalogGrouping.Labels(untypedStop, BuildingCatalogGrouping.Role).Path);
		}

		[Fact]
		public void ATrackOutsideTheTransportationMenuHasNoRole()
		{
			// The Roads menu gathers tracks with the roads; none has a role there, so Role is not offered.
			var roads = new[]
			{
				Entry(1, "Roads", "Networks_Roads", "Roads", null, 1),
				Entry(2, "Roads", "Networks_Tracks", "Tracks", null, 2),
				Entry(3, "Roads", "Networks_Highways", "Highways", null, 3),
			};

			Assert.DoesNotContain(BuildingCatalogGrouping.Role, BuildingCatalogGrouping.OfferedDimensions(roads, educationMenu: false));
			Assert.Single(roads.Select(entry => BuildingCatalogGrouping.PrimaryKey(entry, BuildingCatalogGrouping.Role)).Distinct());
			Assert.Equal(new[] { "Other" }, BuildingCatalogGrouping.Labels(roads[1], BuildingCatalogGrouping.Role).Path);
			Assert.Empty(ByRole(roads, "Roads").Sections);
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
