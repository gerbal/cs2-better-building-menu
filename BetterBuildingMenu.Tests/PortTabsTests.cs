using System.Linq;
using BetterBuildingMenu.Domain;
using BetterBuildingMenu.Domain.Enums;
using Xunit;

namespace BetterBuildingMenu.Tests
{
	/// <summary>
	/// What Roads gathers from Transportation's Ship category (port roads, the port quay) is one
	/// Ports tab, and the bus category's public transport lanes are Transit lanes: read in game,
	/// 2026-10-22, where both sat in a tab labelled only "Roads".
	/// </summary>
	public sealed class PortTabsTests
	{
		[Fact]
		public void ShipNetworksAreThePortsTab()
		{
			Assert.Equal(NetworkMenuExtension.Ports, NetworkMenuExtension.TabIdOf(nameof(PrefabSubCategory.Networks_Roads), "TransportationShip"));
			Assert.Equal(NetworkMenuExtension.Ports, NetworkMenuExtension.TabIdOf(nameof(PrefabSubCategory.Networks_Quays), "TransportationShip"));
		}

		[Fact]
		public void TheBusCategorysRoadsAreTransitLanes()
		{
			Assert.Equal(NetworkMenuExtension.TransitLanes, NetworkMenuExtension.TabIdOf(nameof(PrefabSubCategory.Networks_Roads), "TransportationRoad"));
		}

		[Fact]
		public void EverythingElseKeepsItsSubcategorysTab()
		{
			Assert.Equal("Tracks", NetworkMenuExtension.TabIdOf(nameof(PrefabSubCategory.Networks_Tracks), "TransportationTrain"));
			Assert.Equal("Piers", NetworkMenuExtension.TabIdOf(nameof(PrefabSubCategory.Networks_Piers), "PiersAndQuays"));
		}

		[Theory]
		[InlineData("ParkInfrastructureUICategoryAsset")]
		[InlineData("TransportationTram")]
		public void AnyOtherRoadTakesTheTabOfItsGameCategory(string category)
		{
			// cm-8bh7. Park Adventures (1.7.0) files its park paths and Service Vehicle Road, roads all,
			// under Parks & Recreation's Park Infrastructure, and a mod's tram road sits in Transportation's
			// Tram: by subcategory each read "Roads", a second Roads tab inside Roads.
			var road = nameof(PrefabSubCategory.Networks_Roads);

			Assert.True(NetworkMenuExtension.IsGameCategoryTab(road, category));
			Assert.Equal(category, NetworkMenuExtension.TabIdOf(road, category));
			Assert.Equal(string.Empty, NetworkMenuExtension.TabIconOf(road, category));
		}

		[Fact]
		public void NoGatheredTabIsNamedRoads()
		{
			foreach (var category in new[] { "TransportationShip", "TransportationRoad", "TransportationTram", "ParkInfrastructureUICategoryAsset", "Anything" })
			{
				Assert.NotEqual("Roads", NetworkMenuExtension.TabIdOf(nameof(PrefabSubCategory.Networks_Roads), category));
			}

			Assert.False(NetworkMenuExtension.IsGameCategoryTab(nameof(PrefabSubCategory.Networks_Roads), "TransportationShip"));
			Assert.False(NetworkMenuExtension.IsGameCategoryTab(nameof(PrefabSubCategory.Networks_Roads), "TransportationRoad"));
			Assert.False(NetworkMenuExtension.IsGameCategoryTab(nameof(PrefabSubCategory.Networks_Tracks), "TransportationTram"));
		}

		[Fact]
		public void AGatheredEntryAnswersToItsTab()
		{
			var portRoad = TestEntries.Make(1, "Two-Lane Port Road", category: "Networks", subCategory: nameof(PrefabSubCategory.Networks_Roads)) with
			{
				UiMenu = "Transportation", UiCategory = "TransportationShip",
			};

			Assert.Equal(NetworkMenuExtension.Ports, NetworkMenuExtension.EffectiveCategory(portRoad, "Roads"));
			Assert.Equal(NetworkMenuExtension.Ports, NetworkMenuExtension.Reframe(portRoad, "Roads").UiCategory);
		}
	}
}
